// Storage for collaborative conversations: the Collaboration migration and what updates keep.
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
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
/// Feature: the conversation database upgrades to hold collaboration data without losing what it
/// already held. Runs the real repositories on SQLite, against the real conversation migrations.
/// </summary>
[TestFixture]
[UmbracoTest(Database = UmbracoTestOptions.Database.NewEmptyPerTest)]
internal sealed class CollaborationStorageTests : UmbracoIntegrationTest
{
    private const string MigrationBeforeCollaboration = "20261020132143_UmbracoAIConversations_AddShares";

    private EFCoreAIConversationRepository _conversations = null!;
    private EFCoreAIProjectRepository _projects = null!;

    // GlobalSetupTeardown is not discovered from the referenced package, so supply the test-database
    // settings directly (same as AmbientScopeRaceTests).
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
    public void CreateRepositories()
    {
        // Resource settings are null in these tests, so the serializer is never called.
        var serializer = Mock.Of<IAIEditableModelSerializer>();
        var resourceTypes = new AIContextResourceTypeCollection(() => []);
        var scopes = GetRequiredService<IEFCoreScopeProvider<UmbracoAIConversationsDbContext>>();

        _conversations = new EFCoreAIConversationRepository(scopes, new AIConversationEntityFactory(serializer, resourceTypes));
        _projects = new EFCoreAIProjectRepository(scopes, new AIProjectFactory(serializer, resourceTypes));
    }

    // Given contexts stored before the upgrade, when the database is upgraded, then they still read
    [Test]
    public async Task Upgrade_KeepsTheContextsOfExistingRows()
    {
        Guid conversationId = Guid.NewGuid(), projectId = Guid.NewGuid();
        Guid contextId = Guid.NewGuid();
        var stored = $"[\"{contextId}\"]";
        var now = DateTime.UtcNow;

        await using (var db = CreateDbContext())
        {
            await db.GetService<IMigrator>().MigrateAsync(MigrationBeforeCollaboration);
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO umbracoAIConversationsProject (Id, Name, UserKey, ContextIds, DateCreated, DateModified, Version) VALUES ({projectId}, 'P', {Guid.NewGuid()}, {stored}, {now}, {now}, 1)");
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO umbracoAIConversationsConversation (Id, ProjectId, UserKey, ContextIds, IsPinned, IsArchived, DateCreated, DateModified, Version) VALUES ({conversationId}, {projectId}, {Guid.NewGuid()}, {stored}, 0, 0, {now}, {now}, 1)");
        }

        await MigrateAsync();

        AIConversation conversation = (await _conversations.GetByIdAsync(conversationId))!;
        AIProject project = (await _projects.GetByIdAsync(projectId))!;
        conversation.ContextIds.ShouldBe([contextId]);
        conversation.ProjectId.ShouldBe(projectId);
        project.ContextIds.ShouldBe([contextId]);
    }

    // Given more contexts than the old 4000-character column could hold, when saved, then all read back
    [Test]
    public async Task Contexts_BeyondTheOldColumnLength_SaveAndRead()
    {
        await MigrateAsync();
        Guid owner = Guid.NewGuid();
        List<Guid> ids = Enumerable.Range(0, 120).Select(_ => Guid.NewGuid()).ToList();

        AIConversation created = await _conversations.CreateAsync(new AIConversation
        {
            UserKey = owner,
            ContextIds = ids,
            ContextAddedBy = ids.ToDictionary(id => id, _ => owner),
        });

        (await _conversations.GetByIdAsync(created.Id))!.ContextIds.ShouldBe(ids);
    }

    // Given recorded contributors, when an update that carries none saves the conversation, then they stay
    [Test]
    public async Task ConversationUpdate_WithoutContributors_KeepsTheStoredOnes()
    {
        await MigrateAsync();
        Guid owner = Guid.NewGuid(), member = Guid.NewGuid(), contextId = Guid.NewGuid();
        var resource = new AIAttachedResource { Id = Guid.NewGuid(), ResourceTypeId = "text", AddedByUserKey = member };
        AIConversation created = await _conversations.CreateAsync(new AIConversation
        {
            UserKey = owner,
            ContextIds = [contextId],
            ContextAddedBy = new Dictionary<Guid, Guid> { [contextId] = member },
            Resources = [resource],
        });

        await _conversations.UpdateAsync(new AIConversation
        {
            Id = created.Id,
            UserKey = owner,
            ContextIds = [contextId],
            Resources = [new AIAttachedResource { Id = resource.Id, ResourceTypeId = "text" }],
        }, owner, _ => { });

        AIConversation read = (await _conversations.GetByIdAsync(created.Id))!;
        read.ContextAddedBy.ShouldContainKeyAndValue(contextId, member);
        read.Resources.Single().AddedByUserKey.ShouldBe(member);
    }

    // Given recorded contributors, when a save that carries none updates the project, then they stay
    [Test]
    public async Task ProjectUpdate_WithoutContributors_KeepsTheStoredOnes()
    {
        await MigrateAsync();
        Guid owner = Guid.NewGuid(), member = Guid.NewGuid(), contextId = Guid.NewGuid();
        var resource = new AIAttachedResource { Id = Guid.NewGuid(), ResourceTypeId = "text", AddedByUserKey = member };
        AIProject created = await _projects.SaveAsync(new AIProject
        {
            Name = "P",
            UserKey = owner,
            ContextIds = [contextId],
            ContextAddedBy = new Dictionary<Guid, Guid> { [contextId] = member },
            Resources = [resource],
        }, _ => { });

        await _projects.SaveAsync(new AIProject
        {
            Id = created.Id,
            Name = "P",
            UserKey = owner,
            ContextIds = [contextId],
            Resources = [new AIAttachedResource { Id = resource.Id, ResourceTypeId = "text" }],
        }, _ => { });

        AIProject read = (await _projects.GetByIdAsync(created.Id))!;
        read.ContextAddedBy.ShouldContainKeyAndValue(contextId, member);
        read.Resources.Single().AddedByUserKey.ShouldBe(member);
    }

    // Given a held run lock, when the conversation is updated, then the lock is untouched
    [Test]
    public async Task ConversationUpdate_LeavesTheRunLockAlone()
    {
        await MigrateAsync();
        AIConversation created = await _conversations.CreateAsync(new AIConversation { UserKey = Guid.NewGuid() });
        Guid runner = Guid.NewGuid();

        await using (var db = CreateDbContext())
        {
            AIConversationEntity row = await db.Conversations.SingleAsync(c => c.Id == created.Id);
            row.ActiveRunUserKey = runner;
            row.ActiveRunHeartbeatAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }

        created.Title = "Renamed";
        await _conversations.UpdateAsync(created, created.UserKey, _ => { });

        await using var read = CreateDbContext();
        AIConversationEntity after = await read.Conversations.AsNoTracking().SingleAsync(c => c.Id == created.Id);
        after.ActiveRunUserKey.ShouldBe(runner);
        after.ActiveRunHeartbeatAt.ShouldNotBeNull();
    }

    // Given an active project share, when a second active one is added for the same person, then it is rejected
    [Test]
    public async Task ProjectShare_AllowsOneActiveRowPerRecipient()
    {
        await MigrateAsync();
        AIProject project = await _projects.SaveAsync(new AIProject { Name = "P", UserKey = Guid.NewGuid() }, _ => { });
        Guid recipient = Guid.NewGuid();
        await AddShareAsync(project.Id, recipient, revoked: true);
        await AddShareAsync(project.Id, recipient, revoked: false);

        await Should.ThrowAsync<DbUpdateException>(() => AddShareAsync(project.Id, recipient, revoked: false));
    }

    // Given a shared project, when it is deleted, then its shares go with it
    [Test]
    public async Task ProjectDelete_RemovesItsShares()
    {
        await MigrateAsync();
        AIProject project = await _projects.SaveAsync(new AIProject { Name = "P", UserKey = Guid.NewGuid() }, _ => { });
        await AddShareAsync(project.Id, Guid.NewGuid(), revoked: false);

        await _projects.DeleteAsync(project.Id, project.UserKey);

        await using var db = CreateDbContext();
        (await db.ProjectShares.AnyAsync()).ShouldBeFalse();
    }

    private async Task AddShareAsync(Guid projectId, Guid recipient, bool revoked)
    {
        await using var db = CreateDbContext();
        db.ProjectShares.Add(new AIProjectShareEntity
        {
            Id = Guid.NewGuid(),
            ProjectId = projectId,
            SharedWithUserKey = recipient,
            SharedByUserKey = Guid.NewGuid(),
            ScopeMode = (int)AIConversationShareScopeMode.Collaborative,
            DateShared = DateTime.UtcNow,
            DateRevoked = revoked ? DateTime.UtcNow : null,
        });
        await db.SaveChangesAsync();
    }

    private async Task MigrateAsync()
    {
        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
    }

    private UmbracoAIConversationsDbContext CreateDbContext()
    {
        ConnectionStrings connection = GetRequiredService<IOptionsMonitor<ConnectionStrings>>().CurrentValue;
        var options = new DbContextOptionsBuilder<UmbracoAIConversationsDbContext>();
        UmbracoAIConversationsDbContext.ConfigureProvider(options, connection.ConnectionString, connection.ProviderName);
        return new UmbracoAIConversationsDbContext(options.Options);
    }
}
