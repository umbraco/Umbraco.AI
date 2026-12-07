// S2.3, S5.1, S5.4 - Storage for collaborative conversations
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Moq;

using NUnit.Framework;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Persistence;
using Umbraco.AI.Agent.Conversations.Persistence.Conversations;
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
/// Feature: the conversation store keeps who sent each message and who attached each context and
/// resource. Runs the real repository on SQLite, against the real conversation migrations.
/// </summary>
[TestFixture]
[UmbracoTest(Database = UmbracoTestOptions.Database.NewEmptyPerTest)]
internal sealed class CollaborationStorageTests : UmbracoIntegrationTest
{
    private EFCoreAIConversationRepository _repository = null!;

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
    public async Task ApplyMigrationsAndCreateRepository()
    {
        await using (var migrationContext = new UmbracoAIConversationsDbContext(BuildOptions()))
        {
            await migrationContext.Database.MigrateAsync();
        }

        // Resource settings are null in these tests, so the serializer is never called.
        _repository = new EFCoreAIConversationRepository(
            GetRequiredService<IEFCoreScopeProvider<UmbracoAIConversationsDbContext>>(),
            new AIConversationEntityFactory(
                Mock.Of<IAIEditableModelSerializer>(),
                new AIContextResourceTypeCollection(() => [])));
    }

    // S5.1 - Given contexts attached by different people, when the conversation is read back, then
    // the ids keep their order and each one keeps who attached it
    [Test]
    public async Task Contexts_RoundTrip_KeepOrderAndWhoAddedThem()
    {
        Guid owner = Guid.NewGuid(), member = Guid.NewGuid();
        Guid first = Guid.NewGuid(), second = Guid.NewGuid(), legacy = Guid.NewGuid();

        AIConversation created = await _repository.CreateAsync(NewConversation(owner, c =>
        {
            c.ContextIds = [first, second, legacy];
            c.ContextAddedBy = new Dictionary<Guid, Guid> { [first] = owner, [second] = member };
        }));

        AIConversation read = (await _repository.GetByIdAsync(created.Id))!;
        read.ContextIds.ShouldBe([first, second, legacy]);
        read.ContextAddedBy[first].ShouldBe(owner);
        read.ContextAddedBy[second].ShouldBe(member);
        read.ContextAddedBy.ContainsKey(legacy).ShouldBeFalse();
    }

    // S5.4 - Given a row written before this feature as a plain id array, when it is read, then its
    // ids load with no attribution
    [Test]
    public async Task Contexts_InTheOldPlainIdForm_StillRead()
    {
        AIConversation created = await _repository.CreateAsync(NewConversation(Guid.NewGuid(), _ => { }));
        Guid a = Guid.NewGuid(), b = Guid.NewGuid();

        await using (var db = new UmbracoAIConversationsDbContext(BuildOptions()))
        {
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE umbracoAIConversationsConversation SET Contexts = {0} WHERE Id = {1}",
                $"[\"{a}\",\"{b}\"]",
                created.Id);
        }

        AIConversation read = (await _repository.GetByIdAsync(created.Id))!;
        read.ContextIds.ShouldBe([a, b]);
        read.ContextAddedBy.ShouldBeEmpty();
    }

    // S5.4 - Given more contexts than the old 4000-character column could hold with attribution,
    // when the conversation is saved, then it saves and reads back whole
    [Test]
    public async Task Contexts_WithMoreThanTheOldColumnHeld_SaveAndRead()
    {
        Guid owner = Guid.NewGuid();
        List<Guid> ids = Enumerable.Range(0, 120).Select(_ => Guid.NewGuid()).ToList();

        AIConversation created = await _repository.CreateAsync(NewConversation(owner, c =>
        {
            c.ContextIds = ids;
            c.ContextAddedBy = ids.ToDictionary(id => id, _ => owner);
        }));

        AIConversation read = (await _repository.GetByIdAsync(created.Id))!;
        read.ContextIds.ShouldBe(ids);
        read.ContextAddedBy.Count.ShouldBe(120);
    }

    // S5.1 - Given a resource attached by a member, when the conversation is read back, then the
    // resource keeps who attached it
    [Test]
    public async Task Resources_RoundTrip_KeepWhoAddedThem()
    {
        Guid member = Guid.NewGuid();
        AIConversation created = await _repository.CreateAsync(NewConversation(Guid.NewGuid(), c =>
            c.Resources =
            [
                new AIAttachedResource { Id = Guid.NewGuid(), ResourceTypeId = "text", Name = "Notes", AddedByUserKey = member },
                new AIAttachedResource { Id = Guid.NewGuid(), ResourceTypeId = "text", Name = "Old", SortOrder = 1 },
            ]));

        AIConversation read = (await _repository.GetByIdAsync(created.Id))!;
        read.Resources.Single(r => r.Name == "Notes").AddedByUserKey.ShouldBe(member);
        read.Resources.Single(r => r.Name == "Old").AddedByUserKey.ShouldBeNull();
    }

    // S2.3 - Given a user message from a member, when it is stored and read back, then it keeps its
    // sender
    [Test]
    public async Task Messages_RoundTrip_KeepTheirSender()
    {
        Guid member = Guid.NewGuid();
        AIConversation created = await _repository.CreateAsync(NewConversation(Guid.NewGuid(), _ => { }));

        await _repository.AddMessagesAsync(
            created.Id,
            [
                new AIMessage { Id = Guid.NewGuid(), Role = "user", ContentJson = "{}", SenderUserKey = member },
                new AIMessage { Id = Guid.NewGuid(), Role = "assistant", ContentJson = "{}" },
            ]);

        IReadOnlyList<AIMessage> messages = await _repository.GetMessagesAsync(created.Id);
        messages[0].SenderUserKey.ShouldBe(member);
        messages[1].SenderUserKey.ShouldBeNull();
    }

    private static AIConversation NewConversation(Guid owner, Action<AIConversation> configure)
    {
        var conversation = new AIConversation
        {
            Id = Guid.NewGuid(),
            UserKey = owner,
            DateCreated = DateTime.UtcNow,
            DateModified = DateTime.UtcNow,
        };
        configure(conversation);
        return conversation;
    }

    private DbContextOptions<UmbracoAIConversationsDbContext> BuildOptions()
    {
        ConnectionStrings connection = GetRequiredService<IOptionsMonitor<ConnectionStrings>>().CurrentValue;
        var optionsBuilder = new DbContextOptionsBuilder<UmbracoAIConversationsDbContext>();
        UmbracoAIConversationsDbContext.ConfigureProvider(optionsBuilder, connection.ConnectionString, connection.ProviderName);
        return optionsBuilder.Options;
    }
}
