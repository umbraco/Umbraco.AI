using System.Data.Common;
using System.Text.RegularExpressions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using Moq;

using NUnit.Framework;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Conversations.Persistence;
using Umbraco.AI.Agent.Conversations.Persistence.Conversations;
using Umbraco.AI.Agent.Conversations.Persistence.Projects;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.EditableModels;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Persistence.EFCore.Scoping;
using Umbraco.Cms.Tests.Common.Testing;
using Umbraco.Cms.Tests.Integration.Testing;
using Umbraco.Extensions;

using Mode = Umbraco.AI.Agent.Conversations.Core.Conversations.AIConversationShareScopeMode;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Integration;

/// <summary>
/// A waiting approval request is cancelled, on SQLite, when whoever asked can no longer send to the chat, and
/// stays cancelled when they are let back in.
/// </summary>
[TestFixture]
[UmbracoTest(Database = UmbracoTestOptions.Database.NewEmptyPerTest)]
internal sealed class ApprovalAccessStorageTests : UmbracoIntegrationTest
{
    public enum Change
    {
        Revoked,
        Left,
        Downgraded,
        SharingStopped,
        HandedOverAndLeft,
    }

    private readonly Guid _owner = Guid.NewGuid();
    private readonly Guid _member = Guid.NewGuid();
    private readonly Guid _heir = Guid.NewGuid();

    private readonly Commands _commands = new();

    private EFCoreAIConversationRepository _conversations = null!;
    private EFCoreAIConversationShareRepository _chatShares = null!;
    private EFCoreAIProjectRepository _projects = null!;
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
            {
                UmbracoAIConversationsDbContext.ConfigureProvider(options, connectionString, providerName);
                options.AddInterceptors(_commands);
            },
            shareUmbracoConnection: true);
    }

    [SetUp]
    public async Task CreateStores()
    {
        await using (var db = GetRequiredService<IDbContextFactory<UmbracoAIConversationsDbContext>>().CreateDbContext())
        {
            await db.Database.MigrateAsync();
        }

        var scopes = GetRequiredService<IEFCoreScopeProvider<UmbracoAIConversationsDbContext>>();
        var serializer = Mock.Of<IAIEditableModelSerializer>();
        var resourceTypes = new AIContextResourceTypeCollection(() => []);
        _conversations = new EFCoreAIConversationRepository(scopes, new AIConversationEntityFactory(serializer, resourceTypes));
        _chatShares = new EFCoreAIConversationShareRepository(scopes);
        _projects = new EFCoreAIProjectRepository(scopes, new AIProjectFactory(serializer, resourceTypes));
        _projectShares = new EFCoreAIProjectShareRepository(scopes);
    }

    // The member asks in a chat shared with them; the heir is another collaborator.
    [TestCase(Change.Revoked)]
    [TestCase(Change.Left)]
    [TestCase(Change.Downgraded)]
    [TestCase(Change.SharingStopped)]
    public async Task InASharedChat_LosingTheChat_CancelsTheirRequestForGood(Change change)
    {
        var chat = await CreateChatAsync(null);
        await ShareChatAsync(chat, _member, Mode.Collaborative);
        await ShareChatAsync(chat, _heir, Mode.Collaborative);
        await AskAsync(chat, _member, "theirs");
        await AskAsync(chat, _heir, "heirs");

        switch (change)
        {
            case Change.Revoked:
                (await _chatShares.RevokeAsync(chat, _owner, _member)).ShouldBeTrue();
                break;
            case Change.Left:
                await _chatShares.LeaveAsync(chat, _member);
                break;
            case Change.Downgraded:
                await ShareChatAsync(chat, _member, Mode.Live);
                break;
            default:
                (await _chatShares.RevokeAllAsync(chat, _owner)).ShouldNotBeNull();
                break;
        }

        await ShareChatAsync(chat, _member, Mode.Collaborative);

        var closures = await ClosuresAsync(chat);
        closures["theirs"].ShouldBe(AIToolApprovalClosure.AccessChanged);
        closures["heirs"].ShouldBe(change == Change.SharingStopped ? AIToolApprovalClosure.AccessChanged : null);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task HandingAChatOver_CancelsTheOldOwnersRequest_AndNobodyElses(bool leave)
    {
        var chat = await CreateChatAsync(null);
        await ShareChatAsync(chat, _member, Mode.Collaborative);
        await ShareChatAsync(chat, _heir, Mode.Collaborative);
        await AskAsync(chat, _owner, "owners");
        await AskAsync(chat, _member, "members");

        (await _chatShares.TransferOwnerAsync(chat, _owner, _heir, leave))
            .ShouldBe(AIConversationTransferResult.Transferred);

        var closures = await ClosuresAsync(chat);
        (closures["owners"], closures["members"]).ShouldBe((AIToolApprovalClosure.AccessChanged, null));
    }

    [TestCase(Change.Revoked)]
    [TestCase(Change.Left)]
    [TestCase(Change.Downgraded)]
    [TestCase(Change.SharingStopped)]
    [TestCase(Change.HandedOverAndLeft)]
    public async Task InAProjectChat_LosingTheProject_CancelsTheirRequestForGood(Change change)
    {
        var project = (await _projects.SaveAsync(new AIProject { Name = "P", UserKey = _owner }, _ => { })).Id;
        await ShareProjectAsync(project, _member, Mode.Collaborative);
        await ShareProjectAsync(project, _heir, Mode.Collaborative);
        var chat = await CreateChatAsync(project);
        var asker = change == Change.HandedOverAndLeft ? _owner : _member;
        await AskAsync(chat, asker, "theirs");
        await AskAsync(chat, _heir, "heirs");

        switch (change)
        {
            case Change.Revoked:
                (await _projectShares.RevokeAsync(project, _owner, _member)).ShouldBeTrue();
                break;
            case Change.Left:
                await _projectShares.LeaveAsync(project, _member);
                break;
            case Change.Downgraded:
                await ShareProjectAsync(project, _member, Mode.Live);
                break;
            case Change.SharingStopped:
                (await _projectShares.RevokeAllAsync(project, _owner)).ShouldNotBeNull();
                break;
            default:
                (await _projectShares.TransferOwnerAsync(project, _owner, _heir, leave: true))
                    .ShouldBe(AIConversationTransferResult.Transferred);
                break;
        }

        var closures = await ClosuresAsync(chat);
        closures["theirs"].ShouldBe(AIToolApprovalClosure.AccessChanged);
        closures["heirs"].ShouldBe(change == Change.SharingStopped ? AIToolApprovalClosure.AccessChanged : null);
    }

    [Test]
    public async Task HandingAProjectOver_DoesNotCancelWhatTheOldOwnerAskedInSomeoneElsesChat_WhileTheyStay()
    {
        var project = (await _projects.SaveAsync(new AIProject { Name = "P", UserKey = _owner }, _ => { })).Id;
        await ShareProjectAsync(project, _member, Mode.Collaborative);
        await ShareProjectAsync(project, _heir, Mode.Collaborative);
        var chat = (await _conversations.CreateAsync(
            new AIConversation { UserKey = _member, ProjectId = project, Title = "Chat" })).Id;
        await AskAsync(chat, _owner, "theirs");

        await _projectShares.TransferOwnerAsync(project, _owner, _heir, leave: false);

        (await ClosuresAsync(chat))["theirs"].ShouldBeNull();
    }

    [Test]
    public async Task MovingAChatOutOfTheProject_CancelsTheRequestsOfThoseWhoLoseIt()
    {
        var project = (await _projects.SaveAsync(new AIProject { Name = "P", UserKey = _owner }, _ => { })).Id;
        await ShareProjectAsync(project, _member, Mode.Collaborative);
        var chat = await CreateChatAsync(project);
        await AskAsync(chat, _member, "theirs");
        await AskAsync(chat, _owner, "owners");

        var conversation = (await _conversations.GetByIdAsync(chat))!;
        conversation.ProjectId = null;
        await _conversations.UpdateAsync(conversation, _owner, _ => { });

        var closures = await ClosuresAsync(chat);
        (closures["theirs"], closures["owners"]).ShouldBe((AIToolApprovalClosure.AccessChanged, null));
    }

    [Test]
    public async Task ARequestSavedAfterItsAskerLostTheChat_IsSavedCancelled()
    {
        var chat = await CreateChatAsync(null);
        await ShareChatAsync(chat, _member, Mode.Collaborative);
        await _chatShares.RevokeAsync(chat, _owner, _member);

        await AskAsync(chat, _member, "theirs");

        (await ClosuresAsync(chat))["theirs"].ShouldBe(AIToolApprovalClosure.AccessChanged);
    }

    [Test]
    public async Task ARemovedUsersRequests_AreCancelled()
    {
        var chat = await CreateChatAsync(null);
        await ShareChatAsync(chat, _member, Mode.Collaborative);
        await AskAsync(chat, _member, "theirs");
        await AskAsync(chat, _owner, "owners");

        await _conversations.CloseApprovalRequestsOfUserAsync(_member);

        var closures = await ClosuresAsync(chat);
        (closures["theirs"], closures["owners"]).ShouldBe((AIToolApprovalClosure.AccessChanged, null));
    }

    [Test]
    public async Task ClosingARequest_KeepsItsFirstMark_AndWhatElseIsStored()
    {
        var chat = await CreateChatAsync(null);
        await AskAsync(chat, _owner, "a");
        await AskAsync(chat, _owner, "b");

        await CloseAsync(chat, "a", AIToolApprovalClosure.Started);
        await CloseAsync(chat, "a", AIToolApprovalClosure.SameAction);

        var closures = await ClosuresAsync(chat);
        (closures["a"], closures["b"]).ShouldBe((AIToolApprovalClosure.Started, null));
        var request = (await RequestsAsync(chat)).First();
        ((FunctionCallContent)request.ToolCall).Arguments!.Keys.ShouldBe(["amount"]);
        AIRunSender.Of(request).ShouldBe(_owner);
    }

    // Requests stored by released code carry no asker: it is whoever sent the message before.
    [Test]
    public async Task HandingAChatOver_CancelsTheOldOwnersUnstampedRequest()
    {
        var chat = await CreateChatAsync(null);
        await ShareChatAsync(chat, _heir, Mode.Collaborative);
        await SayAsync(chat, _owner);
        await AskAsync(chat, null, "theirs");

        await _chatShares.TransferOwnerAsync(chat, _owner, _heir, leave: false);

        (await ClosuresAsync(chat))["theirs"].ShouldBe(AIToolApprovalClosure.AccessChanged);
    }

    [Test]
    public async Task ARemovedUsersUnstampedRequests_AreCancelled()
    {
        var chat = await CreateChatAsync(null);
        await ShareChatAsync(chat, _member, Mode.Collaborative);
        await SayAsync(chat, _member);
        await AskAsync(chat, null, "theirs");

        await _conversations.CloseApprovalRequestsOfUserAsync(_member);

        (await ClosuresAsync(chat))["theirs"].ShouldBe(AIToolApprovalClosure.AccessChanged);
    }

    // A provider without call ids gives every request the same id.
    [Test]
    public async Task ARemovedUsersRequestsThatShareAnId_AreCancelled()
    {
        var chat = await CreateChatAsync(null);
        await AskAsync(chat, _owner, "same");
        await AskAsync(chat, _owner, "same");

        await _conversations.CloseApprovalRequestsOfUserAsync(_owner);

        (await RequestsAsync(chat)).Select(AIToolApprovals.ClosureOf)
            .ShouldBe([AIToolApprovalClosure.AccessChanged, AIToolApprovalClosure.AccessChanged]);
    }

    [Test]
    public async Task OpenApprovals_AreThoseStillWaiting()
    {
        var chat = await CreateChatAsync(null);
        await ShareChatAsync(chat, _member, Mode.Collaborative);
        await ShareChatAsync(chat, _heir, Mode.Collaborative);
        await AskAsync(chat, _owner, "closed");
        await AskAsync(chat, _member, "waiting");
        await AskAsync(chat, _member, "also-waiting");
        await CloseAsync(chat, "closed", AIToolApprovalClosure.Denied);

        (await OpenApprovalsAsync(chat)).ShouldBe([(_member, "call-waiting"), (_member, "call-also-waiting")]);
    }

    // Requests stored by released code carry no asker: it is whoever sent the message before.
    [Test]
    public async Task OpenApprovals_ForAnUnstampedRequest_AreWhoeverSentTheMessageBeforeIt()
    {
        var chat = await CreateChatAsync(null);
        await ShareChatAsync(chat, _member, Mode.Collaborative);
        await SayAsync(chat, _member);
        await AskAsync(chat, null, "theirs");

        (await OpenApprovalsAsync(chat)).ShouldBe([(_member, "call-theirs")]);
    }

    [Test]
    public async Task OpenApprovals_OfAChatWithNoRequests_TakeOneQuery()
    {
        var chat = await CreateChatAsync(null);
        await SayAsync(chat, _owner);
        _commands.Seen.Clear();

        var open = await _conversations.GetOpenApprovalsAsync(chat);

        (open.Count, _commands.Seen.Count(sql => sql.Contains("umbracoAIConversations"))).ShouldBe((0, 1));
    }

    // Seeing the closed one mustn't count as having seen the open one.
    [Test]
    public async Task OpenApprovals_HaveNoCallId_WhenAnotherRequestHadTheSameOne()
    {
        var chat = await CreateChatAsync(null);
        await AskAsync(chat, _owner, "same");
        await CloseAsync(chat, "same", AIToolApprovalClosure.Denied);
        await AskAsync(chat, _owner, "same");

        (await OpenApprovalsAsync(chat)).ShouldBe([(_owner, (string?)null)]);
    }

    private async Task<IEnumerable<(Guid, string?)>> OpenApprovalsAsync(Guid chat)
        => (await _conversations.GetOpenApprovalsAsync(chat)).Select(a => (a.AskerUserKey, a.ToolCallId));

    [Test]
    public async Task ClosingRequests_SaysWhichWereStillOpen()
    {
        var chat = await CreateChatAsync(null);
        await AskAsync(chat, _owner, "a");
        await AskAsync(chat, _owner, "b");
        await CloseAsync(chat, "a", AIToolApprovalClosure.AccessChanged);

        var closed = await _conversations.CloseApprovalRequestsAsync(chat, new Dictionary<string, AIToolApprovalClosure>
        {
            ["a"] = AIToolApprovalClosure.Started,
            ["b"] = AIToolApprovalClosure.Started,
        });

        closed.ShouldBe(["b"]);
    }

    [Test]
    public async Task AddingAProjectMember_TouchesNoChatOrMessage()
    {
        var project = (await _projects.SaveAsync(new AIProject { Name = "P", UserKey = _owner }, _ => { })).Id;
        var chat = await CreateChatAsync(project);
        await AskAsync(chat, _owner, "waiting");
        _commands.Seen.Clear();

        await ShareProjectAsync(project, _member, Mode.Collaborative);

        _commands.Seen
            .Where(sql => Regex.IsMatch(sql, "umbracoAIConversations(Conversation|Message)(?!\\w)"))
            .ShouldBeEmpty();
    }

    // The change is already committed when the requests are closed, so a failure there is tried again.
    [Test]
    public async Task ClosingAfterAChange_IsTriedAgainWhenTheDatabaseRefuses()
    {
        var chat = await CreateChatAsync(null);
        await ShareChatAsync(chat, _member, Mode.Collaborative);
        await AskAsync(chat, _member, "theirs");
        _commands.FailNextReadOf = "umbracoAIConversationsMessage";

        (await _chatShares.RevokeAsync(chat, _owner, _member)).ShouldBeTrue();

        (await ClosuresAsync(chat))["theirs"].ShouldBe(AIToolApprovalClosure.AccessChanged);
    }

    // The reply is already stored, so throwing would have the run store it again.
    [Test]
    public async Task AReplyIsSaved_EvenWhenClosingAfterItKeepsFailing()
    {
        var chat = await CreateChatAsync(null);
        _commands.FailEveryReadOf = "SELECT DISTINCT";

        await AskAsync(chat, _owner, "theirs");

        _commands.FailEveryReadOf = null;
        (await RequestsAsync(chat)).Count.ShouldBe(1);
    }

    // A failure here would report the change as not made, and skip what is published about it.
    [Test]
    public async Task AChangeIsReportedAsMade_EvenWhenClosingAfterItKeepsFailing(
        [Values] bool inProject)
    {
        var project = inProject
            ? (await _projects.SaveAsync(new AIProject { Name = "P", UserKey = _owner }, _ => { })).Id
            : (Guid?)null;
        var chat = await CreateChatAsync(project);
        await (project is { } shared
            ? ShareProjectAsync(shared, _member, Mode.Collaborative)
            : ShareChatAsync(chat, _member, Mode.Collaborative));
        await AskAsync(chat, _member, "theirs");
        _commands.FailEveryReadOf = "SELECT DISTINCT";

        var removed = project is { } from
            ? await _projectShares.RevokeAsync(from, _owner, _member)
            : await _chatShares.RevokeAsync(chat, _owner, _member);

        _commands.FailEveryReadOf = null;
        removed.ShouldBeTrue();
    }

    [Test]
    public async Task OneChatThatCannotBeClosed_DoesNotLeaveTheOthersOpen([Values] bool erasingTheUser)
    {
        var project = (await _projects.SaveAsync(new AIProject { Name = "P", UserKey = _owner }, _ => { })).Id;
        await ShareProjectAsync(project, _member, Mode.Collaborative);
        var first = await CreateChatAsync(project);
        var second = await CreateChatAsync(project);
        await AskAsync(first, _member, "theirs");
        await AskAsync(second, _member, "theirs");
        _commands.FailOneOf = [first, second];

        if (erasingTheUser)
        {
            // Nothing is committed ahead of this one, so the failure still reaches the caller.
            await Should.ThrowAsync<Exception>(() => _conversations.CloseApprovalRequestsOfUserAsync(_member));
        }
        else
        {
            await _projectShares.RevokeAsync(project, _owner, _member);
        }

        _commands.FailOneOf = [];
        new[] { (await ClosuresAsync(first))["theirs"], (await ClosuresAsync(second))["theirs"] }
            .ShouldBe([AIToolApprovalClosure.AccessChanged, null], ignoreOrder: true);
    }

    private sealed class Commands : DbCommandInterceptor
    {
        public List<string> Seen { get; } = [];

        public string? FailNextReadOf { get; set; }

        public string? FailEveryReadOf { get; set; }

        private Guid[] _failOneOf = [];
        private Guid? _failing;

        // Every read of whichever of these chats is read first.
        public Guid[] FailOneOf
        {
            set => (_failOneOf, _failing) = (value, null);
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Seen.Add(command.CommandText);
            if (FailNextReadOf is { } table && command.CommandText.Contains(table, StringComparison.Ordinal))
            {
                FailNextReadOf = null;
                throw new Refused();
            }

            if (FailEveryReadOf is { } always && command.CommandText.Contains(always, StringComparison.Ordinal))
            {
                throw new Refused();
            }

            foreach (DbParameter parameter in command.Parameters)
            {
                if (Guid.TryParse(parameter.Value?.ToString(), out var id) && _failOneOf.Contains(id))
                {
                    _failing ??= id;
                    if (id == _failing)
                    {
                        throw new Refused();
                    }
                }
            }

            return ValueTask.FromResult(result);
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            Seen.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }

        private sealed class Refused : DbException
        {
        }
    }

    private Task SayAsync(Guid chat, Guid sender)
        => _conversations.AddMessagesAsync(chat,
        [
            new AIMessage
            {
                Id = Guid.NewGuid(),
                Role = "user",
                SenderUserKey = sender,
                ContentJson = AIStoredMessageMapper.Serialize(new ChatMessage(ChatRole.User, "delete it")),
            },
        ]);

    private Task CloseAsync(Guid chat, string requestId, AIToolApprovalClosure closure)
        => _conversations.CloseApprovalRequestsAsync(
            chat, new Dictionary<string, AIToolApprovalClosure> { [requestId] = closure });

    private async Task<Guid> CreateChatAsync(Guid? project)
        => (await _conversations.CreateAsync(
            new AIConversation { UserKey = _owner, ProjectId = project, Title = "Chat" })).Id;

    private async Task ShareChatAsync(Guid chat, Guid user, Mode mode)
        => (await _chatShares.SaveAsync(new AIConversationShare
        {
            ConversationId = chat,
            SharedByUserKey = _owner,
            SharedWithUserKey = user,
            ScopeMode = mode,
        })).ShouldNotBeNull();

    private async Task ShareProjectAsync(Guid project, Guid user, Mode mode)
        => (await _projectShares.SaveAsync(new AIProjectShare
        {
            ProjectId = project,
            SharedByUserKey = _owner,
            SharedWithUserKey = user,
            ScopeMode = mode,
        })).ShouldNotBeNull();

    private Task AskAsync(Guid chat, Guid? asker, string requestId)
    {
        var request = new ToolApprovalRequestContent(
            requestId,
            new FunctionCallContent("call-" + requestId, "add_to_counter", new Dictionary<string, object?> { ["amount"] = 5 }));
        var message = new ChatMessage(ChatRole.Assistant, [request]);
        if (asker is { } stamp)
        {
            AIRunSender.Stamp([message], stamp);
        }

        return _conversations.AddMessagesAsync(chat,
        [
            new AIMessage { Id = Guid.NewGuid(), Role = "assistant", ContentJson = AIStoredMessageMapper.Serialize(message) },
        ]);
    }

    private async Task<List<ToolApprovalRequestContent>> RequestsAsync(Guid chat)
        => (await _conversations.GetMessagesAsync(chat))
            .SelectMany(r => AIStoredMessageMapper.TryDeserialize(r.ContentJson)!.Contents)
            .OfType<ToolApprovalRequestContent>()
            .ToList();

    private async Task<Dictionary<string, AIToolApprovalClosure?>> ClosuresAsync(Guid chat)
        => (await RequestsAsync(chat)).ToDictionary(r => r.RequestId, AIToolApprovals.ClosureOf);
}
