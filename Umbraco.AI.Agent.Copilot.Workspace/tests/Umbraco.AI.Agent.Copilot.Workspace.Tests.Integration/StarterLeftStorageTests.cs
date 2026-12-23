using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Moq;

using NUnit.Framework;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Access;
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

using Level = Umbraco.AI.Agent.Conversations.Core.Access.AIConversationAccessLevel;
using Mode = Umbraco.AI.Agent.Conversations.Core.Conversations.AIConversationShareScopeMode;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Integration;

/// <summary>
/// A chat stays with its project (SPEC R21), on SQLite: who the writes accept while its starter isn't a
/// collaborator on the project, and that nothing is rewritten when they leave or come back.
/// </summary>
[TestFixture]
[UmbracoTest(Database = UmbracoTestOptions.Database.NewEmptyPerTest)]
internal sealed class StarterLeftStorageTests : UmbracoIntegrationTest
{
    public enum Departure
    {
        Left,
        Removed,
        SharingStopped,
        MadeViewer,
    }

    private readonly Guid _projectOwner = Guid.NewGuid();
    private readonly Guid _starter = Guid.NewGuid();
    private readonly Guid _member = Guid.NewGuid();

    private EFCoreAIConversationRepository _conversations = null!;
    private EFCoreAIConversationShareRepository _chatShares = null!;
    private EFCoreAIProjectRepository _projects = null!;
    private EFCoreAIProjectShareRepository _shares = null!;
    private AIConversationAccessService _access = null!;
    private Guid _project;
    private Guid _chat;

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
    public async Task CreateTheStartersChat()
    {
        await using (var db = CreateDbContext())
        {
            await db.Database.MigrateAsync();
        }

        var scopes = GetRequiredService<IEFCoreScopeProvider<UmbracoAIConversationsDbContext>>();
        var serializer = Mock.Of<IAIEditableModelSerializer>();
        var resourceTypes = new AIContextResourceTypeCollection(() => []);
        _conversations = new EFCoreAIConversationRepository(scopes, new AIConversationEntityFactory(serializer, resourceTypes));
        _chatShares = new EFCoreAIConversationShareRepository(scopes);
        _projects = new EFCoreAIProjectRepository(scopes, new AIProjectFactory(serializer, resourceTypes));
        _shares = new EFCoreAIProjectShareRepository(scopes);
        _access = new AIConversationAccessService(_conversations, _chatShares, _projects, _shares);

        _project = (await _projects.SaveAsync(new AIProject { Name = "P", UserKey = _projectOwner }, _ => { })).Id;
        await ShareAsync(_starter);
        await ShareAsync(_member);
        _chat = (await _conversations.CreateAsync(
            new AIConversation { UserKey = _starter, ProjectId = _project, Title = "Chat" })).Id;
        await _conversations.AddMessagesAsync(
            _chat,
            [
                new AIMessage { Id = Guid.NewGuid(), Role = "user", ContentJson = "{}", SenderUserKey = _starter },
                new AIMessage { Id = Guid.NewGuid(), Role = "assistant", ContentJson = "[]" },
            ]);
    }

    [Test]
    public async Task TheStarterHasNoneOfTheOwnersWritesOnceTheyAreNoLongerACollaborator([Values] Departure departure)
    {
        await DepartAsync(departure);

        await Should.ThrowAsync<InvalidOperationException>(() => RenameAsync(_starter));
        await Should.ThrowAsync<InvalidOperationException>(
            () => _conversations.DeleteMessagesAfterLastUserMessageAsync(_chat, _starter));
        (await _conversations.UpdateAttachmentsAsync(_chat, _starter, (_, _) => { })).ShouldBeNull();
        (await _conversations.DeleteAsync(_chat, _starter)).ShouldBeFalse();
        (await _chatShares.SaveAsync(NewChatShare(_starter, Guid.NewGuid()))).ShouldBeNull();
        (await _chatShares.RevokeAllAsync(_chat, _starter)).ShouldBeNull();
        (await _chatShares.TransferOwnerAsync(_chat, _starter, _member, leave: false))
            .ShouldBe(AIConversationTransferResult.NotOwner);
        (await _chatShares.LeaveAsync(_chat, _starter)).ShouldBe(AIConversationLeaveResult.NotShared);
        // A project Viewer still has it in their list, to read.
        (await ListAsync(_starter)).ShouldBe(departure == Departure.MadeViewer ? [_chat] : []);
        (await _conversations.ExistsByProjectAsync(_starter, _project)).ShouldBeFalse();
        (await ReadAsync()).Title.ShouldBe("Chat");
    }

    [Test]
    public async Task TheProjectOwnerHasThemInstead([Values] Departure departure)
    {
        await DepartAsync(departure);

        (await _access.GetConversationAccessAsync(_chat, _projectOwner)).ShouldBe(Level.Owner);
        await RenameAsync(_projectOwner);
        (await _conversations.DeleteMessagesAfterLastUserMessageAsync(_chat, _projectOwner)).ShouldBe(1);
        bool? isOwner = null;
        await _conversations.UpdateAttachmentsAsync(_chat, _projectOwner, (_, owner) => isOwner = owner);
        isOwner.ShouldBe(true);
        (await _chatShares.SaveAsync(NewChatShare(_projectOwner, Guid.NewGuid()))).ShouldNotBeNull();
        (await _chatShares.RevokeAllAsync(_chat, _projectOwner)).ShouldNotBeNull().Count.ShouldBe(1);
        (await _chatShares.TransferOwnerAsync(_chat, _projectOwner, _projectOwner, leave: false))
            .ShouldBe(AIConversationTransferResult.NotOwner);
        (await _conversations.DeleteAsync(_chat, _projectOwner)).ShouldBeTrue();
        (await _projects.DeleteAsync(_project, _projectOwner)).ShouldBe(AIProjectDeleteResult.Deleted);
    }

    [Test]
    public async Task AnotherMemberGainsNothing(
        [Values(Departure.Left, Departure.Removed, Departure.MadeViewer)] Departure departure)
    {
        await DepartAsync(departure);

        (await _access.GetConversationAccessAsync(_chat, _member)).ShouldBe(Level.Collaborator);
        await Should.ThrowAsync<InvalidOperationException>(() => RenameAsync(_member));
        bool? isOwner = null;
        await _conversations.UpdateAttachmentsAsync(_chat, _member, (_, owner) => isOwner = owner);
        isOwner.ShouldBe(false);
        (await _conversations.DeleteAsync(_chat, _member)).ShouldBeFalse();
    }

    [Test]
    public async Task TheStandInCannotMoveTheChatOut()
    {
        await DepartAsync(Departure.Removed);
        var move = new AIConversation { Id = _chat, UserKey = _starter, Title = "Moved" };

        await Should.ThrowAsync<AIConversationMoveForbiddenException>(
            () => _conversations.UpdateAsync(move, _projectOwner, _ => { }));

        (await ReadAsync()).ProjectId.ShouldBe(_project);
    }

    [Test]
    public async Task LeavingAndComingBackRewritesNothing([Values] Departure departure)
    {
        AIConversation before = await ReadAsync();

        await DepartAsync(departure);
        await ShareAsync(_starter);

        AIConversation after = await ReadAsync();
        after.UserKey.ShouldBe(_starter);
        after.Version.ShouldBe(before.Version);
        (await _conversations.GetMessagesAsync(_chat))[0].SenderUserKey.ShouldBe(_starter);
        (await _access.GetConversationAccessAsync(_chat, _starter)).ShouldBe(Level.Owner);
        (await _access.GetConversationAccessAsync(_chat, _projectOwner)).ShouldBe(Level.Collaborator);
        await RenameAsync(_starter);
        await Should.ThrowAsync<InvalidOperationException>(() => RenameAsync(_projectOwner));
    }

    // The service read the chat before it was handed over; the write decides again.
    [Test]
    public async Task AnUpdateByTheOldOwnerAfterAHandOverIsRefused()
    {
        Guid outside = (await _conversations.CreateAsync(new AIConversation { UserKey = _starter })).Id;
        await _chatShares.SaveAsync(new AIConversationShare
        {
            ConversationId = outside,
            SharedByUserKey = _starter,
            SharedWithUserKey = _member,
            ScopeMode = Mode.Collaborative,
        });
        await _chatShares.TransferOwnerAsync(outside, _starter, _member, leave: false);

        await Should.ThrowAsync<InvalidOperationException>(() => _conversations.UpdateAsync(
            new AIConversation { Id = outside, UserKey = _starter, Title = "Renamed" }, _starter, _ => { }));

        (await _conversations.GetByIdAsync(outside))!.Title.ShouldBeNull();
    }

    [Test]
    public async Task ARunInFlightWhenItsSenderIsRemovedStillSavesUnderTheirName()
    {
        await DepartAsync(Departure.Removed);

        await _conversations.AddMessagesAsync(
            _chat, [new AIMessage { Id = Guid.NewGuid(), Role = "user", ContentJson = "{}", SenderUserKey = _starter }]);

        (await _conversations.GetMessagesAsync(_chat))[^1].SenderUserKey.ShouldBe(_starter);
    }

    [Test]
    public async Task TheStartersChatOutsideAProjectIsStillTheirs()
    {
        Guid outside = (await _conversations.CreateAsync(new AIConversation { UserKey = _starter })).Id;

        await DepartAsync(Departure.Removed);

        (await ListAsync(_starter)).ShouldBe([outside]);
        (await _conversations.DeleteAsync(outside, _projectOwner)).ShouldBeFalse();
        (await _conversations.DeleteAsync(outside, _starter)).ShouldBeTrue();
    }

    private async Task DepartAsync(Departure departure)
    {
        switch (departure)
        {
            case Departure.Left:
                await _shares.LeaveAsync(_project, _starter);
                break;
            case Departure.Removed:
                await _shares.RevokeAsync(_project, _projectOwner, _starter);
                break;
            case Departure.SharingStopped:
                await _shares.RevokeAllAsync(_project, _projectOwner);
                break;
            case Departure.MadeViewer:
                await ShareAsync(_starter, Mode.Live);
                break;
        }
    }

    private Task ShareAsync(Guid userKey, Mode mode = Mode.Collaborative)
        => _shares.SaveAsync(new AIProjectShare
        {
            ProjectId = _project,
            SharedWithUserKey = userKey,
            SharedByUserKey = _projectOwner,
            ScopeMode = mode,
        });

    private AIConversationShare NewChatShare(Guid by, Guid recipient) => new()
    {
        ConversationId = _chat,
        SharedByUserKey = by,
        SharedWithUserKey = recipient,
        ScopeMode = Mode.Live,
    };

    private Task RenameAsync(Guid actingUserKey)
        => _conversations.UpdateAsync(
            new AIConversation { Id = _chat, UserKey = _starter, ProjectId = _project, Title = "Renamed" },
            actingUserKey,
            _ => { });

    private async Task<AIConversation> ReadAsync() => (await _conversations.GetByIdAsync(_chat))!;

    private async Task<IReadOnlyList<Guid>> ListAsync(Guid userKey)
        => (await _conversations.GetPagedAsync(userKey, 0, 10)).Items.Select(c => c.Id).ToList();

    private UmbracoAIConversationsDbContext CreateDbContext()
    {
        ConnectionStrings connection = GetRequiredService<IOptionsMonitor<ConnectionStrings>>().CurrentValue;
        var options = new DbContextOptionsBuilder<UmbracoAIConversationsDbContext>();
        UmbracoAIConversationsDbContext.ConfigureProvider(options, connection.ConnectionString, connection.ProviderName);
        return new UmbracoAIConversationsDbContext(options.Options);
    }
}
