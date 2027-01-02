using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;
using Umbraco.AI.AGUI.Events.Lifecycle;
using Umbraco.AI.AGUI.Models;

using Xunit;

using Level = Umbraco.AI.Agent.Conversations.Core.Access.AIConversationAccessLevel;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Hubs;

// A sender whose tool approval request is waiting gets no turn, as their message would cancel it.
public partial class CopilotWorkspaceQueuesTests
{
    private int AskerReads => _f.Hub.Conversations.Invocations.Count;

    private const string Request = "call-1";

    private void Waiting(params Guid[] askers)
        => _f.Hub.OpenApprovals[_chat] = askers.Select(a => new AIOpenApproval(a, Request)).ToList();

    private void WaitingOn(Guid asker, params string?[] toolCallIds)
        => _f.Hub.OpenApprovals[_chat] = toolCallIds.Select(id => new AIOpenApproval(asker, id)).ToList();

    private async Task<Guid> QueueSeenAsync(Guid userKey, string connectionId, params string[] seen)
    {
        var itemId = Guid.NewGuid();
        await Hub(userKey, connectionId).Queue(
            _chat, new CopilotWorkspaceQueueItem(itemId, "Never mind", seen.Length == 0 ? [Request] : seen));
        await SettleAsync();
        return itemId;
    }

    // Priya's reply asks her to approve something while her message and Sam's wait.
    private async Task<(Guid Priyas, Guid Sams)> AskWithBothQueuedAsync()
    {
        var run = await RunAsync(_priya);
        var priyas = await QueueAsync(_priya, "priya");
        var sams = await QueueAsync(_sam, "sam");
        Waiting(_priya);
        await EndAsync(run);
        return (priyas, sams);
    }

    // A run that finishes with nothing to answer, after which the given people still wait.
    private async Task RunThatFinishesAsync(Guid userKey, params Guid[] stillWaiting)
    {
        var run = _f.Queues.Start(_chat, userKey, []);
        await SettleAsync();
        Waiting(stillWaiting);
        run.Closing(Finished(new AGUIRunOutcomeSuccess()));
        await EndAsync(run);
    }

    private static RunFinishedEvent Finished(AGUIRunOutcome outcome)
        => new() { ThreadId = "thread", RunId = "run", Outcome = outcome };

    [Fact]
    public async Task WhileMyRequestWaits_OthersGoFromBehindMe()
    {
        var (_, sams) = await AskWithBothQueuedAsync();

        Turns.ShouldBe([("sam", sams)]);
    }

    [Fact]
    public async Task WhileMyRequestWaits_MyMessageIsMarkedAsWaiting()
    {
        var (priyas, _) = await AskWithBothQueuedAsync();

        Shown("sam").Single(m => m.WaitingForApproval).Id.ShouldBe(priyas);
    }

    [Fact]
    public async Task WhileMyRequestWaits_MyMessageKeepsItsPlace()
    {
        var (priyas, sams) = await AskWithBothQueuedAsync();

        await RunThatFinishesAsync(_sam, _priya);

        ShownIds("priya").ShouldBe([priyas, sams]);
    }

    [Fact]
    public async Task WhileMyRequestWaits_ItCountsNoMissedTurn()
    {
        Waiting(_priya);
        var priyas = await QueueAsync(_priya, "priya");

        for (var i = 0; i < CopilotWorkspaceQueues.MaxMissedTurns * 2; i++)
        {
            await PassAsync(CopilotWorkspaceQueues.HoldCheck);
        }

        // Released, then missed all but the last turn it may: it is still there.
        Waiting();
        await PassAsync(CopilotWorkspaceQueues.HoldCheck);
        for (var i = 0; i < CopilotWorkspaceQueues.MaxMissedTurns - 1; i++)
        {
            await MissAsync();
        }

        ShownIds("priya").ShouldBe([priyas]);
    }

    [Theory]
    [InlineData("approved")]
    [InlineData("denied")]
    public async Task OnceIAnswerAndTheReplyFinishes_MyMessageGetsItsTurn(string answer)
    {
        var (priyas, _) = await AskWithBothQueuedAsync();
        await RunThatFinishesAsync(_sam, _priya);
        var sentBefore = Turns.Contains(("priya", priyas));

        await RunThatFinishesAsync(_priya);

        (sentBefore, Turns[^1]).ShouldBe((false, ("priya", priyas)), answer);
    }

    [Fact]
    public async Task WhileMyAnswersReplyRuns_MyMessageWaits()
    {
        var (priyas, _) = await AskWithBothQueuedAsync();
        await RunThatFinishesAsync(_sam, _priya);

        await RunAsync(_priya);

        Turns.ShouldNotContain(("priya", priyas));
    }

    [Fact]
    public async Task WhenTheReplyToMyAnswerAsksAgain_MyMessageStaysHeld()
    {
        var (priyas, _) = await AskWithBothQueuedAsync();
        await RunThatFinishesAsync(_sam, _priya);

        var resume = _f.Queues.Start(_chat, _priya, []);
        resume.Closing(Finished(new AGUIRunOutcomeInterrupt([])));
        await EndAsync(resume);

        Turns.ShouldNotContain(("priya", priyas));
    }

    [Fact]
    public async Task WhenMyRequestIsCancelledWithNoRun_TheHeldCheckGivesMyTurn()
    {
        Waiting(_priya);
        var priyas = await QueueAsync(_priya, "priya");

        Waiting();
        await PassAsync(CopilotWorkspaceQueues.HoldCheck);

        Turns.ShouldBe([("priya", priyas)]);
    }

    [Fact]
    public async Task WhenAccessIsRechecked_ACancelledRequestLetsMyMessageGo()
    {
        Waiting(_priya);
        var priyas = await QueueAsync(_priya, "priya");

        Waiting();
        _f.Queues.Recheck(_chat);
        await SettleAsync();

        Turns.ShouldBe([("priya", priyas)]);
    }

    [Fact]
    public async Task WhenIAmRemovedFromTheChat_MyHeldMessageGoes()
    {
        Waiting(_priya);
        await QueueAsync(_priya, "priya");

        _f.Hub.Grant(_chat, _priya, Level.None);
        _f.Queues.Recheck(_chat);
        await SettleAsync();

        _f.Queues.ChatCount.ShouldBe(0);
    }

    [Fact]
    public async Task AnotherPersonsRequest_DoesNotHoldMyMessage()
    {
        Waiting(_sam);

        var priyas = await QueueAsync(_priya, "priya");

        Turns.ShouldBe([("priya", priyas)]);
    }

    [Fact]
    public async Task ARequestSavedBeforeTheQueueKnewOfTheChat_HoldsMyMessage()
    {
        // As after a restart: nothing but the saved messages says so.
        Waiting(_priya);

        await QueueAsync(_priya, "priya");

        Turns.ShouldBeEmpty();
    }

    [Fact]
    public async Task ARunThatEndsWhileTheRequestsAreRead_IsNotMissed()
    {
        var slow = new TaskCompletionSource<IReadOnlyCollection<AIOpenApproval>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var reading = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reads = 0;
        _f.Hub.Conversations.Setup(r => r.GetOpenApprovalsAsync(_chat, It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                if (++reads > 1)
                {
                    return Task.FromResult<IReadOnlyCollection<AIOpenApproval>>([new(_priya, Request)]);
                }

                reading.SetResult();
                return slow.Task;
            });
        await Hub(_priya, "priya").Queue(_chat, new CopilotWorkspaceQueueItem(Guid.NewGuid(), "Hello"));
        await reading.Task.WaitAsync(TimeSpan.FromSeconds(10));

        // Priya's run asks and ends while the first read, which saw nothing, is still out.
        _f.Queues.Start(_chat, _priya, []).End();
        slow.SetResult([]);
        await SettleAsync();

        Turns.ShouldBeEmpty();
    }

    [Fact]
    public async Task AFailedRead_GivesNoTurnUntilItWorks()
    {
        var reads = 0;
        _f.Hub.Conversations.Setup(r => r.GetOpenApprovalsAsync(_chat, It.IsAny<CancellationToken>()))
            .Returns(() => ++reads == 1
                ? Task.FromException<IReadOnlyCollection<AIOpenApproval>>(new InvalidOperationException("boom"))
                : Task.FromResult<IReadOnlyCollection<AIOpenApproval>>([]));

        var priyas = await QueueAsync(_priya, "priya");
        var before = Turns.Count;
        await PassAsync(CopilotWorkspaceQueues.TurnWindow);

        (before, Turns.Single()).ShouldBe((0, ("priya", priyas)));
    }

    [Fact]
    public async Task AMessageTypedAfterSeeingTheRequest_GetsATurn()
    {
        Waiting(_priya);

        var priyas = await QueueSeenAsync(_priya, "priya");

        Turns.ShouldBe([("priya", priyas)]);
    }

    [Fact]
    public async Task AMessageTypedAfterSeeingTheRequest_LetsMyEarlierOneGoFirst()
    {
        Waiting(_priya);
        var earlier = await QueueAsync(_priya, "priya");

        await QueueSeenAsync(_priya, "priya");

        Turns.ShouldBe([("priya", earlier)]);
    }

    [Fact]
    public async Task DeletingTheMessageThatSawTheRequest_HoldsMyEarlierOneAgain()
    {
        Waiting(_priya);
        var earlier = await QueueAsync(_priya, "priya");
        var later = await QueueSeenAsync(_priya, "priya");

        await UnqueueAsync(_priya, "priya", later);
        await MissAsync();

        // Released again, it may still miss all but its last turn: the one taken back didn't count.
        Waiting();
        await PassAsync(CopilotWorkspaceQueues.HoldCheck);
        for (var i = 0; i < CopilotWorkspaceQueues.MaxMissedTurns - 1; i++)
        {
            await MissAsync();
        }

        ShownIds("priya").ShouldBe([earlier]);
    }

    [Fact]
    public async Task AnsweringTheRequestMyMessageHadSeen_HoldsItForANewOne()
    {
        var run = await RunAsync(_priya);
        var priyas = await QueueSeenAsync(_priya, "priya");

        // Priya approved before its turn, and the reply asked for something else.
        var resume = _f.Queues.Start(_chat, _priya, []);
        WaitingOn(_priya, "call-2");
        resume.Closing(Finished(new AGUIRunOutcomeInterrupt([])));
        await EndAsync(resume);
        await EndAsync(run);

        Turns.ShouldNotContain(("priya", priyas));
    }

    // H was typed before the request and S having seen it. H goes first and cancels it; H's reply asks again.
    [Fact]
    public async Task AMessageThatSawACancelledRequest_DoesNotCancelTheNextOne()
    {
        Waiting(_priya);
        var earlier = await QueueAsync(_priya, "priya");
        var later = await QueueSeenAsync(_priya, "priya");

        var run = await RunAsync(_priya, earlier);
        WaitingOn(_priya, "call-2");
        run.Closing(Finished(new AGUIRunOutcomeInterrupt([])));
        await EndAsync(run);

        (Turns.Contains(("priya", later)), Shown("priya").Single().WaitingForApproval).ShouldBe((false, true));
    }

    [Fact]
    public async Task ReconnectingWithWhatWasSeenBefore_DoesNotReleaseAgainstANewRequest()
    {
        WaitingOn(_priya, "call-2");

        await QueueSeenAsync(_priya, "priya", "call-1");

        Turns.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AMessageIsReleased_OnlyWhenItSawEveryRequestStillWaiting(bool sawBoth)
    {
        WaitingOn(_priya, "call-1", "call-2");

        var priyas = await QueueSeenAsync(_priya, "priya", sawBoth ? ["call-2", "call-1"] : ["call-1"]);

        Turns.Contains(("priya", priyas)).ShouldBe(sawBoth);
    }

    // Another request had the same call id, so having seen that id proves nothing.
    [Fact]
    public async Task ARequestThatCannotBeToldApart_StaysUncancelled()
    {
        WaitingOn(_priya, [null]);

        await QueueSeenAsync(_priya, "priya");

        Turns.ShouldBeEmpty();
    }

    [Fact]
    public async Task ADeferredTurn_CountsNoMiss()
    {
        var priyas = await QueueAsync(_priya, "priya");

        for (var i = 0; i < CopilotWorkspaceQueues.MaxMissedTurns * 2; i++)
        {
            await DeferAsync(_priya, "priya", priyas);
            await PassAsync(CopilotWorkspaceQueues.TurnWindow);
        }

        (ShownIds("priya").Single(), Turns[^1]).ShouldBe((priyas, ("priya", priyas)));
    }

    [Fact]
    public async Task ADeferredTurn_LetsAnotherPersonGoAtOnce()
    {
        var priyas = await QueueAsync(_priya, "priya");
        var sams = await QueueAsync(_sam, "sam");

        await DeferAsync(_priya, "priya", priyas);

        Turns[^1].ShouldBe(("sam", sams));
    }

    [Fact]
    public async Task ADeferredTurn_DoesNotDelayAMessageQueuedAfterwards()
    {
        var priyas = await QueueAsync(_priya, "priya");
        await DeferAsync(_priya, "priya", priyas);

        var sams = await QueueAsync(_sam, "sam");

        Turns[^1].ShouldBe(("sam", sams));
    }

    [Fact]
    public async Task ADeferredTurn_PutsMyLaterMessagesOffToo()
    {
        var priyas = await QueueAsync(_priya, "priya");
        await QueueAsync(_priya, "priya");
        var sams = await QueueAsync(_sam, "sam");

        await DeferAsync(_priya, "priya", priyas);

        Turns[^1].ShouldBe(("sam", sams));
    }

    [Theory]
    [InlineData(CopilotWorkspaceQueues.MaxDeferredTurns - 1, false)]
    [InlineData(CopilotWorkspaceQueues.MaxDeferredTurns, true)]
    public async Task ATurnPutOffTooOften_GoesBehindOtherPeople(int times, bool behind)
    {
        var priyas = await QueueAsync(_priya, "priya");
        await DeferRepeatedlyAsync(priyas, times);
        var run = await RunAsync();
        var sams = await QueueAsync(_sam, "sam");

        await EndAsync(run);

        Turns[^1].ShouldBe(behind ? ("sam", sams) : ("priya", priyas));
    }

    [Fact]
    public async Task ATurnPutOffTooOften_IsStillGiven_AndNeverDiscarded()
    {
        var priyas = await QueueAsync(_priya, "priya");

        await DeferRepeatedlyAsync(priyas, CopilotWorkspaceQueues.MaxDeferredTurns * 2);

        (ShownIds("priya").Single(), Turns[^1]).ShouldBe((priyas, ("priya", priyas)));
    }

    [Fact]
    public async Task ARunOfMyOwn_PutsMyMessageBackInItsPlace()
    {
        var priyas = await QueueAsync(_priya, "priya");
        await DeferRepeatedlyAsync(priyas, CopilotWorkspaceQueues.MaxDeferredTurns);
        var run = await RunAsync(_priya);
        await QueueAsync(_sam, "sam");

        await EndAsync(run);

        Turns[^1].ShouldBe(("priya", priyas));
    }

    [Fact]
    public async Task TakingADeferredMessageBack_LeavesNoTimer()
    {
        var priyas = await QueueAsync(_priya, "priya");
        await DeferAsync(_priya, "priya", priyas);

        await UnqueueAsync(_priya, "priya", priyas);

        (_f.Queues.ChatCount, _f.Clock.ActiveTimers).ShouldBe((0, 0));
    }

    private async Task DeferRepeatedlyAsync(Guid itemId, int times)
    {
        for (var i = 0; i < times; i++)
        {
            await DeferAsync(_priya, "priya", itemId);
            await PassAsync(CopilotWorkspaceQueues.TurnWindow);
        }
    }

    [Fact]
    public async Task ADeferredTurn_HasTheRequestsReadAgain()
    {
        var priyas = await QueueAsync(_priya, "priya");
        Waiting(_priya);

        await DeferAsync(_priya, "priya", priyas);
        await PassAsync(CopilotWorkspaceQueues.TurnWindow);

        Shown("priya").Single().WaitingForApproval.ShouldBeTrue();
    }

    [Fact]
    public async Task OnlyMyOwnTurnCanBeDeferred()
    {
        var priyas = await QueueAsync(_priya, "priya");

        await DeferAsync(_sam, "sam", priyas);
        await MissAsync();
        await MissAsync();
        await MissAsync();

        _f.Queues.ChatCount.ShouldBe(0);
    }

    private async Task DeferAsync(Guid userKey, string connectionId, Guid itemId)
    {
        await Hub(userKey, connectionId).Defer(_chat, itemId);
        await SettleAsync();
    }

    [Fact]
    public async Task AnAnswerRefusedBecauseAnotherReplyRuns_KeepsMyMessageHeld()
    {
        var (priyas, _) = await AskWithBothQueuedAsync();
        var sams = _f.Queues.Start(_chat, _sam, []);

        // An approval sends no message.
        _f.Queues.Refused(_chat, _priya, []);
        await SettleAsync();
        await EndAsync(sams);

        Turns.ShouldNotContain(("priya", priyas));
    }

    [Fact]
    public async Task ReconnectingWithAHeldMessage_KeepsItHeld()
    {
        Waiting(_priya);
        var priyas = await QueueAsync(_priya, "priya");

        await DisconnectAsync(_priya, "priya");
        Reconnect(_priya, "priya-2");
        await QueueAsync(_priya, "priya-2", priyas);

        Turns.ShouldBeEmpty();
    }

    [Fact]
    public async Task ARunThatFinishesWithNothingToAnswer_NeedsNoReadWhenNothingWaited()
    {
        await QueueAsync(_priya, "priya");
        await QueueAsync(_sam, "sam");
        var before = AskerReads;

        await RunThatFinishesAsync(_priya);

        AskerReads.ShouldBe(before);
    }

    [Fact]
    public async Task ARunThatIsStopped_HasTheRequestsReadAgain()
    {
        await QueueAsync(_sam, "sam");
        var run = await RunAsync(_priya);
        await QueueAsync(_priya, "priya");
        var before = AskerReads;

        await EndAsync(run);

        AskerReads.ShouldBe(before + 1);
    }

    [Fact]
    public async Task AHeldMessage_IsOnlyLookedAtOnceACheck()
    {
        Waiting(_priya);
        await QueueAsync(_priya, "priya");
        var before = AskerReads;

        await PassAsync(CopilotWorkspaceQueues.HoldCheck);

        AskerReads.ShouldBe(before + 1);
    }

    [Fact]
    public async Task TakingAHeldMessageBack_LeavesNoTimer()
    {
        Waiting(_priya);
        var priyas = await QueueAsync(_priya, "priya");

        await UnqueueAsync(_priya, "priya", priyas);

        (_f.Queues.ChatCount, _f.Clock.ActiveTimers).ShouldBe((0, 0));
    }
}
