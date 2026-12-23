using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Moq;

using NUnit.Framework;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Persistence;
using Umbraco.AI.Agent.Conversations.Persistence.Conversations;
using Umbraco.AI.Agent.Conversations.Persistence.Projects;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.EditableModels;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Persistence.EFCore.Scoping;
using Umbraco.Cms.Tests.Common.Testing;
using Umbraco.Cms.Tests.Integration.Testing;
using Umbraco.Extensions;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Integration;

/// <summary>
/// The queries behind member access, on SQLite against the real conversation migrations: which chats a
/// user's list holds, and which project share is read.
/// </summary>
[TestFixture]
[UmbracoTest(Database = UmbracoTestOptions.Database.NewEmptyPerTest)]
internal sealed class MemberAccessStorageTests : UmbracoIntegrationTest
{
    private readonly Guid _user = Guid.NewGuid();
    private readonly Guid _other = Guid.NewGuid();

    private EFCoreAIConversationRepository _conversations = null!;
    private EFCoreAIProjectShareRepository _projectShares = null!;

    protected override void SetUpTestConfiguration(IConfigurationBuilder configBuilder)
    {
        base.SetUpTestConfiguration(configBuilder);

        configBuilder.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Tests:Database:DatabaseType"] = "Sqlite",
            ["Tests:Database:PrepareThreadCount"] = "4",
            ["Tests:Database:SchemaDatabaseCount"] = "4",
            ["Tests:Database:EmptyDatabasesCount"] = "2",
        });
    }

    protected override void CustomTestSetup(IUmbracoBuilder builder)
    {
        base.CustomTestSetup(builder);

        builder.Services.AddUmbracoDbContext<UmbracoAIConversationsDbContext>(
            (options, connectionString, providerName, _) =>
                UmbracoAIConversationsDbContext.ConfigureProvider(options, connectionString, providerName),
            shareUmbracoConnection: true);
    }

    [SetUp]
    public async Task CreateRepositories()
    {
        await using (var db = CreateDbContext())
        {
            await db.Database.MigrateAsync();
        }

        var scopes = GetRequiredService<IEFCoreScopeProvider<UmbracoAIConversationsDbContext>>();
        var serializer = Mock.Of<IAIEditableModelSerializer>();
        var resourceTypes = new AIContextResourceTypeCollection(() => []);
        _conversations = new EFCoreAIConversationRepository(scopes, new AIConversationEntityFactory(serializer, resourceTypes));
        _projectShares = new EFCoreAIProjectShareRepository(scopes);
    }

    [TestCase(AIConversationShareScopeMode.Collaborative, false, true)]
    [TestCase(AIConversationShareScopeMode.Live, false, true)]
    [TestCase(AIConversationShareScopeMode.Snapshot, false, false)]
    [TestCase(AIConversationShareScopeMode.Collaborative, true, false)]
    public async Task List_ProjectShare_HoldsItsChatsForMembersAndViewers(
        AIConversationShareScopeMode mode, bool revoked, bool listed)
    {
        Guid project = await AddProjectAsync(_other);
        Guid chat = await AddChatAsync(_other, project);
        await AddProjectShareAsync(project, _user, mode, revoked);

        (await ListAsync()).Contains(chat).ShouldBe(listed);
    }

    [Test]
    public async Task List_ProjectShareToSomeoneElse_DoesNotHoldItsChats()
    {
        Guid project = await AddProjectAsync(_other);
        await AddChatAsync(_other, project);
        await AddProjectShareAsync(project, Guid.NewGuid(), AIConversationShareScopeMode.Collaborative);

        (await ListAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task List_OwnedProject_HoldsChatsOthersStartedInIt()
    {
        Guid chat = await AddChatAsync(_other, await AddProjectAsync(_user));

        (await ListAsync()).ShouldBe([chat]);
    }

    [Test]
    public async Task List_DirectChatShare_IsNotListed()
    {
        Guid chat = await AddChatAsync(_other);
        await using (var db = CreateDbContext())
        {
            db.ConversationShares.Add(new AIConversationShareEntity
            {
                Id = Guid.NewGuid(),
                ConversationId = chat,
                SharedWithUserKey = _user,
                SharedByUserKey = _other,
                ScopeMode = (int)AIConversationShareScopeMode.Collaborative,
                DateShared = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        }

        (await ListAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task List_OwnAndSharedChats_AreCountedTogether()
    {
        Guid project = await AddProjectAsync(_other);
        await AddChatAsync(_other, project);
        await AddChatAsync(_user);
        await AddChatAsync(_other);
        await AddProjectShareAsync(project, _user, AIConversationShareScopeMode.Collaborative);

        (await _conversations.GetPagedAsync(_user, 0, 1)).Total.ShouldBe(2);
    }

    [Test]
    public async Task List_ProjectFilter_AppliesToSharedChats()
    {
        Guid project = await AddProjectAsync(_other);
        Guid chat = await AddChatAsync(_other, project);
        await AddChatAsync(_user);
        await AddProjectShareAsync(project, _user, AIConversationShareScopeMode.Collaborative);

        (await ListAsync(projectId: project)).ShouldBe([chat]);
    }

    [Test]
    public async Task List_Search_AppliesToSharedChats()
    {
        Guid project = await AddProjectAsync(_other);
        Guid match = await AddChatAsync(_other, project, title: "Budget");
        await AddChatAsync(_other, project, title: "Holiday");
        await AddChatAsync(_other, title: "Budget, not shared");
        await AddProjectShareAsync(project, _user, AIConversationShareScopeMode.Collaborative);

        (await ListAsync(search: "budget")).ShouldBe([match]);
    }

    [Test]
    public async Task List_ArchivedSharedChat_IsLeftOut()
    {
        Guid project = await AddProjectAsync(_other);
        await AddChatAsync(_other, project, archived: true);
        await AddProjectShareAsync(project, _user, AIConversationShareScopeMode.Collaborative);

        (await ListAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task ProjectShareRead_ActiveShare_ReturnsIt()
    {
        Guid project = await AddProjectAsync(_other);
        await AddProjectShareAsync(project, _user, AIConversationShareScopeMode.Live, revoked: true);
        await AddProjectShareAsync(project, _user, AIConversationShareScopeMode.Collaborative);

        var share = await _projectShares.GetActiveShareAsync(project, _user);

        share!.ScopeMode.ShouldBe(AIConversationShareScopeMode.Collaborative);
    }

    [Test]
    public async Task ProjectShareRead_RevokedShare_ReturnsNull()
    {
        Guid project = await AddProjectAsync(_other);
        await AddProjectShareAsync(project, _user, AIConversationShareScopeMode.Collaborative, revoked: true);

        (await _projectShares.GetActiveShareAsync(project, _user)).ShouldBeNull();
    }

    [Test]
    public async Task ProjectShareRead_SomeoneElsesShare_ReturnsNull()
    {
        Guid project = await AddProjectAsync(_other);
        await AddProjectShareAsync(project, Guid.NewGuid(), AIConversationShareScopeMode.Collaborative);

        (await _projectShares.GetActiveShareAsync(project, _user)).ShouldBeNull();
    }

    private async Task<List<Guid>> ListAsync(Guid? projectId = null, string? search = null)
        => (await _conversations.GetPagedAsync(
            _user, 0, 50, new AIConversationListQuery { ProjectId = projectId, Search = search })).Items.Select(c => c.Id).ToList();

    private async Task<Guid> AddProjectAsync(Guid owner)
    {
        var id = Guid.NewGuid();
        await using var db = CreateDbContext();
        db.Projects.Add(new AIProjectEntity
        {
            Id = id,
            UserKey = owner,
            Name = "Project",
            DateCreated = DateTime.UtcNow,
            DateModified = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
        return id;
    }

    private async Task<Guid> AddChatAsync(Guid owner, Guid? projectId = null, string? title = null, bool archived = false)
    {
        var id = Guid.NewGuid();
        await using var db = CreateDbContext();
        db.Conversations.Add(new AIConversationEntity
        {
            Id = id,
            UserKey = owner,
            ProjectId = projectId,
            Title = title,
            IsArchived = archived,
            DateCreated = DateTime.UtcNow,
            DateModified = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
        return id;
    }

    private async Task AddProjectShareAsync(
        Guid projectId, Guid recipient, AIConversationShareScopeMode mode, bool revoked = false)
    {
        await using var db = CreateDbContext();
        db.ProjectShares.Add(new AIProjectShareEntity
        {
            Id = Guid.NewGuid(),
            ProjectId = projectId,
            SharedWithUserKey = recipient,
            SharedByUserKey = _other,
            ScopeMode = (int)mode,
            DateShared = DateTime.UtcNow,
            DateRevoked = revoked ? DateTime.UtcNow : null,
        });
        await db.SaveChangesAsync();
    }

    private UmbracoAIConversationsDbContext CreateDbContext()
    {
        ConnectionStrings connection = GetRequiredService<IOptionsMonitor<ConnectionStrings>>().CurrentValue;
        var options = new DbContextOptionsBuilder<UmbracoAIConversationsDbContext>();
        UmbracoAIConversationsDbContext.ConfigureProvider(options, connection.ConnectionString, connection.ProviderName);
        return new UmbracoAIConversationsDbContext(options.Options);
    }
}
