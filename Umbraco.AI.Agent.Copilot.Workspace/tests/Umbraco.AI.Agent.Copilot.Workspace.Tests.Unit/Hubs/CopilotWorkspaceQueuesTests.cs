using System.Security.Claims;

using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

using Xunit;

using Level = Umbraco.AI.Agent.Conversations.Core.Access.AIConversationAccessLevel;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Hubs;

// The hub and the queue with their real connection map, access check and send queues. Time only moves when a
// test says so.
public partial class CopilotWorkspaceQueuesTests
{
    private readonly RelayFixture _f = new();
    private readonly Guid _chat = Guid.NewGuid();
    private readonly Guid _priya;
    private readonly Guid _sam;

    public CopilotWorkspaceQueuesTests()
    {
        _priya = _f.Watcher(_chat, "priya", name: "Priya Shah");
        _sam = _f.Watcher(_chat, "sam", name: "Sam Okafor");
    }

    private IReadOnlyList<(string ConnectionId, Guid ItemId)> Turns
        => _f.Sink.Sent
            .Where(s => s.Method == "yourTurn")
            .Select(s => (s.ConnectionId, ((CopilotWorkspaceYourTurnMessage)s.Message).ItemId))
            .ToList();

    private IReadOnlyList<CopilotWorkspaceQueuedMessage> Shown(string connectionId)
        => _f.Sink.To(connectionId).OfType<CopilotWorkspaceQueueChangedMessage>().Last().Queue;

    private Guid[] ShownIds(string connectionId) => Shown(connectionId).Select(m => m.Id).ToArray();

    private CopilotWorkspaceHub Hub(Guid userKey, string connectionId)
    {
        var context = new Mock<HubCallerContext>();
        context.Setup(c => c.ConnectionId).Returns(connectionId);
        context.Setup(c => c.User).Returns(
            new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", userKey.ToString())], "test")));

        var access = new CopilotWorkspaceHubAccess(
            _f.Hub.Users.Object,
            new ServiceCollection()
                .AddScoped(_ => _f.Hub.Access.Object)
                .AddSingleton(_f.Hub.Conversations.Object)
                .BuildServiceProvider()
                .GetRequiredService<IServiceScopeFactory>());

        return new CopilotWorkspaceHub(
            _f.Connections, access, new CopilotWorkspaceTypingThrottle(_f.Clock), _f.Broadcaster, _f.Queues)
        {
            Context = context.Object,
        };
    }

    // Turns are worked out, then sent, and a send can work out another.
    private async Task SettleAsync()
    {
        for (var i = 0; i < 3; i++)
        {
            await _f.Queues.WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(10));
            await _f.IdleAsync();
        }
    }

    private async Task<Guid> QueueAsync(
        Guid userKey, string connectionId, Guid? id = null, string content = "Hello", Guid? chat = null)
    {
        var itemId = id ?? Guid.NewGuid();
        await Hub(userKey, connectionId).Queue(chat ?? _chat, new CopilotWorkspaceQueueItem(itemId, content));
        await SettleAsync();
        return itemId;
    }

    private async Task<string?> RefusalAsync(
        Guid userKey, string connectionId, Guid? id = null, string? content = "Hello", Guid? chat = null)
    {
        try
        {
            await Hub(userKey, connectionId)
                .Queue(chat ?? _chat, new CopilotWorkspaceQueueItem(id ?? Guid.NewGuid(), content));
            return null;
        }
        catch (HubException ex)
        {
            return ex.Message;
        }
    }

    private async Task UnqueueAsync(Guid userKey, string connectionId, Guid itemId)
    {
        await Hub(userKey, connectionId).Unqueue(_chat, itemId);
        await SettleAsync();
    }

    private async Task<CopilotWorkspaceQueuedRun> RunAsync(Guid? userKey = null, params Guid[] messageIds)
    {
        var run = _f.Queues.Start(_chat, userKey ?? Guid.NewGuid(), messageIds);
        await SettleAsync();
        return run;
    }

    private async Task EndAsync(CopilotWorkspaceQueuedRun run)
    {
        run.End();
        await SettleAsync();
    }

    private async Task DisconnectAsync(Guid userKey, string connectionId)
    {
        await Hub(userKey, connectionId).OnDisconnectedAsync(null);
        await SettleAsync();
    }

    private Guid Reconnect(Guid userKey, string connectionId)
    {
        _f.Watching(_chat, userKey, connectionId);
        return userKey;
    }

    private async Task PassAsync(TimeSpan by)
    {
        _f.Clock.Advance(by);
        await SettleAsync();
    }

    private Task MissAsync() => PassAsync(CopilotWorkspaceQueues.TurnWindow);

    // What a member sees

    [Fact]
    public async Task EveryMemberSeesAQueuedMessage()
    {
        await RunAsync();

        var id = await QueueAsync(_priya, "priya");

        ShownIds("sam").ShouldBe([id]);
    }

    [Fact]
    public async Task AQueuedMessageSaysWhoSentItAndWhen()
    {
        await RunAsync();
        _f.Clock.Advance(TimeSpan.FromMinutes(1));

        var id = await QueueAsync(_priya, "priya", content: "Ship it");

        Shown("sam").Single().ShouldBe(new CopilotWorkspaceQueuedMessage(
            id, _priya, "Priya Shah", "Ship it", DateTimeOffset.UnixEpoch.AddMinutes(1)));
    }

    [Fact]
    public async Task TheQueueIsOldestFirst()
    {
        await RunAsync();

        var first = await QueueAsync(_priya, "priya");
        var second = await QueueAsync(_sam, "sam");

        ShownIds("sam").ShouldBe([first, second]);
    }

    [Fact]
    public async Task AViewerIsToldNothing()
    {
        var viewer = _f.Watcher(_chat, "viewer", Level.Viewer);

        await QueueAsync(_priya, "priya");

        _f.Sink.To("viewer").ShouldBeEmpty();
    }

    // Turns

    [Fact]
    public async Task WithNoReplyRunning_TheTurnIsGivenAtOnce()
    {
        var id = await QueueAsync(_priya, "priya");

        Turns.ShouldBe([("priya", id)]);
    }

    [Fact]
    public async Task WhileAReplyRuns_NoTurnIsGiven()
    {
        await RunAsync();

        await QueueAsync(_priya, "priya");

        Turns.ShouldBeEmpty();
    }

    [Fact]
    public async Task WhenTheReplyEnds_TheOldestSenderGetsTheTurn()
    {
        var run = await RunAsync();
        var first = await QueueAsync(_priya, "priya");
        await QueueAsync(_sam, "sam");

        await EndAsync(run);

        Turns.ShouldBe([("priya", first)]);
    }

    [Fact]
    public async Task ATurnGoesOnlyToTheTabThatHoldsTheMessage()
    {
        _f.Watching(_chat, _priya, "priyas-other-tab");

        await QueueAsync(_priya, "priya");

        _f.Sink.To("priyas-other-tab").OfType<CopilotWorkspaceYourTurnMessage>().ShouldBeEmpty();
    }

    [Fact]
    public async Task ATurnReachesATabThatIsNowWatchingAnotherChat()
    {
        var run = await RunAsync();
        var id = await QueueAsync(_priya, "priya");
        _f.Connections.Watch("priya", Guid.NewGuid());

        await EndAsync(run);

        Turns.ShouldBe([("priya", id)]);
    }

    [Fact]
    public async Task WhileATurnIsOut_NoOtherIsGiven()
    {
        var first = await QueueAsync(_priya, "priya");

        await QueueAsync(_sam, "sam");

        Turns.ShouldBe([("priya", first)]);
    }

    [Fact]
    public async Task ARunCarryingAQueuedMessage_TakesItOutOfTheQueue()
    {
        var first = await QueueAsync(_priya, "priya");
        var second = await QueueAsync(_sam, "sam");

        await RunAsync(_priya, first);

        ShownIds("sam").ShouldBe([second]);
    }

    [Fact]
    public async Task ARunByAnotherPerson_LeavesAMessageWithTheSameId()
    {
        await RunAsync();
        var id = await QueueAsync(_priya, "priya");

        await RunAsync(_sam, id);

        ShownIds("sam").ShouldBe([id]);
    }

    // Also how an approval resume by anyone goes: a run that carries no queued message.
    [Fact]
    public async Task ARunStartedBySomeoneElse_CancelsTheTurnWithoutCountingAMiss()
    {
        var id = await QueueAsync(_priya, "priya");

        for (var i = 0; i < CopilotWorkspaceQueues.MaxMissedTurns + 1; i++)
        {
            var run = await RunAsync(_sam);
            await MissAsync();
            await EndAsync(run);
        }

        Turns.ShouldBe(Enumerable.Repeat(("priya", id), CopilotWorkspaceQueues.MaxMissedTurns + 2));
    }

    [Fact]
    public async Task ASecondRunTakingTheLockOver_IsNotEndedByTheFirst()
    {
        var first = await RunAsync();
        await RunAsync();
        await QueueAsync(_priya, "priya");

        await EndAsync(first);

        Turns.ShouldBeEmpty();
    }

    // Refused sends: the lock was held by a run the queue doesn't know of.

    private async Task RefusedAsync(Guid userKey, Guid itemId)
    {
        _f.Queues.Refused(_chat, userKey, [itemId]);
        await SettleAsync();
    }

    [Fact]
    public async Task ARefusedTurnIsNotOfferedAgainAtOnce()
    {
        var id = await QueueAsync(_priya, "priya");
        await QueueAsync(_sam, "sam");

        await RefusedAsync(_priya, id);

        Turns.ShouldBe([("priya", id)]);
    }

    [Fact]
    public async Task ARefusedTurnIsOfferedAgainToTheSameMessageAWindowLater()
    {
        var id = await QueueAsync(_priya, "priya");
        await QueueAsync(_sam, "sam");
        await RefusedAsync(_priya, id);

        await PassAsync(CopilotWorkspaceQueues.TurnWindow);

        Turns.ShouldBe([("priya", id), ("priya", id)]);
    }

    [Fact]
    public async Task ASendRefusedForSomeoneElse_DoesNotSaveTheTurn()
    {
        var first = await QueueAsync(_priya, "priya");
        var second = await QueueAsync(_sam, "sam");
        await RefusedAsync(_sam, first);

        await MissAsync();

        Turns.ShouldBe([("priya", first), ("sam", second)]);
    }

    [Fact]
    public async Task AMessageThatIsOnlyEverRefused_DoesNotHoldTheTurnForEver()
    {
        var first = await QueueAsync(_priya, "priya");
        var second = await QueueAsync(_sam, "sam");
        for (var i = 0; i < CopilotWorkspaceQueues.MaxRefusedTurns; i++)
        {
            await RefusedAsync(_priya, first);
            await MissAsync();
        }

        await RefusedAsync(_priya, first);
        await MissAsync();

        Turns[^1].ShouldBe(("sam", second));
    }

    // Missed turns

    [Fact]
    public async Task AMissedTurnGoesToTheNextMessage()
    {
        var first = await QueueAsync(_priya, "priya");
        var second = await QueueAsync(_sam, "sam");

        await MissAsync();

        Turns.ShouldBe([("priya", first), ("sam", second)]);
    }

    [Fact]
    public async Task ATurnIsNotMissedBeforeItsWindowEnds()
    {
        await QueueAsync(_priya, "priya");
        await QueueAsync(_sam, "sam");

        await PassAsync(CopilotWorkspaceQueues.TurnWindow - TimeSpan.FromTicks(1));

        Turns.Count.ShouldBe(1);
    }

    [Fact]
    public async Task MissedTurnsGoDownTheWholeQueue()
    {
        var alex = _f.Watcher(_chat, "alex");
        var first = await QueueAsync(_priya, "priya");
        var second = await QueueAsync(_sam, "sam");
        var third = await QueueAsync(alex, "alex");

        await MissAsync();
        await MissAsync();
        await MissAsync();

        Turns.ShouldBe([("priya", first), ("sam", second), ("alex", third), ("priya", first)]);
    }

    [Fact]
    public async Task AMissedMessageKeepsItsPlace()
    {
        var first = await QueueAsync(_priya, "priya");
        var second = await QueueAsync(_sam, "sam");

        await MissAsync();

        ShownIds("sam").ShouldBe([first, second]);
    }

    [Fact]
    public async Task AfterARun_TheOldestIsOfferedAgain()
    {
        var first = await QueueAsync(_priya, "priya");
        await QueueAsync(_sam, "sam");
        await MissAsync();

        await EndAsync(await RunAsync());

        Turns[^1].ShouldBe(("priya", first));
    }

    [Fact]
    public async Task AMessageThatMissesThreeTurnsIsRemoved()
    {
        await QueueAsync(_priya, "priya");

        await MissAsync();
        await MissAsync();
        await MissAsync();

        ShownIds("sam").ShouldBeEmpty();
    }

    [Fact]
    public async Task AMessageThatMissedTwoTurnsIsStillThere()
    {
        var id = await QueueAsync(_priya, "priya");

        await MissAsync();
        await MissAsync();

        ShownIds("sam").ShouldBe([id]);
    }

    [Fact]
    public async Task ATurnNobodyTakes_LeavesNothingBehind()
    {
        await QueueAsync(_priya, "priya");

        await MissAsync();
        await MissAsync();
        await MissAsync();

        (_f.Queues.ChatCount, _f.Clock.ActiveTimers).ShouldBe((0, 0));
    }

    // Unqueue

    [Fact]
    public async Task AnUnqueuedMessageLeavesTheQueueForEveryone()
    {
        await RunAsync();
        var id = await QueueAsync(_priya, "priya");

        await UnqueueAsync(_priya, "priya", id);

        ShownIds("sam").ShouldBeEmpty();
    }

    [Fact]
    public async Task SomeoneElsesMessageCannotBeUnqueued()
    {
        await RunAsync();
        var id = await QueueAsync(_priya, "priya");

        await UnqueueAsync(_sam, "sam", id);

        ShownIds("sam").ShouldBe([id]);
    }

    [Fact]
    public async Task UnqueuingTheMessageWhoseTurnItIs_PassesTheTurnOn()
    {
        var first = await QueueAsync(_priya, "priya");
        var second = await QueueAsync(_sam, "sam");

        await UnqueueAsync(_priya, "priya", first);

        Turns[^1].ShouldBe(("sam", second));
    }

    // Disconnects and reconnects

    [Fact]
    public async Task AClosedConnectionsMessageStaysForAWhile()
    {
        await RunAsync();
        var id = await QueueAsync(_priya, "priya");
        await DisconnectAsync(_priya, "priya");

        await PassAsync(CopilotWorkspaceQueues.ReconnectGrace - TimeSpan.FromTicks(1));
        await QueueAsync(_sam, "sam");

        ShownIds("sam")[0].ShouldBe(id);
    }

    [Fact]
    public async Task AClosedConnectionsMessageIsRemovedAfterTheGracePeriod()
    {
        await RunAsync();
        await QueueAsync(_priya, "priya");
        await DisconnectAsync(_priya, "priya");

        await PassAsync(CopilotWorkspaceQueues.ReconnectGrace);

        ShownIds("sam").ShouldBeEmpty();
    }

    [Fact]
    public async Task AClosedConnectionsMessageIsSkippedForTurns()
    {
        var run = await RunAsync();
        await QueueAsync(_priya, "priya");
        var second = await QueueAsync(_sam, "sam");
        await DisconnectAsync(_priya, "priya");

        await EndAsync(run);

        Turns.ShouldBe([("sam", second)]);
    }

    [Fact]
    public async Task QueuingAgainAfterAReconnect_KeepsThePlaceTheTimeAndTheContent()
    {
        await RunAsync();
        var id = await QueueAsync(_priya, "priya", content: "First words");
        await QueueAsync(_sam, "sam");
        await DisconnectAsync(_priya, "priya");
        _f.Clock.Advance(TimeSpan.FromSeconds(10));
        Reconnect(_priya, "priya-2");

        await QueueAsync(_priya, "priya-2", id, "Other words");
        await QueueAsync(_sam, "sam");

        Shown("sam")[0].ShouldBe(
            new CopilotWorkspaceQueuedMessage(id, _priya, "Priya Shah", "First words", DateTimeOffset.UnixEpoch));
    }

    [Fact]
    public async Task AReboundMessageOutlivesTheGracePeriod()
    {
        await RunAsync();
        var id = await QueueAsync(_priya, "priya");
        await DisconnectAsync(_priya, "priya");
        Reconnect(_priya, "priya-2");
        await QueueAsync(_priya, "priya-2", id);

        await PassAsync(CopilotWorkspaceQueues.ReconnectGrace);
        await QueueAsync(_sam, "sam");

        ShownIds("sam")[0].ShouldBe(id);
    }

    [Fact]
    public async Task AReboundMessageTakesItsTurnOnTheNewConnection()
    {
        var run = await RunAsync();
        var id = await QueueAsync(_priya, "priya");
        await DisconnectAsync(_priya, "priya");
        Reconnect(_priya, "priya-2");
        await QueueAsync(_priya, "priya-2", id);

        await EndAsync(run);

        Turns.ShouldBe([("priya-2", id)]);
    }

    [Fact]
    public async Task ATurnStillOutIsSentAgainToTheNewConnection()
    {
        var id = await QueueAsync(_priya, "priya");
        await DisconnectAsync(_priya, "priya");
        Reconnect(_priya, "priya-2");

        await QueueAsync(_priya, "priya-2", id);

        Turns.ShouldBe([("priya", id), ("priya-2", id)]);
    }

    [Fact]
    public async Task ConnectingAgainDoesNotRestartATurnsWindow()
    {
        var id = await QueueAsync(_priya, "priya");
        var second = await QueueAsync(_sam, "sam");
        await PassAsync(TimeSpan.FromSeconds(10));
        Reconnect(_priya, "priya-2");
        await QueueAsync(_priya, "priya-2", id);

        await PassAsync(TimeSpan.FromSeconds(5));

        Turns[^1].ShouldBe(("sam", second));
    }

    [Fact]
    public async Task ATurnMissedWhileAwayIsNotCounted()
    {
        var id = await QueueAsync(_priya, "priya");
        await MissAsync();
        await MissAsync();
        await DisconnectAsync(_priya, "priya");

        await MissAsync();

        _f.Queues.ChatCount.ShouldBe(1);
    }

    [Fact]
    public async Task AfterARestart_QueuingAgainRebuildsTheQueueInTheOrderItArrives()
    {
        var restarted = new CopilotWorkspaceQueuesTests();
        await restarted.RunAsync();

        var second = await restarted.QueueAsync(restarted._sam, "sam");
        var first = await restarted.QueueAsync(restarted._priya, "priya");

        restarted.ShownIds("sam").ShouldBe([second, first]);
    }

    [Fact]
    public async Task AConnectionClosedWhileItsAccessWasRead_QueuesNothing()
    {
        _f.Hub.Access
            .Setup(a => a.GetConversationAccessAsync(_chat, _priya, It.IsAny<CancellationToken>()))
            .Returns(async () =>
            {
                await DisconnectAsync(_priya, "priya");
                return Level.Collaborator;
            });

        await QueueAsync(_priya, "priya");

        _f.Queues.ChatCount.ShouldBe(0);
    }

    // Access

    [Theory]
    [InlineData(Level.None)]
    [InlineData(Level.Viewer)]
    public async Task OnlyAMemberWhoMaySendCanQueue(Level level)
    {
        _f.Hub.Grant(_chat, _priya, level);

        (await RefusalAsync(_priya, "priya")).ShouldBe(CopilotWorkspaceHub.RefusedMessage);
    }

    [Theory]
    [InlineData(Level.None)]
    [InlineData(Level.Viewer)]
    public async Task AMessageWhoseSenderLostAccess_GetsNoTurnAndIsDropped(Level level)
    {
        var run = await RunAsync();
        await QueueAsync(_priya, "priya");
        var second = await QueueAsync(_sam, "sam");
        _f.Hub.Grant(_chat, _priya, level);

        await EndAsync(run);

        (Turns.Single(), string.Join(",", ShownIds("sam"))).ShouldBe((("sam", second), second.ToString()));
    }

    [Fact]
    public async Task AMessageWhoseSenderLostAccess_IsLeftOutOfTheNextQueueSent()
    {
        await RunAsync();
        await QueueAsync(_priya, "priya");
        _f.Hub.Grant(_chat, _priya, Level.Viewer);
        _f.Clock.Advance(CopilotWorkspaceHubMembers.Lifetime);

        var mine = await QueueAsync(_sam, "sam");

        ShownIds("sam").ShouldBe([mine]);
    }

    [Fact]
    public async Task AMessageWhoseSenderLostAccess_IsNotInTheWatchState()
    {
        await RunAsync();
        await QueueAsync(_priya, "priya");
        _f.Hub.Grant(_chat, _priya, Level.Viewer);

        var state = await Hub(_sam, "sam").Watch(_chat);

        state.Queue.ShouldBeEmpty();
    }

    [Fact]
    public async Task ATurnThatCannotBeCheckedIsTriedAgain()
    {
        var run = await RunAsync();
        var id = await QueueAsync(_priya, "priya");
        _f.Hub.Access
            .SetupSequence(a => a.GetConversationAccessAsync(_chat, _priya, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TimeoutException())
            .ReturnsAsync(Level.Collaborator)
            .ReturnsAsync(Level.Collaborator);
        await EndAsync(run);

        await PassAsync(CopilotWorkspaceQueues.TurnWindow);

        Turns.ShouldBe([("priya", id)]);
    }

    // A role change publishes nothing, so a kept answer can be out of date.

    [Fact]
    public async Task ASenderJustMadeACollaborator_DoesNotLoseTheMessageToAKeptNo()
    {
        await RunAsync();
        _f.Hub.Grant(_chat, _priya, Level.Viewer);
        await _f.Members.IsMemberAsync(_chat, _priya, CancellationToken.None);
        _f.Hub.Grant(_chat, _priya, Level.Collaborator);

        var id = await QueueAsync(_priya, "priya");

        ShownIds("sam").ShouldBe([id]);
    }

    [Fact]
    public async Task AMessageWhoseSendersAccessKeepsChangingWhileRead_IsStillShown()
    {
        await RunAsync();
        _f.Connections.Watch("priya", Guid.NewGuid());
        _f.Hub.Access
            .Setup(a => a.GetConversationAccessAsync(_chat, _priya, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                _f.Members.Invalidate();
                return Level.Collaborator;
            });

        var id = await QueueAsync(_priya, "priya");

        ShownIds("sam").ShouldBe([id]);
    }

    // Timers

    [Fact]
    public async Task ATimerThatFails_DoesNotThrowOnTheTimersThread()
    {
        await QueueAsync(_priya, "priya");
        _f.Clock.FailTimerDispose = true;

        Should.NotThrow(() => _f.Clock.Advance(CopilotWorkspaceQueues.TurnWindow));
    }

    // Watch

    [Fact]
    public async Task WatchReturnsTheQueue()
    {
        await RunAsync();
        var id = await QueueAsync(_priya, "priya");

        var state = await Hub(_sam, "sam").Watch(_chat);

        state.Queue.Select(m => m.Id).ShouldBe([id]);
    }

    [Fact]
    public async Task WatchReturnsTheRunningReply()
    {
        var run = await RunAsync(_priya);
        run.Show();

        var state = await Hub(_sam, "sam").Watch(_chat);

        state.ActiveRun.ShouldBe(new CopilotWorkspaceActiveRun(run.RunId, _priya, "Priya Shah"));
    }

    // A run refused before it streams never says it finished, so it is never said to run.
    [Fact]
    public async Task WatchDoesNotReportARunThatIsNotShownYet()
    {
        await RunAsync(_priya);

        var state = await Hub(_sam, "sam").Watch(_chat);

        state.ActiveRun.ShouldBeNull();
    }

    [Fact]
    public async Task WatchReportsNoRunOnceItEnded()
    {
        var run = await RunAsync(_priya);
        run.Show();
        await EndAsync(run);

        var state = await Hub(_sam, "sam").Watch(_chat);

        state.ActiveRun.ShouldBeNull();
    }

    // Limits

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task AnEmptyMessageIsRefused(string? content)
        => (await RefusalAsync(_priya, "priya", content: content)).ShouldBe(CopilotWorkspaceQueues.EmptyMessage);

    [Fact]
    public async Task AnEmptyIdIsRefused()
        => (await RefusalAsync(_priya, "priya", id: Guid.Empty)).ShouldBe(CopilotWorkspaceQueues.EmptyMessage);

    [Fact]
    public async Task AMessageOfTheLongestLengthIsTaken()
        => (await RefusalAsync(_priya, "priya", content: new string('a', 16_000))).ShouldBeNull();

    [Fact]
    public async Task ALongerMessageIsRefused()
        => (await RefusalAsync(_priya, "priya", content: new string('a', 16_001)))
            .ShouldBe(CopilotWorkspaceQueues.TooLongMessage);

    [Fact]
    public async Task AnIdAnotherUserHoldsIsRefused()
    {
        var id = await QueueAsync(_priya, "priya");

        (await RefusalAsync(_sam, "sam", id)).ShouldBe(CopilotWorkspaceQueues.IdTakenMessage);
    }

    [Fact]
    public async Task APersonsEleventhMessageInAChatIsRefused()
    {
        await RunAsync();
        for (var i = 0; i < CopilotWorkspaceQueues.MaxItemsPerUserInChat; i++)
        {
            await QueueAsync(_priya, "priya");
        }

        (await RefusalAsync(_priya, "priya")).ShouldBe(CopilotWorkspaceQueues.UserInChatFullMessage);
    }

    [Fact]
    public async Task AFullQueueStillLetsAMessageBeQueuedAgain()
    {
        await RunAsync();
        var id = await QueueAsync(_priya, "priya");
        for (var i = 1; i < CopilotWorkspaceQueues.MaxItemsPerUserInChat; i++)
        {
            await QueueAsync(_priya, "priya");
        }

        (await RefusalAsync(_priya, "priya", id)).ShouldBeNull();
    }

    [Fact]
    public async Task AChatsFiftyFirstMessageIsRefused()
    {
        await RunAsync();
        for (var i = 0; i < CopilotWorkspaceQueues.MaxItemsPerChat; i++)
        {
            var user = _f.Watcher(_chat, $"c{i / 10}-{i}");
            await QueueAsync(user, $"c{i / 10}-{i}");
        }

        (await RefusalAsync(_priya, "priya")).ShouldBe(CopilotWorkspaceQueues.ChatFullMessage);
    }

    [Fact]
    public async Task APersonsFiftyFirstMessageAcrossChatsIsRefused()
    {
        for (var i = 0; i < CopilotWorkspaceQueues.MaxItemsPerUser; i++)
        {
            var chat = Guid.NewGuid();
            _f.Hub.Grant(chat, _priya, Level.Collaborator);
            await QueueAsync(_priya, "priya", chat: chat);
        }

        (await RefusalAsync(_priya, "priya")).ShouldBe(CopilotWorkspaceQueues.UserFullMessage);
    }

    [Fact]
    public async Task AnEndedRunWithNoQueueLeavesNothingBehind()
    {
        await EndAsync(await RunAsync());

        _f.Queues.ChatCount.ShouldBe(0);
    }

    // At once

    [Fact]
    public async Task QueueUnqueueAndRunEndAtOnce_LeaveOnlyWhatWasNotUnqueued()
    {
        var keptBy = Enumerable.Range(0, 20)
            .Select(i => (User: _f.Watcher(_chat, $"c{i}"), Connection: $"c{i}", Kept: Guid.NewGuid()))
            .ToList();

        await Task.WhenAll(keptBy.Select(m => Task.Run(async () =>
        {
            var hub = Hub(m.User, m.Connection);
            var gone = Guid.NewGuid();
            var run = _f.Queues.Start(_chat, m.User, []);
            await hub.Queue(_chat, new CopilotWorkspaceQueueItem(gone, "gone"));
            await hub.Queue(_chat, new CopilotWorkspaceQueueItem(m.Kept, "kept"));
            run.End();
            await hub.Unqueue(_chat, gone);
        })));
        await SettleAsync();

        var state = await Hub(_sam, "sam").Watch(_chat);
        state.Queue.Select(m => m.Id).Order().ShouldBe(keptBy.Select(m => m.Kept).Order());
    }

    [Fact]
    public async Task ManyChangesAtOnce_EndWithEveryTabShowingTheSameQueue()
    {
        await RunAsync();

        await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => Task.Run(() => Hub(_priya, "priya")
            .Queue(_chat, new CopilotWorkspaceQueueItem(Guid.NewGuid(), "Hello")))));
        await SettleAsync();

        ShownIds("sam").Length.ShouldBe(10);
    }

    // A tab that isn't reading must not fill its kept sends with queues it will never need.
    [Fact]
    public async Task ASlowTabHasOneQueueWaiting_NotOnePerChange()
    {
        await RunAsync();
        var release = new TaskCompletionSource();
        _f.Sink.Stalled["sam"] = release;

        for (var i = 0; i < 20; i++)
        {
            var id = Guid.NewGuid();
            await Hub(_priya, "priya").Queue(_chat, new CopilotWorkspaceQueueItem(id, "Hello"));
            await Hub(_priya, "priya").Unqueue(_chat, id);
        }

        release.SetResult();
        await SettleAsync();

        _f.Sink.To("sam").Count.ShouldBeLessThanOrEqualTo(2);
    }
}
