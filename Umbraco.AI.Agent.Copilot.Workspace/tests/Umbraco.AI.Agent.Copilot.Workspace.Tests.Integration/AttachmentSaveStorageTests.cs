using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Moq;

using NUnit.Framework;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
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
/// The attachment writes on SQLite: the stored record handed to the caller's rule inside the write scope,
/// and what reaches the database afterwards.
/// </summary>
[TestFixture]
[UmbracoTest(Database = UmbracoTestOptions.Database.NewEmptyPerTest)]
internal sealed class AttachmentSaveStorageTests : UmbracoIntegrationTest
{
    private readonly Guid _owner = Guid.NewGuid();
    private readonly Guid _member = Guid.NewGuid();
    private readonly Guid _context = Guid.NewGuid();

    private EFCoreAIConversationRepository _conversations = null!;
    private EFCoreAIProjectRepository _projects = null!;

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
        _projects = new EFCoreAIProjectRepository(scopes, new AIProjectFactory(serializer, resourceTypes));
    }

    // Given a new contributor set inside the write, when a chat is updated, then it is stored
    [Test]
    public async Task ConversationUpdate_StoresTheContributorsItsRuleSets()
    {
        AIConversation created = await _conversations.CreateAsync(new AIConversation { UserKey = _owner });
        var update = new AIConversation { Id = created.Id, UserKey = _owner };

        await _conversations.UpdateAsync(update, _owner, _ =>
        {
            update.ContextIds = [_context];
            update.ContextAddedBy = new Dictionary<Guid, Guid> { [_context] = _member };
            update.Resources = [new AIAttachedResource { ResourceTypeId = "text", AddedByUserKey = _member }];
        });

        AIConversation read = (await _conversations.GetByIdAsync(created.Id))!;
        read.ContextAddedBy.ShouldContainKeyAndValue(_context, _member);
        read.Resources.Single().AddedByUserKey.ShouldBe(_member);
    }

    // Given a chat, when only its attachments are updated, then the stored record is seen and only they change
    [Test]
    public async Task ConversationAttachmentUpdate_WritesOnlyTheAttachments()
    {
        AIConversation created = await _conversations.CreateAsync(new AIConversation
        {
            UserKey = _owner,
            Title = "Kept",
            ContextIds = [_context],
        });
        Guid added = Guid.NewGuid();
        IList<Guid>? seen = null;

        await _conversations.UpdateAttachmentsAsync(created.Id, _owner, (stored, _) =>
        {
            seen = stored.ContextIds.ToList();
            stored.Title = "Changed";
            stored.UserKey = _member;
            stored.ContextIds = [_context, added];
            stored.ContextAddedBy = new Dictionary<Guid, Guid> { [added] = _member };
            stored.Resources = [new AIAttachedResource { ResourceTypeId = "text", AddedByUserKey = _member }];
        });

        seen.ShouldBe([_context]);
        AIConversation read = (await _conversations.GetByIdAsync(created.Id))!;
        read.Title.ShouldBe("Kept");
        read.UserKey.ShouldBe(_owner);
        read.ContextAddedBy.ShouldContainKeyAndValue(added, _member);
        read.Resources.Single().AddedByUserKey.ShouldBe(_member);
    }

    // Given a rule that refuses, when a chat's attachments are updated, then nothing is written
    [Test]
    public async Task ConversationAttachmentUpdate_ThatIsRefused_WritesNothing()
    {
        AIConversation created = await _conversations.CreateAsync(new AIConversation { UserKey = _owner, ContextIds = [_context] });

        await Should.ThrowAsync<InvalidOperationException>(() => _conversations.UpdateAttachmentsAsync(
            created.Id, _owner, (_, _) => throw new InvalidOperationException("refused")));

        (await _conversations.GetByIdAsync(created.Id))!.ContextIds.ShouldBe([_context]);
    }

    // Given a project, when only its attachments are updated, then only they change
    [Test]
    public async Task ProjectAttachmentUpdate_WritesOnlyTheAttachments()
    {
        AIProject created = await _projects.SaveAsync(
            new AIProject { Name = "Kept", Instructions = "Kept too", UserKey = _owner }, _ => { });

        await _projects.UpdateAttachmentsAsync(created.Id, _owner, stored =>
        {
            stored.Name = "Changed";
            stored.Instructions = "Changed";
            stored.ContextIds = [_context];
            stored.ContextAddedBy = new Dictionary<Guid, Guid> { [_context] = _member };
            stored.Resources = [new AIAttachedResource { ResourceTypeId = "text", AddedByUserKey = _member }];
        });

        AIProject read = (await _projects.GetByIdAsync(created.Id))!;
        read.Name.ShouldBe("Kept");
        read.Instructions.ShouldBe("Kept too");
        read.ContextAddedBy.ShouldContainKeyAndValue(_context, _member);
        read.Resources.Single().AddedByUserKey.ShouldBe(_member);
    }

    private UmbracoAIConversationsDbContext CreateDbContext()
    {
        ConnectionStrings connection = GetRequiredService<IOptionsMonitor<ConnectionStrings>>().CurrentValue;
        var options = new DbContextOptionsBuilder<UmbracoAIConversationsDbContext>();
        UmbracoAIConversationsDbContext.ConfigureProvider(options, connection.ConnectionString, connection.ProviderName);
        return new UmbracoAIConversationsDbContext(options.Options);
    }
}
