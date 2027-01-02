using Microsoft.Agents.AI;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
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
using Umbraco.AI.Agent.Core.FileStore;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.EditableModels;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Persistence.EFCore.Scoping;
using Umbraco.Cms.Tests.Common.Testing;
using Umbraco.Cms.Tests.Integration.Testing;
using Umbraco.Extensions;

using Mode = Umbraco.AI.Agent.Conversations.Core.Conversations.AIConversationShareScopeMode;
using Result = Umbraco.AI.Agent.Conversations.Core.Conversations.AIConversationTransferResult;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Integration;

/// <summary>
/// Sharing, leaving, stop sharing and handing over on SQLite: what each writes and what each refuses.
/// </summary>
[TestFixture]
[UmbracoTest(Database = UmbracoTestOptions.Database.NewEmptyPerTest)]
internal sealed class ConversationOwnershipStorageTests : UmbracoIntegrationTest
{
    private readonly Guid _owner = Guid.NewGuid();
    private readonly Guid _member = Guid.NewGuid();
    private readonly Guid _third = Guid.NewGuid();

    private EFCoreAIConversationRepository _conversations = null!;
    private EFCoreAIConversationShareRepository _shares = null!;
    private EFCoreAIProjectRepository _projects = null!;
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
    public async Task CreateChat()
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
        _shares = new EFCoreAIConversationShareRepository(scopes);
        _chat = (await _conversations.CreateAsync(new AIConversation { UserKey = _owner })).Id;
    }

    // --- Shares ---

    [Test]
    public async Task ChangingARolesUpdatesTheShareInPlace()
    {
        await ShareAsync(_member, Mode.Live);

        var result = await _shares.SaveAsync(NewShare(_member, Mode.Collaborative));

        result!.Value.WasCreated.ShouldBeFalse();
        (await ActiveAsync()).ShouldHaveSingleItem().ScopeMode.ShouldBe(Mode.Collaborative);
    }

    [Test]
    public async Task SharingByAUserWhoNoLongerOwnsTheChatWritesNothing()
    {
        AIConversationShare share = NewShare(_third, Mode.Collaborative);
        share.SharedByUserKey = _member;

        (await _shares.SaveAsync(share)).ShouldBeNull();

        (await ActiveAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task SharingWithTheOwnerWritesNothing()
    {
        (await _shares.SaveAsync(NewShare(_owner, Mode.Collaborative))).ShouldBeNull();

        (await ActiveAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task RemovingByAUserWhoDoesNotOwnTheChatWritesNothing()
    {
        await ShareAsync(_third, Mode.Collaborative);

        (await _shares.RevokeAsync(_chat, _member, _third)).ShouldBeFalse();

        (await ActiveAsync()).ShouldHaveSingleItem();
    }

    // --- Leave and stop sharing ---

    [Test]
    public async Task LeavingRevokesOnlyYourOwnShareAndKeepsTheRow()
    {
        await ShareAsync(_member, Mode.Collaborative);
        await ShareAsync(_third, Mode.Collaborative);

        (await _shares.LeaveAsync(_chat, _member)).ShouldBe(AIConversationLeaveResult.Left);

        (await ActiveAsync()).ShouldHaveSingleItem().SharedWithUserKey.ShouldBe(_third);
        (await AllSharesAsync()).Count.ShouldBe(2);
    }

    [Test]
    public async Task TheOwnerCannotLeave()
        => (await _shares.LeaveAsync(_chat, _owner)).ShouldBe(AIConversationLeaveResult.IsOwner);

    [Test]
    public async Task LeavingAChatNotSharedWithYouSaysSo()
        => (await _shares.LeaveAsync(_chat, _member)).ShouldBe(AIConversationLeaveResult.NotShared);

    [Test]
    public async Task StopSharingRevokesEveryShareAndKeepsMessages()
    {
        await ShareAsync(_member, Mode.Collaborative);
        await ShareAsync(_third, Mode.Live);
        await _conversations.AddMessagesAsync(_chat, [NewMessage("user", _member)]);

        IReadOnlyList<Guid>? removed = await _shares.RevokeAllAsync(_chat, _owner);

        removed.ShouldNotBeNull().ShouldBe([_member, _third], ignoreOrder: true);
        (await ActiveAsync()).ShouldBeEmpty();
        (await _conversations.GetMessagesAsync(_chat)).ShouldHaveSingleItem();
        (await _conversations.GetByIdAsync(_chat))!.UserKey.ShouldBe(_owner);
    }

    [Test]
    public async Task StopSharingByAUserWhoDoesNotOwnTheChatWritesNothing()
    {
        await ShareAsync(_third, Mode.Collaborative);

        (await _shares.RevokeAllAsync(_chat, _member)).ShouldBeNull();

        (await ActiveAsync()).ShouldHaveSingleItem();
    }

    // --- Senders ---

    [Test]
    public async Task AUserMessageWithNoSenderIsRefusedAndNothingIsSaved()
    {
        await Should.ThrowAsync<ArgumentException>(
            () => _conversations.AddMessagesAsync(_chat, [NewMessage("assistant", null), NewMessage("user", null)]));

        (await _conversations.GetMessagesAsync(_chat)).ShouldBeEmpty();
    }

    [Test]
    public async Task ARunInFlightAcrossAHandOverStoresTheUserWhoSentIt()
    {
        await ShareAsync(_member, Mode.Collaborative);
        var security = new Mock<IBackOfficeSecurity>();
        security.SetupGet(x => x.CurrentUser).Returns(Mock.Of<IUser>(u => u.Key == _owner));
        var provider = new ConversationChatHistoryProvider(
            _conversations,
            Mock.Of<IAIFileStore>(),
            Mock.Of<IAIRuntimeContextAccessor>(),
            NullLogger<ConversationChatHistoryProvider>.Instance,
            new AIRepeatedTurnRepairer(_conversations, NullLogger<AIRepeatedTurnRepairer>.Instance),
            Mock.Of<IBackOfficeSecurityAccessor>(a => a.BackOfficeSecurity == security.Object),
            Mock.Of<IUserService>(),
            new AIMemoryTextRedactor(Mock.Of<IAIMemoryService>(), new AIMemorySpaceResolverCollection(() => [])));
        var session = new TestSession();
        provider.BindConversation(session, _chat);

        (await TransferAsync()).ShouldBe(Result.Transferred);
#pragma warning disable MAAI001 // InvokedContext is marked evaluation-only.
        await provider.InvokedAsync(new ChatHistoryProvider.InvokedContext(
            Mock.Of<AIAgent>(), session, [new ChatMessage(ChatRole.User, "Hello")], []));
#pragma warning restore MAAI001

        (await _conversations.GetMessagesAsync(_chat)).ShouldHaveSingleItem().SenderUserKey.ShouldBe(_owner);
    }

    // --- Hand over ---

    [Test]
    public async Task HandingOverKeepsTheSavedSessionStateUnderTheOldOwner()
    {
        await ShareAsync(_member, Mode.Collaborative);
        await _conversations.UpdateSessionStateJsonAsync(_chat, (_, _) => """{"mark":"old"}""");

        (await TransferAsync()).ShouldBe(Result.Transferred);

        var stored = await _conversations.GetSessionStateJsonAsync(_chat);
        AIConversationSessionStates.Read(stored, _member, _member).ShouldBeNull();
        AIConversationSessionStates.Read(stored, _owner, _member).ShouldNotBeNull();
    }

    [Test]
    public async Task HandingOverChangesTheOwnerAndSwapsTheShares()
    {
        await ShareAsync(_member, Mode.Collaborative);

        (await TransferAsync()).ShouldBe(Result.Transferred);

        (await _conversations.GetByIdAsync(_chat))!.UserKey.ShouldBe(_member);
        AIConversationShare share = (await ActiveAsync()).ShouldHaveSingleItem();
        share.SharedWithUserKey.ShouldBe(_owner);
        share.SharedByUserKey.ShouldBe(_member);
        share.ScopeMode.ShouldBe(Mode.Collaborative);
        (await AllSharesAsync()).Count.ShouldBe(2);
    }

    [Test]
    public async Task HandingOverAndLeavingLeavesTheOldOwnerNoShare()
    {
        await ShareAsync(_member, Mode.Collaborative);

        await TransferAsync(leave: true);

        (await ActiveAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task AChatCanBeHandedBack()
    {
        await ShareAsync(_member, Mode.Collaborative);
        await TransferAsync();

        (await _shares.TransferOwnerAsync(_chat, _member, _owner, leave: false)).ShouldBe(Result.Transferred);

        (await _conversations.GetByIdAsync(_chat))!.UserKey.ShouldBe(_owner);
        (await ActiveAsync()).ShouldHaveSingleItem().SharedWithUserKey.ShouldBe(_member);
    }

    [Test]
    public async Task HandingOverRecordsTheOldOwnerOnEverythingWithNobodyRecorded()
    {
        Guid unrecorded = Guid.NewGuid(), recorded = Guid.NewGuid();
        AIConversation chat = await _conversations.CreateAsync(new AIConversation
        {
            UserKey = _owner,
            ContextIds = [unrecorded, recorded],
            ContextAddedBy = new Dictionary<Guid, Guid> { [recorded] = _third },
            Resources =
            [
                new AIAttachedResource { ResourceTypeId = "text", Name = "unrecorded", SortOrder = 0 },
                new AIAttachedResource { ResourceTypeId = "text", Name = "recorded", SortOrder = 1, AddedByUserKey = _third },
            ],
        });
        _chat = chat.Id;
        await ShareAsync(_member, Mode.Collaborative);
        await AddOldMessageAsync();
        await _conversations.AddMessagesAsync(_chat, [NewMessage("assistant", null), NewMessage("user", _third)]);

        await TransferAsync();

        (await _conversations.GetMessagesAsync(_chat)).Select(m => m.SenderUserKey).ShouldBe([_owner, null, _third]);
        AIConversation read = (await _conversations.GetByIdAsync(_chat))!;
        read.ContextIds.ShouldBe([unrecorded, recorded]);
        read.ContextAddedBy[unrecorded].ShouldBe(_owner);
        read.ContextAddedBy[recorded].ShouldBe(_third);
        read.Resources.Select(r => r.AddedByUserKey).ShouldBe([_owner, _third]);
    }

    [Test]
    public async Task HandingOverLeavesAnUnreadableContextListAsItIs()
    {
        await ShareAsync(_member, Mode.Collaborative);
        await using (var db = CreateDbContext())
        {
            await db.Conversations.Where(c => c.Id == _chat)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.Contexts, "{not json"));
        }

        (await TransferAsync()).ShouldBe(Result.Transferred);

        await using var read = CreateDbContext();
        (await read.Conversations.SingleAsync(c => c.Id == _chat)).Contexts.ShouldBe("{not json");
    }

    [TestCase(Mode.Live)]
    [TestCase(Mode.Snapshot)]
    public async Task AViewerCannotBeMadeOwner(Mode mode)
    {
        await ShareAsync(_member, mode);

        (await TransferAsync()).ShouldBe(Result.NotCollaborator);

        (await _conversations.GetByIdAsync(_chat))!.UserKey.ShouldBe(_owner);
    }

    [Test]
    public async Task ARemovedCollaboratorCannotBeMadeOwner()
    {
        await ShareAsync(_member, Mode.Collaborative);
        await _shares.LeaveAsync(_chat, _member);

        (await TransferAsync()).ShouldBe(Result.NotCollaborator);
    }

    [Test]
    public async Task TheOwnerCannotBeMadeOwnerAgain()
        => (await _shares.TransferOwnerAsync(_chat, _owner, _owner, leave: true)).ShouldBe(Result.NotCollaborator);

    [Test]
    public async Task ASecondHandOverByTheOldOwnerFails()
    {
        await ShareAsync(_member, Mode.Collaborative);
        await ShareAsync(_third, Mode.Collaborative);
        await TransferAsync();

        (await _shares.TransferOwnerAsync(_chat, _owner, _third, leave: false)).ShouldBe(Result.NotOwner);

        (await _conversations.GetByIdAsync(_chat))!.UserKey.ShouldBe(_member);
    }

    [Test]
    public async Task AFailedHandOverChangesNothing()
    {
        await ShareAsync(_member, Mode.Collaborative);
        await AddOldMessageAsync();
        await using (var db = CreateDbContext())
        {
            // The old owner's share is the last thing inserted.
            await db.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER failShare BEFORE INSERT ON umbracoAIConversationsShare BEGIN SELECT RAISE(ABORT, 'refused'); END;");
        }

        await Should.ThrowAsync<DbUpdateException>(() => TransferAsync());

        (await _conversations.GetByIdAsync(_chat))!.UserKey.ShouldBe(_owner);
        (await _conversations.GetMessagesAsync(_chat)).Single().SenderUserKey.ShouldBeNull();
        (await ActiveAsync()).ShouldHaveSingleItem().SharedWithUserKey.ShouldBe(_member);
    }

    [Test]
    public async Task AProjectMemberCanBeMadeOwnerAndAProjectMemberWhoStaysGetsNoShareOfTheirOwn()
    {
        AIProject project = await NewProjectAsync(projectOwner: _owner, collaborator: _member);
        _chat = (await _conversations.CreateAsync(new AIConversation { UserKey = _owner, ProjectId = project.Id })).Id;

        (await TransferAsync()).ShouldBe(Result.Transferred);

        (await AllSharesAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task AProjectViewerCannotBeMadeOwner()
    {
        AIProject project = await NewProjectAsync(projectOwner: _third, collaborator: _member, mode: Mode.Live);
        await AddProjectShareAsync(project, _owner, Mode.Collaborative);
        _chat = (await _conversations.CreateAsync(new AIConversation { UserKey = _owner, ProjectId = project.Id })).Id;

        (await TransferAsync()).ShouldBe(Result.NotCollaborator);
    }

    // --- Writes that must hold at the time of the write ---

    [Test]
    public async Task AnAttachmentSaveByARemovedMemberWritesNothing()
    {
        await ShareAsync(_member, Mode.Collaborative);
        await _shares.LeaveAsync(_chat, _member);
        var applied = false;

        (await _conversations.UpdateAttachmentsAsync(_chat, _member, (_, _) => applied = true)).ShouldBeNull();

        applied.ShouldBeFalse();
    }

    [Test]
    public async Task AnAttachmentSaveByAProjectMemberIsAllowed()
    {
        AIProject project = await NewProjectAsync(projectOwner: _third, collaborator: _member);
        await AddProjectShareAsync(project, _owner, Mode.Collaborative);
        _chat = (await _conversations.CreateAsync(new AIConversation { UserKey = _owner, ProjectId = project.Id })).Id;

        (await _conversations.UpdateAttachmentsAsync(_chat, _member, (_, _) => { })).ShouldNotBeNull();
    }

    [Test]
    public async Task ADeleteByAUserWhoNoLongerOwnsTheChatKeepsIt()
    {
        (await _conversations.DeleteAsync(_chat, _member)).ShouldBeFalse();

        (await _conversations.GetByIdAsync(_chat)).ShouldNotBeNull();
    }

    // --- Helpers ---

    private Task<Result> TransferAsync(bool leave = false)
        => _shares.TransferOwnerAsync(_chat, _owner, _member, leave);

    private AIConversationShare NewShare(Guid recipient, Mode mode) => new()
    {
        ConversationId = _chat,
        SharedWithUserKey = recipient,
        SharedByUserKey = _owner,
        ScopeMode = mode,
    };

    private Task ShareAsync(Guid recipient, Mode mode) => _shares.SaveAsync(NewShare(recipient, mode));

    private Task<IReadOnlyList<AIConversationShare>> ActiveAsync() => _shares.GetActiveByConversationAsync(_chat);

    private async Task<List<AIConversationShareEntity>> AllSharesAsync()
    {
        await using var db = CreateDbContext();
        return await db.ConversationShares.Where(s => s.ConversationId == _chat).ToListAsync();
    }

    private async Task<AIProject> NewProjectAsync(Guid projectOwner, Guid collaborator, Mode mode = Mode.Collaborative)
    {
        AIProject project = await _projects.SaveAsync(new AIProject { Name = "P", UserKey = projectOwner }, _ => { });
        await AddProjectShareAsync(project, collaborator, mode);
        return project;
    }

    private async Task AddProjectShareAsync(AIProject project, Guid recipient, Mode mode)
    {
        await using var db = CreateDbContext();
        db.ProjectShares.Add(new AIProjectShareEntity
        {
            Id = Guid.NewGuid(),
            ProjectId = project.Id,
            SharedWithUserKey = recipient,
            SharedByUserKey = project.UserKey,
            ScopeMode = (int)mode,
            DateShared = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
    }

    // A user message from before sharing has no sender. The repository no longer writes one like that.
    private async Task AddOldMessageAsync()
    {
        AIMessage message = NewMessage("user", _owner);
        await _conversations.AddMessagesAsync(_chat, [message]);
        await using var db = CreateDbContext();
        await db.Messages.Where(m => m.Id == message.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.SenderUserKey, (Guid?)null));
    }

    private sealed class TestSession : AgentSession;

    private static AIMessage NewMessage(string role, Guid? sender) => new()
    {
        Id = Guid.NewGuid(),
        Role = role,
        ContentJson = "{}",
        SenderUserKey = sender,
    };

    private UmbracoAIConversationsDbContext CreateDbContext()
    {
        ConnectionStrings connection = GetRequiredService<IOptionsMonitor<ConnectionStrings>>().CurrentValue;
        var options = new DbContextOptionsBuilder<UmbracoAIConversationsDbContext>();
        UmbracoAIConversationsDbContext.ConfigureProvider(options, connection.ConnectionString, connection.ProviderName);
        return new UmbracoAIConversationsDbContext(options.Options);
    }
}
