using Microsoft.Extensions.AI;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Core.UserData;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Notifications;

using Xunit;

using static Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations.SharedChatHarness;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

/// <summary>A tool call waiting for one person's approval while others go on using the chat.</summary>
public class WaitingApprovalTests
{
    // Anna asks for something that needs her approval.
    private static async Task<SharedChatHarness> AnnaIsAskedAsync(params AIContent[] reply)
    {
        var chat = new SharedChatHarness().Replies(reply.Length == 0 ? [Call("c1")] : reply);
        (await chat.SayAsync(Anna, "add 5 to home")).Ok.ShouldBeTrue();
        return chat;
    }

    [Fact]
    public async Task AColleaguesMessage_IsAnswered_AndTheRequestStaysOpen()
    {
        var chat = await AnnaIsAskedAsync();

        var outcome = await chat.SayAsync(Ben, "what's the weather?");

        (outcome.Ok, string.Join(",", chat.Unanswered), chat.Runs).ShouldBe((true, "c1", 0));
    }

    [Fact]
    public async Task TheModel_IsToldTheActionStillWaits_AndThatAnotherPersonMayAskForIt()
    {
        var chat = await AnnaIsAskedAsync();

        await chat.SayAsync(Ben, "what's the weather?");

        chat.ModelSawText.ShouldContain("call c1 / tool:result c1=Not carried out yet");
        chat.ModelSawText.ShouldContain("who may not be the person now writing");
        chat.ModelSawText.ShouldContain("Do not repeat it on their behalf or on your own");
        chat.ModelSawText.ShouldContain(
            "If the person now writing asks for this action in their own message, call the tool");
        chat.InvalidHistories.ShouldBeEmpty();
    }

    [Fact]
    public async Task TheStandInResult_IsNeitherStoredNorSent()
    {
        var chat = await AnnaIsAskedAsync();

        await chat.SayAsync(Ben, "what's the weather?");

        (chat.StoredJson + chat.Wire).ShouldNotContain("Not carried out yet");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public async Task TheAsker_CanApproveAfterOthersTurns_AndItRunsOnce(int turns)
    {
        var chat = await AnnaIsAskedAsync();
        for (var i = 0; i < turns; i++)
        {
            await chat.SayAsync(Ben, "question " + i);
        }

        var outcome = await chat.AnswerAsync(Anna, "c1", approve: true);
        await chat.SayAsync(Ben, "after");

        (outcome.Ok, chat.Runs, chat.Unanswered.Count).ShouldBe((true, 1, 0));
        chat.InvalidHistories.ShouldBeEmpty();
    }

    [Fact]
    public async Task TheAsker_CanDenyAfterOthersTurns()
    {
        var chat = await AnnaIsAskedAsync();
        await chat.SayAsync(Ben, "question");

        var outcome = await chat.AnswerAsync(Anna, "c1", approve: false);
        await chat.SayAsync(Ben, "after");

        (outcome.Ok, chat.Runs, chat.Unanswered.Count).ShouldBe((true, 0, 0));
        chat.InvalidHistories.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ALateAnswer_IsGivenToTheModelAfterOthersTurns(bool approve)
    {
        var chat = await AnnaIsAskedAsync();
        await chat.SayAsync(Ben, "headline please, no tools");

        await chat.AnswerAsync(Anna, "c1", approve);

        chat.ModelSawText.ShouldContain("user:headline please, no tools / assistant:ok / user:add 5 to home / assistant:call c1");
        chat.InvalidHistories.ShouldBeEmpty();
    }

    [Fact]
    public async Task NobodyElse_CanApprove()
    {
        var chat = await AnnaIsAskedAsync();
        await chat.SayAsync(Ben, "question");

        var outcome = await chat.AnswerAsync(Ben, "c1", approve: true);

        (outcome.Status, chat.Runs, chat.Unanswered.Count).ShouldBe((403, 0, 1));
    }

    [Fact]
    public async Task TheAskersNewMessage_CancelsTheRequest_BeforeTheMessage()
    {
        var chat = await AnnaIsAskedAsync();
        await chat.SayAsync(Ben, "question");

        await chat.SayAsync(Anna, "never mind");

        var stored = Describe(chat.Stored);
        stored.IndexOf("denies c1", StringComparison.Ordinal)
            .ShouldBeLessThan(stored.IndexOf("never mind", StringComparison.Ordinal));
        chat.ModelSawText.ShouldEndWith("user:never mind");
        (chat.Unanswered.Count, chat.Runs).ShouldBe((0, 0));
        chat.InvalidHistories.ShouldBeEmpty();
    }

    [Fact]
    public async Task ACancelledRequest_DoesNotBlameABrowserReload()
    {
        var chat = await AnnaIsAskedAsync();

        await chat.SayAsync(Anna, "never mind");

        chat.ModelSawText.ShouldContain("Auto-denied");
        chat.ModelSawText.ShouldNotContain("reload");
    }

    [Fact]
    public async Task SeveralPeoplesRequests_AreCancelledOnlyByTheirOwnMessages()
    {
        var chat = await AnnaIsAskedAsync();
        chat.Replies(Call("c2", amount: 7));
        await chat.SayAsync(Ben, "add 7 to home");

        await chat.SayAsync(Anna, "never mind");
        var afterAnna = string.Join(",", chat.Unanswered);
        var outcome = await chat.AnswerAsync(Ben, "c2", approve: true);

        (afterAnna, outcome.Ok, chat.Runs).ShouldBe(("c2", true, 1));
        chat.InvalidHistories.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TheSameActionAskedTwice_RunsOnlyForTheFirstApproval(bool bensFirst)
    {
        var chat = await AnnaIsAskedAsync();
        chat.Replies(Call("c2"));
        await chat.SayAsync(Ben, "add 5 to home");

        var (first, second) = bensFirst ? ((Ben, "c2"), (Anna, "c1")) : ((Anna, "c1"), (Ben, "c2"));
        await chat.AnswerAsync(first.Item1, first.Item2, approve: true);
        var outcome = await chat.AnswerAsync(second.Item1, second.Item2, approve: true);

        (outcome.Status, chat.Runs).ShouldBe((403, 1));
        outcome.Error.ShouldNotBeNull().ShouldContain("already");
    }

    [Fact]
    public async Task TheModel_IsToldWhySuchARequestWasCancelled()
    {
        var chat = await AnnaIsAskedAsync();
        chat.Replies(Call("c2"));
        await chat.SayAsync(Ben, "add 5 to home");
        await chat.AnswerAsync(Ben, "c2", approve: true);

        await chat.SayAsync(Ben, "and now?");

        chat.ModelSawText.ShouldContain("result c1=Not carried out from this request");
        chat.InvalidHistories.ShouldBeEmpty();
    }

    [Fact]
    public async Task TheSameActionAskedForLater_IsNotBlocked()
    {
        var chat = await AnnaIsAskedAsync();
        await chat.AnswerAsync(Anna, "c1", approve: true);
        chat.Replies(Call("c2"));
        await chat.SayAsync(Ben, "add 5 to home");

        var outcome = await chat.AnswerAsync(Ben, "c2", approve: true);

        (outcome.Ok, chat.Runs).ShouldBe((true, 2));
    }

    [Fact]
    public async Task ADifferentAction_IsNotBlocked()
    {
        var chat = await AnnaIsAskedAsync();
        chat.Replies(Call("c2", amount: 6));
        await chat.SayAsync(Ben, "add 6 to home");
        await chat.AnswerAsync(Ben, "c2", approve: true);

        var outcome = await chat.AnswerAsync(Anna, "c1", approve: true);

        (outcome.Ok, chat.Runs).ShouldBe((true, 2));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnApprovedRunThatSavesNothing_CannotBeApprovedAgain(bool blocked)
    {
        var chat = await AnnaIsAskedAsync();
        _ = blocked ? chat.IsBlocked() : chat.Fails();
        await chat.AnswerAsync(Anna, "c1", approve: true);

        var again = await chat.AnswerAsync(Anna, "c1", approve: true);

        chat.Runs.ShouldBe(1);
        // A failed run keeps what it did; a blocked one keeps nothing, so only the mark stops a second run.
        again.Status.ShouldBe(403);
    }

    [Fact]
    public async Task AfterABlockedApproval_TheModelIsToldTheOutcomeIsUnknown()
    {
        var chat = await AnnaIsAskedAsync();
        chat.IsBlocked();
        await chat.AnswerAsync(Anna, "c1", approve: true);

        await chat.SayAsync(Ben, "did it work?");

        chat.ModelSawText.ShouldContain("its outcome is not known");
        chat.InvalidHistories.ShouldBeEmpty();
    }

    [Fact]
    public async Task AColleaguesRunOfTheSameAction_ThatSavesNothing_StillBlocksTheRequest()
    {
        var chat = await AnnaIsAskedAsync();
        chat.Replies(Call("c2"));
        await chat.SayAsync(Ben, "add 5 to home");
        chat.IsBlocked();
        await chat.AnswerAsync(Ben, "c2", approve: true);

        var outcome = await chat.AnswerAsync(Anna, "c1", approve: true);

        (outcome.Status, chat.Runs).ShouldBe((403, 1));
    }

    [Fact]
    public async Task ARunThatNoLongerHoldsTheLock_DoesNotRunTheTool()
    {
        var chat = await AnnaIsAskedAsync();
        chat.HoldsLock = false;

        await chat.AnswerAsync(Anna, "c1", approve: true);

        chat.Runs.ShouldBe(0);
    }

    [Fact]
    public async Task RedoingSomeoneElsesTurn_LeavesTheRequestOpenAndApprovable()
    {
        var chat = await AnnaIsAskedAsync();
        await chat.SayAsync(Ben, "question");

        var redo = await chat.RedoAsync(Ben);
        var outcome = await chat.AnswerAsync(Anna, "c1", approve: true);

        (redo.Ok, outcome.Ok, chat.Runs).ShouldBe((true, true, 1));
        chat.InvalidHistories.ShouldBeEmpty();
    }

    [Fact]
    public async Task TheOwnerRedoingAColleaguesTurn_DoesNotCancelTheirOwnRequest()
    {
        var chat = await AnnaIsAskedAsync();
        await chat.SayAsync(Ben, "question");

        await chat.RedoAsync(Anna);

        chat.Unanswered.ShouldBe(["c1"]);
    }

    [Fact]
    public async Task ALateApprovalThatWasRedoneAway_CannotBeGivenAgain()
    {
        var chat = await AnnaIsAskedAsync();
        await chat.SayAsync(Ben, "question");
        await chat.AnswerAsync(Anna, "c1", approve: true);
        await chat.RedoAsync(Ben);

        var again = await chat.AnswerAsync(Anna, "c1", approve: true);
        await chat.SayAsync(Ben, "after");

        (again.Status, chat.Runs).ShouldBe((403, 1));
        chat.InvalidHistories.ShouldBeEmpty();
    }

    [Fact]
    public async Task RedoingTheTurnThatCancelledARequest_LeavesAUsableHistory()
    {
        var chat = await AnnaIsAskedAsync();
        await chat.SayAsync(Anna, "never mind");

        var redo = await chat.RedoAsync(Anna);
        var next = await chat.SayAsync(Ben, "after");

        (redo.Ok, next.Ok, chat.Runs).ShouldBe((true, true, 0));
        chat.InvalidHistories.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true, false, 1)]
    [InlineData(false, true, 1)]
    [InlineData(true, true, 2)]
    public async Task SeveralCallsInOneReply_AreEachAnswered(bool first, bool second, int runs)
    {
        var chat = await AnnaIsAskedAsync(Call("c1"), Call("c2", amount: 6));
        await chat.SayAsync(Ben, "question");

        var outcome = await chat.AnswerAsync(Anna, ("c1", first), ("c2", second));
        await chat.SayAsync(Ben, "after");

        (outcome.Ok, chat.Runs, chat.Unanswered.Count).ShouldBe((true, runs, 0));
        chat.InvalidHistories.ShouldBeEmpty();
    }

    [Fact]
    public async Task TwoIdenticalCallsInOneReply_EachRunOnTheirOwnApproval()
    {
        var chat = await AnnaIsAskedAsync(Call("c1"), Call("c2"));

        await chat.AnswerAsync(Anna, ("c1", true), ("c2", true));

        chat.Runs.ShouldBe(2);
    }

    // As before: a resume that answers only one of a reply's calls denies the rest.
    [Fact]
    public async Task ACallLeftUnansweredInTheSameReply_IsCancelled()
    {
        var chat = await AnnaIsAskedAsync(Call("c1"), Call("c2", amount: 6));

        await chat.AnswerAsync(Anna, "c1", approve: true);
        await chat.SayAsync(Ben, "after");

        (chat.Runs, chat.Unanswered.Count).ShouldBe((1, 0));
        chat.InvalidHistories.ShouldBeEmpty();
    }

    // With thinking on, a provider refuses a reply that is only a thought once its call has moved away.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ALateAnswerWithThinking_LeavesAUsableHistory(bool approve)
    {
        var chat = await AnnaIsAskedAsync(Thought(), Call("c1"));
        await chat.SayAsync(Ben, "question");
        chat.ModelSawText.ShouldContain("assistant:thought+call c1");

        var outcome = await chat.AnswerAsync(Anna, "c1", approve);
        await chat.SayAsync(Ben, "after");

        outcome.Ok.ShouldBeTrue();
        chat.InvalidHistories.ShouldBeEmpty();
        chat.ModelSawText.ShouldNotContain("assistant:thought /");
    }

    // Once the call moves to where it was answered, the thought before it must not end the old reply.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ALateAnswerToAReplyWithTextAndThinking_LeavesAUsableHistory(bool approve)
    {
        var chat = await AnnaIsAskedAsync(new TextContent("Let me"), Thought(), Call("c1"));
        await chat.SayAsync(Ben, "question");

        var outcome = await chat.AnswerAsync(Anna, "c1", approve);
        var after = await chat.SayAsync(Ben, "after");
        var later = await chat.SayAsync(Anna, "hello?");

        (outcome.Ok, after.Ok, later.Ok, string.Join("|", chat.InvalidHistories)).ShouldBe((true, true, true, ""));
    }

    // The owner redoing a colleague's turn can leave one person with requests from two replies.
    [Fact]
    public async Task AnsweringOneReplysRequest_LeavesAnotherReplysOpen()
    {
        var chat = await AnnaIsAskedAsync();
        await chat.SayAsync(Ben, "add 7");
        chat.Replies(Call("c2", amount: 7));
        await chat.RedoAsync(Anna);

        var outcome = await chat.AnswerAsync(Anna, "c2", approve: true);

        (outcome.Ok, string.Join(",", chat.Unanswered), chat.Runs).ShouldBe((true, "c1", 1));
        chat.InvalidHistories.ShouldBeEmpty();
    }

    [Fact]
    public async Task ADenialThatWasRedoneAway_StaysADenial()
    {
        var chat = await AnnaIsAskedAsync();
        await chat.SayAsync(Ben, "question");
        await chat.AnswerAsync(Anna, "c1", approve: false);
        await chat.RedoAsync(Ben);

        var again = await chat.AnswerAsync(Anna, "c1", approve: true);
        await chat.SayAsync(Ben, "and?");

        (again.Status, chat.Runs).ShouldBe((403, 0));
        chat.ModelSawText.ShouldContain("result c1=Not carried out: the person who asked for it denied it");
        chat.InvalidHistories.ShouldBeEmpty();
    }

    // The denial the server adds for a reply's other call goes the same way when the turn is redone.
    [Fact]
    public async Task ACancellationThatWasRedoneAway_StaysCancelled()
    {
        var chat = await AnnaIsAskedAsync(Call("c1"), Call("c2", amount: 6));
        await chat.SayAsync(Ben, "question");
        await chat.AnswerAsync(Anna, "c1", approve: true);
        await chat.RedoAsync(Ben);

        var again = await chat.AnswerAsync(Anna, "c2", approve: true);
        await chat.SayAsync(Ben, "and?");

        (again.Status, chat.Runs).ShouldBe((403, 1));
        chat.ModelSawText.ShouldContain("result c2=Not carried out: the request was cancelled when the conversation moved on");
        chat.InvalidHistories.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ARequestClosedElsewhereBeforeTheToolStarts_IsNotRun(bool beforeTheHistoryIsRead)
    {
        var chat = await AnnaIsAskedAsync();
        Action close = () => chat.Close(new Dictionary<string, AIToolApprovalClosure>
        {
            ["ficc_c1"] = AIToolApprovalClosure.AccessChanged,
        });
        if (beforeTheHistoryIsRead)
        {
            chat.BeforeRun = close;
        }
        else
        {
            chat.BeforeClose = close;
        }

        await chat.AnswerAsync(Anna, "c1", approve: true);

        chat.Runs.ShouldBe(0);
    }

    [Fact]
    public async Task RemovingAUser_CancelsWhatOnlyTheyCouldApprove()
    {
        var repository = new Mock<IAIConversationRepository>();
        var user = Mock.Of<IUser>(u => u.Key == Anna);

        await new AIUserDeletedConversationStateHandler(repository.Object)
            .HandleAsync(new UserDeletedNotification(user, new EventMessages()), default);

        repository.Verify(r => r.CloseApprovalRequestsOfUserAsync(Anna, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ErasingAUsersAIData_CancelsWhatOnlyTheyCouldApprove()
    {
        var repository = new Mock<IAIConversationRepository>();

        await new AIUserDataErasingConversationStateHandler(repository.Object)
            .HandleAsync(new AIUserDataErasingNotification(Anna, new EventMessages()), default);

        repository.Verify(r => r.CloseApprovalRequestsOfUserAsync(Anna, It.IsAny<CancellationToken>()), Times.Once);
    }

    // A call with no arguments has nothing to compare or blank, and waits like any other.
    [Fact]
    public async Task AWaitingCallWithNoArguments_LetsAColleagueGoOn()
    {
        var chat = new SharedChatHarness().Replies(NoArgumentCall("c1"));
        await chat.SayAsync(Anna, "add a visit");

        var first = await chat.SayAsync(Ben, "question");
        var second = await chat.SayAsync(Ben, "another");

        (first.Ok, second.Ok, chat.Runs).ShouldBe((true, true, 0));
        chat.InvalidHistories.ShouldBeEmpty();
    }

    [Fact]
    public void NumbersAndOrder_DoNotMakeADifferentAction()
    {
        var one = new FunctionCallContent("a", "move", new Dictionary<string, object?> { ["id"] = 5, ["to"] = "x", ["note"] = null });
        var same = new FunctionCallContent(
            "b",
            "move",
            new Dictionary<string, object?>
            {
                ["to"] = System.Text.Json.JsonSerializer.SerializeToElement("x"),
                ["id"] = System.Text.Json.JsonDocument.Parse("5.0").RootElement,
            });

        AIToolApprovals.ActionKey(same).ShouldBe(AIToolApprovals.ActionKey(one));
    }
}
