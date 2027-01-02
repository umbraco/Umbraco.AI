using System.Runtime.CompilerServices;
using System.Text.Json;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Copilot.Workspace.Core.Surfaces;
using Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;
using Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Hubs;
using Umbraco.AI.Agent.Copilot.Workspace.Web.Api.Management.Stream.Controllers;
using Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;
using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Agents.Selection;
using Umbraco.AI.Agent.Core.AGUI;
using Umbraco.AI.Agent.Core.FileStore;
using Umbraco.AI.Agent.Core.Surfaces;
using Umbraco.AI.AGUI.Events;
using Umbraco.AI.AGUI.Events.Lifecycle;
using Umbraco.AI.AGUI.Models;
using Umbraco.AI.AGUI.Streaming;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

using Xunit;

using AIAgent = Umbraco.AI.Agent.Core.Agents.AIAgent;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Api.Management.Stream;

/// <summary>
/// <c>stream-agui</c> for a shared chat: who may send, one reply at a time, and the run lock's life.
/// The controller, run coordinator, stream wrapper and history provider are real; the stores are fakes.
/// </summary>
public class StreamConversationRunLockTests
{
    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly Guid Member = Guid.NewGuid();

    private static readonly AIAgent ExplicitAgent = new()
    {
        Id = Guid.NewGuid(),
        Alias = "writer",
        Name = "Writer",
        IsActive = true,
        SurfaceIds = [CopilotWorkspaceAgentSurface.SurfaceId],
    };

    [Fact]
    public async Task ACollaborator_GetsTheStream_UnderTheirOwnLock()
    {
        var harness = new Harness { User = Member };

        var events = await ReadAsync(await harness.StreamAsync());

        events.ShouldBe(["RUN_STARTED", "RUN_FINISHED"]);
        harness.Lock.TakenBy.ShouldBe([Member]);
    }

    [Fact]
    public async Task TheOwnerOfAChatOutsideAProject_IsNotLookedUpTwice()
    {
        var harness = new Harness { User = Owner };

        await ReadAsync(await harness.StreamAsync());

        harness.Repository.Verify(
            r => r.GetAccessFactsAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task SomeoneWhoMayOnlyRead_Gets404_AndNoLockIsTaken()
    {
        var harness = new Harness { User = Member, Facts = new(false, false, true, false) };

        var result = await harness.StreamAsync();

        StatusOf(result).ShouldBe(StatusCodes.Status404NotFound);
        harness.Lock.TakenBy.ShouldBeEmpty();
    }

    [Fact]
    public async Task SomeoneRemovedBeforeTheLockIsTaken_Gets404_AndTheLockIsReleased()
    {
        var harness = new Harness { User = Member };
        harness.Lock.OnTake = () => harness.Facts = new(false, false, false, false);

        var result = await harness.StreamAsync();

        (StatusOf(result), harness.Lock.Released, harness.Lock.HeldBy).ShouldBe((StatusCodes.Status404NotFound, 1, (Guid?)null));
    }

    [Fact]
    public async Task AnAccessCheckThatFailsUnderTheLock_ReleasesIt()
    {
        var harness = new Harness { User = Member };
        harness.Lock.OnTake = () => harness.Repository
            .Setup(r => r.GetAccessFactsAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TimeoutException("database busy"));

        await Should.ThrowAsync<TimeoutException>(() => harness.StreamAsync());

        harness.Lock.Released.ShouldBe(1);
    }

    [Fact]
    public async Task AChatThatDoesNotExist_Is404()
    {
        var harness = new Harness { User = Member, Exists = false };

        StatusOf(await harness.StreamAsync()).ShouldBe(StatusCodes.Status404NotFound);
    }

    [Fact]
    public async Task WhileAReplyRuns_TheNextSenderGets409_NamingWhoseItIs()
    {
        var harness = new Harness { User = Member };
        harness.Lock.HeldBy = Owner;

        var problem = ProblemOf(await harness.StreamAsync());

        problem.Status.ShouldBe(StatusCodes.Status409Conflict);
        problem.Extensions["activeRunUserKey"].ShouldBe(Owner);
        problem.Extensions["activeRunUserName"].ShouldBe("Olive Owner");
    }

    [Fact]
    public async Task ALockThatCannotBeTakenButHasNoHolder_IsTriedOnceMore_ThenIs409WithNoOne()
    {
        var harness = new Harness { User = Member };
        harness.Lock.RefusesWithoutHolder = true;

        var problem = ProblemOf(await harness.StreamAsync());

        problem.Status.ShouldBe(StatusCodes.Status409Conflict);
        problem.Extensions["activeRunUserKey"].ShouldBeNull();
        harness.Lock.TakenBy.Count.ShouldBe(2);
    }

    [Fact]
    public async Task AChatDeletedBeforeTheLockIsTaken_Is404()
    {
        var harness = new Harness { User = Owner };
        harness.Lock.RefusesWithoutHolder = true;
        harness.Lock.OnTake = () => harness.Exists = false;

        StatusOf(await harness.StreamAsync()).ShouldBe(StatusCodes.Status404NotFound);
    }

    [Fact]
    public async Task TwoRunsAtOnce_OnlyTheFirstRuns_UntilItEnds()
    {
        var harness = new Harness { User = Member };
        var first = await harness.StreamAsync();

        var second = await harness.StreamAsync();
        await ReadAsync(first);
        var third = await harness.StreamAsync();

        StatusOf(second).ShouldBe(StatusCodes.Status409Conflict);
        third.ShouldBeOfType<AGUIEventStreamResult>();
    }

    [Fact]
    public async Task TheLockIsFree_WhenTheClientSeesTheRunFinish()
    {
        var harness = new Harness { User = Member };
        var saved = false;
        harness.Events = _ => RunWithWorkAfterItsLastEvent(() => saved = true);
        var atClose = new List<(bool Saved, bool Released)>();

        await ReadAsync(await harness.StreamAsync(), type =>
        {
            if (type == "RUN_FINISHED")
            {
                atClose.Add((saved, harness.Lock.Released == 1));
            }
        });

        atClose.ShouldBe([(true, true)]);
    }

    [Fact]
    public async Task ARunThatFails_ReleasesTheLock()
    {
        var harness = new Harness { User = Member, Events = _ => Failing() };

        await Record.ExceptionAsync(async () => await ReadAsync(await harness.StreamAsync()));

        harness.Lock.Released.ShouldBe(1);
    }

    [Fact]
    public async Task AClientThatDisconnects_ReleasesTheLock()
    {
        using var request = new CancellationTokenSource();
        var harness = new Harness { User = Member, Events = Endless };
        var result = await harness.StreamAsync(request.Token);

        await Record.ExceptionAsync(() => ReadAsync(result, _ => request.Cancel(), request.Token));

        harness.Lock.Released.ShouldBe(1);
    }

    [Fact]
    public async Task AStreamThatIsNeverRead_ReleasesTheLockWhenTheResponseEnds_AndNeverHeartbeats()
    {
        var response = new CompletingResponseFeature();
        var harness = new Harness { User = Member, Response = response };
        await harness.StreamAsync();

        var beats = harness.Lock.Heartbeats;

        // A second heartbeat marks the time: five of its beats are five intervals in which the first stayed quiet.
        var clock = new FakeRunLock();
        await using (new AIConversationRunHeartbeat(
            Guid.NewGuid(), Guid.NewGuid(), clock, TimeSpan.FromMilliseconds(10), NullLogger.Instance))
        {
            await clock.WaitForBeatsAsync(5);
        }

        harness.Lock.Heartbeats.ShouldBe(beats);
        await response.CompleteAsync();

        harness.Lock.Released.ShouldBe(1);
    }

    [Fact]
    public async Task ARefusedAgent_ReleasesTheLock()
    {
        var harness = new Harness { User = Member, AgentRefused = true };

        StatusOf(await harness.StreamAsync()).ShouldBe(StatusCodes.Status403Forbidden);
        harness.Lock.Released.ShouldBe(1);
    }

    [Fact]
    public async Task ASetupStepThatThrows_ReleasesTheLock()
    {
        var harness = new Harness { User = Member, Events = _ => throw new InvalidOperationException("boom") };

        await Should.ThrowAsync<InvalidOperationException>(() => harness.StreamAsync());

        harness.Lock.Released.ShouldBe(1);
    }

    [Fact]
    public async Task ALongRun_HeartbeatsItsLock_OutsideTheRequestsContext()
    {
        var ambient = new AsyncLocal<string> { Value = "request scope" };
        var harness = new Harness { User = Member };
        string? seenByHeartbeat = "not run";
        harness.Lock.OnHeartbeat = () => seenByHeartbeat = ambient.Value;
        harness.Events = _ => UntilHeartbeats(harness.Lock, 2);

        await ReadAsync(await harness.StreamAsync());

        harness.Lock.Heartbeats.ShouldBeGreaterThanOrEqualTo(2);
        seenByHeartbeat.ShouldBeNull();
    }

    [Fact]
    public async Task OneFailedHeartbeat_DoesNotEndTheRun()
    {
        var harness = new Harness { User = Member };
        harness.Lock.OnHeartbeat = () =>
        {
            if (harness.Lock.Heartbeats == 1)
            {
                throw new TimeoutException("database busy");
            }
        };
        harness.Events = _ => UntilHeartbeats(harness.Lock, 3);

        var events = await ReadAsync(await harness.StreamAsync());

        events.ShouldBe(["RUN_STARTED", "RUN_FINISHED"]);
    }

    [Fact]
    public async Task ARunWhoseLockWasTakenOver_IsStopped_AndSaysSo()
    {
        var harness = new Harness { User = Member, Events = Endless };
        harness.Lock.HeartbeatAnswer = false;

        var events = await ReadAsync(await harness.StreamAsync()).WaitAsync(TimeSpan.FromSeconds(10));

        events[^1].ShouldBe("RUN_ERROR");
    }

    [Fact]
    public async Task AnApprovalAnotherPersonIsWaitingOn_Is403_AndTheLockIsReleased()
    {
        var harness = new Harness { User = Member };
        harness.StoresApprovalRequest("call-1", sender: Owner);

        var result = await harness.StreamAsync(resumes: "call-1");

        StatusOf(result).ShouldBe(StatusCodes.Status403Forbidden);
        harness.Lock.Released.ShouldBe(1);
    }

    [Fact]
    public async Task TheSendersOwnOpenApproval_Runs()
    {
        var harness = new Harness { User = Member };
        harness.StoresApprovalRequest("call-1", sender: Member);

        (await harness.StreamAsync(resumes: "call-1")).ShouldBeOfType<AGUIEventStreamResult>();
    }

    // Another member's run auto-denied it, so the client's resume would repeat the tool call.
    [Fact]
    public async Task TheSendersApprovalThatWasAlreadyAnswered_Is403()
    {
        var harness = new Harness { User = Member };
        harness.StoresApprovalRequest("call-1", sender: Member, answered: true);

        StatusOf(await harness.StreamAsync(resumes: "call-1")).ShouldBe(StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task AnApprovalThatIsNotStored_Is403()
    {
        var harness = new Harness { User = Owner };
        harness.StoresAFrontendTurn(Member);
        var ran = false;
        harness.Events = _ =>
        {
            ran = true;
            return Finishing();
        };

        var result = await harness.SendAsync([], "call-9", default);

        StatusOf(result).ShouldBe(StatusCodes.Status403Forbidden);
        ran.ShouldBeFalse();
        harness.Lock.Released.ShouldBe(1);
    }

    [Theory]
    [InlineData(AGUIResumeStatus.Cancelled, false)]
    [InlineData(AGUIResumeStatus.Cancelled, true)]
    [InlineData(AGUIResumeStatus.Resolved, false)]
    public async Task AnApprovalEntryThatAnswersNothing_Is400(AGUIResumeStatus status, bool withPayload)
    {
        var harness = new Harness { User = Member };
        harness.StoresApprovalRequest("call-1", Member);

        var result = await harness.ResumeAsync("call-1", status, withPayload ? new { approved = true } : null);

        StatusOf(result).ShouldBe(StatusCodes.Status400BadRequest);
    }

    [Fact]
    public async Task ARejectedApproval_Runs()
    {
        var harness = new Harness { User = Member };
        harness.StoresApprovalRequest("call-1", Member);

        var result = await harness.ResumeAsync("call-1", AGUIResumeStatus.Resolved, new { approved = false });

        (await ReadAsync(result)).ShouldContain("RUN_FINISHED");
    }

    // The binding is what gives the run, and so its context providers, the chat's id.
    [Fact]
    public async Task AnApprovalResume_RunsBoundToTheConversation()
    {
        var harness = new Harness { User = Member };
        harness.StoresApprovalRequest("call-1", Member);

        await ReadAsync(await harness.ResumeAsync("call-1", AGUIResumeStatus.Resolved, new { approved = true }));

        harness.BoundConversationId.ShouldBe(harness.ConversationId);
    }

    [Fact]
    public async Task AFrontendToolResume_RunsBoundToTheConversation()
    {
        var harness = new Harness { User = Member };
        harness.StoresAFrontendTurn(Member);

        await ReadAsync(await harness.SendAsync(
            [new AGUIMessage { Id = "t1", Role = AGUIMessageRole.Tool, ToolCallId = "C", Content = "shown" }], null, default));

        harness.BoundConversationId.ShouldBe(harness.ConversationId);
    }

    [Fact]
    public async Task AChatThatEndsInAnApprovalAnswer_HasNothingToReplyTo()
    {
        var harness = new Harness { User = Member };
        harness.StoresApprovalRequest("call-1", Member, answered: true);

        StatusOf(await harness.SendAsync()).ShouldBe(StatusCodes.Status400BadRequest);
    }

    // A denial another person's run added doesn't make the turns after it theirs.
    [Fact]
    public async Task SomeoneElsesDenial_LeavesTheTurnWithWhoeverSentItsMessage()
    {
        var harness = new Harness { User = Member };
        harness.Stores(new ChatMessage(ChatRole.User, "do it") { MessageId = "u1" }, Member);
        var denied = new ToolApprovalRequestContent("ficc_old", new FunctionCallContent("old", "delete_content"));
        harness.Stores(new ChatMessage(ChatRole.User, [denied.CreateResponse(false, "auto")]), Owner);
        harness.Stores(new ChatMessage(ChatRole.Assistant,
            [new ToolApprovalRequestContent("ficc_new", new FunctionCallContent("new", "delete_content"))]));

        (await harness.StreamAsync(resumes: "new")).ShouldBeOfType<AGUIEventStreamResult>();
    }

    // The queue: a message waiting behind a run gets its turn however the run ends.

    [Theory]
    [InlineData("finishes")]
    [InlineData("fails")]
    [InlineData("disconnects")]
    [InlineData("is refused")]
    [InlineData("throws during setup")]
    public async Task TheNextQueuedMessageGetsItsTurn_OnceTheLockIsFree_HoweverTheRunEnds(string ending)
    {
        using var request = new CancellationTokenSource();
        var harness = new Harness { User = Member, AgentRefused = ending == "is refused" };
        harness.Events = ending switch
        {
            "fails" => _ => Failing(),
            "disconnects" => Endless,
            "throws during setup" => _ => throw new InvalidOperationException("boom"),
            _ => harness.Events,
        };
        harness.Watched();
        var waiting = harness.QueuedByAnother();
        var freeAtTurn = new List<bool>();
        harness.Relay.Sink.OnSend = method =>
        {
            if (method == "yourTurn")
            {
                freeAtTurn.Add(harness.Lock.Released == 1);
            }
        };

        await Record.ExceptionAsync(async () =>
        {
            var result = await harness.StreamAsync(request.Token);
            if (result is AGUIEventStreamResult)
            {
                await ReadAsync(
                    result,
                    _ =>
                    {
                        if (ending == "disconnects")
                        {
                            request.Cancel();
                        }
                    },
                    request.Token);
            }
        });

        (await harness.TurnsAsync()).ShouldBe([waiting]);
        freeAtTurn.ShouldBe([true]);
    }

    [Fact]
    public async Task AStreamThatIsNeverRead_GivesTheNextTurnWhenTheResponseEnds()
    {
        var response = new CompletingResponseFeature();
        var harness = new Harness { User = Member, Response = response };
        harness.Watched();
        var waiting = harness.QueuedByAnother();
        await harness.StreamAsync();

        await response.CompleteAsync();

        (await harness.TurnsAsync()).ShouldBe([waiting]);
    }

    // The server restarted during a run: the lock is held until it goes stale, and the queue knows of no run.
    [Fact]
    public async Task AQueuedMessageRefusedWhileAnUnknownRunHoldsTheLock_KeepsItsPlaceUntilTheLockGoesStale()
    {
        var harness = new Harness();
        harness.User = harness.AddMember();
        harness.Lock.HeldBy = Owner;
        var queued = Guid.NewGuid();
        harness.Queued(harness.User, queued);

        var result = await harness.SendOnEveryTurnAsync(queued, 7, () => harness.Lock.HeldBy = null);

        result.ShouldBeOfType<AGUIEventStreamResult>();
        (await harness.TurnsAsync()).ShouldBe(Enumerable.Repeat(queued, 8));
        (await harness.QueueAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task AQueuedMessageBehindALockThatCouldNotBeReleased_GetsItsTurnOnceItGoesStale()
    {
        var harness = new Harness { User = Member };
        harness.Lock.ReleaseFails = true;
        var queued = harness.QueuedByAnother();
        var sender = harness.QueuedSender;
        await ReadAsync(await harness.StreamAsync());
        harness.User = sender;

        var result = await harness.SendOnEveryTurnAsync(
            queued,
            7,
            () =>
            {
                harness.Lock.HeldBy = null;
                harness.Lock.ReleaseFails = false;
            });

        result.ShouldBeOfType<AGUIEventStreamResult>();
        (await harness.TurnsAsync()).ShouldBe(Enumerable.Repeat(queued, 8));
        (await harness.QueueAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task WhileAReplyStreams_WatchReportsItAsTheSendersRun()
    {
        var harness = new Harness { User = Member };
        var during = new List<Guid?>();

        await ReadAsync(await harness.StreamAsync(), _ => during.Add(harness.ActiveRunSender()));

        during.ShouldContain(Member);
    }

    [Fact]
    public async Task ARequestCarryingTheSendersQueuedMessage_TakesItOutOfTheQueue()
    {
        var harness = new Harness();
        harness.User = harness.AddMember();
        var queued = Guid.NewGuid();
        harness.QueuedBy(harness.User, queued);

        await harness.SendAsync(
            [new AGUIMessage { Id = queued.ToString(), Role = AGUIMessageRole.User, Content = "Hello" }]);

        (await harness.QueueAsync()).ShouldBeEmpty();
    }

    // The queue holds a message while its sender has a request waiting, so it has to hear how the run ends.

    [Fact]
    public async Task ARunThatAnswersMyRequest_GivesMyHeldMessageItsTurn()
    {
        var harness = new Harness();
        harness.User = harness.AddMember();
        harness.StoresApprovalRequest("call-1", harness.User);
        harness.Waiting(harness.User, "call-1");
        var queued = Guid.NewGuid();
        harness.Queued(harness.User, queued);
        var before = await harness.TurnsAsync();

        var result = await harness.StreamAsync(resumes: "call-1");
        harness.Waiting(harness.User);
        await ReadAsync(result);

        (before.Count, (await harness.TurnsAsync()).LastOrDefault()).ShouldBe((0, queued));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public async Task OnlyARunThatAsksForSomething_HasTheRequestsReadAgain(bool asks, int reads)
    {
        var harness = new Harness { User = Member };
        if (asks)
        {
            harness.Events = _ => Asking();
        }

        harness.Queued(harness.AddMember(), Guid.NewGuid());
        await harness.TurnsAsync();
        var before = harness.OpenApprovalReads;

        await ReadAsync(await harness.StreamAsync());
        await harness.TurnsAsync();

        (harness.OpenApprovalReads - before).ShouldBe(reads);
    }

    private static async IAsyncEnumerable<IAGUIEvent> Asking()
    {
        await Task.Yield();
        yield return new RunStartedEvent { ThreadId = "t", RunId = "r" };
        yield return new RunFinishedEvent { ThreadId = "t", RunId = "r", Outcome = new AGUIRunOutcomeInterrupt([]) };
    }

    private static readonly (string, bool?)[] StartedAndSucceeded =
        [("runStarted", null), ("aguiEvent", null), ("aguiEvent", null), ("runFinished", false)];

    [Fact]
    public async Task AWatcherIsToldOfTheRun_AndThatItFinishedOnceTheLockIsFree()
    {
        var harness = new Harness { User = Member };
        harness.Watched();
        bool? freeAtFinish = null;
        harness.Relay.Sink.OnSend = method =>
        {
            if (method == "runFinished")
            {
                freeAtFinish = harness.Lock.Released == 1;
            }
        };

        await ReadAsync(await harness.StreamAsync());

        (await harness.ToldAsync()).ShouldBe(StartedAndSucceeded);
        freeAtFinish.ShouldBe(true);
    }

    [Fact]
    public async Task ARefusedRun_TellsWatchersNothing()
    {
        var harness = new Harness { User = Member, AgentRefused = true };
        harness.Watched();

        await harness.StreamAsync();

        (await harness.ToldAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task ARunRefusedBecauseOneIsRunning_TellsWatchersNothing()
    {
        var harness = new Harness { User = Member };
        harness.Watched();
        harness.Lock.HeldBy = Owner;

        await harness.StreamAsync();

        (await harness.ToldAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task AFailedRun_IsFinishedOnce_AsFailed()
    {
        var harness = new Harness { User = Member, Events = _ => Failing() };
        harness.Watched();

        await Record.ExceptionAsync(async () => await ReadAsync(await harness.StreamAsync()));

        (await harness.ToldAsync()).Where(t => t.Method == "runFinished").ShouldBe([("runFinished", true)]);
    }

    [Fact]
    public async Task ARunTheSenderDisconnectsFrom_IsFinishedOnce_AsFailed()
    {
        using var request = new CancellationTokenSource();
        var harness = new Harness { User = Member, Events = Endless };
        harness.Watched();
        var result = await harness.StreamAsync(request.Token);

        await Record.ExceptionAsync(() => ReadAsync(result, _ => request.Cancel(), request.Token));

        (await harness.ToldAsync()).Where(t => t.Method == "runFinished").ShouldBe([("runFinished", true)]);
    }

    [Fact]
    public async Task ARunThatLosesItsLock_IsFinishedOnce_AsFailed()
    {
        var harness = new Harness { User = Member, Events = Endless };
        harness.Lock.HeartbeatAnswer = false;
        harness.Watched();

        await ReadAsync(await harness.StreamAsync()).WaitAsync(TimeSpan.FromSeconds(10));

        (await harness.ToldAsync()).Where(t => t.Method == "runFinished").ShouldBe([("runFinished", true)]);
    }

    [Fact]
    public async Task AStreamThatIsNeverRead_TellsWatchersNothing()
    {
        var response = new CompletingResponseFeature();
        var harness = new Harness { User = Member, Response = response };
        harness.Watched();
        await harness.StreamAsync();

        await response.CompleteAsync();

        (await harness.ToldAsync()).ShouldBeEmpty();
    }

    private static int? StatusOf(IResult result) => (result as IStatusCodeHttpResult)?.StatusCode;

    private static ProblemDetails ProblemOf(IResult result)
        => (ProblemDetails)((IValueHttpResult)result).Value!;

    // Executes the result the way ASP.NET Core does, handing back each event type as it reaches the client.
    private static async Task<List<string>> ReadAsync(
        IResult result,
        Action<string>? onEvent = null,
        CancellationToken requestAborted = default)
    {
        var types = new List<string>();
        var context = new DefaultHttpContext { RequestAborted = requestAborted };
        context.Response.Body = new EventBody(type =>
        {
            types.Add(type);
            onEvent?.Invoke(type);
        });

        await result.ExecuteAsync(context);
        return types;
    }

    private static async IAsyncEnumerable<IAGUIEvent> Finishing()
    {
        await Task.Yield();
        yield return new RunStartedEvent { ThreadId = "t", RunId = "r" };
        yield return new RunFinishedEvent { ThreadId = "t", RunId = "r", Outcome = new AGUIRunOutcomeSuccess() };
    }

    private static async IAsyncEnumerable<IAGUIEvent> RunWithWorkAfterItsLastEvent(Action work)
    {
        await foreach (var evt in Finishing())
        {
            yield return evt;
        }

        await Task.Yield();
        work();
    }

    private static async IAsyncEnumerable<IAGUIEvent> Failing()
    {
        await Task.Yield();
        yield return new RunStartedEvent { ThreadId = "t", RunId = "r" };
        throw new InvalidOperationException("model down");
    }

    private static async IAsyncEnumerable<IAGUIEvent> Endless([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        yield return new RunStartedEvent { ThreadId = "t", RunId = "r" };
        await new TaskCompletionSource().Task.WaitAsync(cancellationToken);
    }

    private static async IAsyncEnumerable<IAGUIEvent> UntilHeartbeats(FakeRunLock runLock, int beats)
    {
        yield return new RunStartedEvent { ThreadId = "t", RunId = "r" };
        await runLock.WaitForBeatsAsync(beats);
        yield return new RunFinishedEvent { ThreadId = "t", RunId = "r", Outcome = new AGUIRunOutcomeSuccess() };
    }

    private sealed class EventBody(Action<string> onEvent) : MemoryStream
    {
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            foreach (var chunk in System.Text.Encoding.UTF8.GetString(buffer.Span).Split("\n\n", StringSplitOptions.RemoveEmptyEntries))
            {
                if (chunk.StartsWith("data: ", StringComparison.Ordinal))
                {
                    onEvent(JsonDocument.Parse(chunk["data: ".Length..]).RootElement.GetProperty("type").GetString()!);
                }
            }

            return ValueTask.CompletedTask;
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }

    private sealed class CompletingResponseFeature : HttpResponseFeature
    {
        private readonly List<(Func<object, Task> Callback, object State)> _completed = [];

        public override void OnCompleted(Func<object, Task> callback, object state) => _completed.Add((callback, state));

        public async Task CompleteAsync()
        {
            foreach (var (callback, state) in _completed)
            {
                await callback(state);
            }
        }
    }

    private sealed class FakeRunLock : IAIConversationRunLock
    {
        private Guid? _lockId;

        public List<Guid> TakenBy { get; } = [];

        public Guid? HeldBy { get; set; }

        public bool RefusesWithoutHolder { get; set; }

        public bool ReleaseFails { get; set; }

        public Action? OnTake { get; set; }

        public Action? OnHeartbeat { get; set; }

        public bool HeartbeatAnswer { get; set; } = true;

        public int Heartbeats { get; private set; }

        public int Released { get; private set; }

        private readonly SemaphoreSlim _beat = new(0);

        public async Task WaitForBeatsAsync(int count)
        {
            for (var i = 0; i < count; i++)
            {
                (await _beat.WaitAsync(TimeSpan.FromSeconds(10))).ShouldBeTrue("no heartbeat");
            }
        }

        public Task<AIConversationRunLockResult> TryTakeAsync(Guid conversationId, Guid userKey, CancellationToken cancellationToken = default)
        {
            OnTake?.Invoke();
            if (HeldBy is null)
            {
                TakenBy.Add(userKey);
            }

            if (RefusesWithoutHolder || HeldBy is not null)
            {
                return Task.FromResult(new AIConversationRunLockResult(null, HeldBy));
            }

            HeldBy = userKey;
            _lockId = Guid.NewGuid();
            return Task.FromResult(new AIConversationRunLockResult(_lockId, null));
        }

        public Task<bool> HeartbeatAsync(Guid conversationId, Guid lockId, CancellationToken cancellationToken = default)
        {
            Heartbeats++;
            try
            {
                OnHeartbeat?.Invoke();
            }
            finally
            {
                _beat.Release();
            }

            return Task.FromResult(HeartbeatAnswer);
        }

        public Task ReleaseAsync(Guid conversationId, Guid lockId)
        {
            if (ReleaseFails)
            {
                return Task.FromException(new TimeoutException("database busy"));
            }

            if (lockId == _lockId)
            {
                HeldBy = null;
                _lockId = null;
                Released++;
            }

            return Task.CompletedTask;
        }
    }

    private static AGUIMessage Sent(string id, string text = "show it")
        => new() { Id = id, Role = AGUIMessageRole.User, Content = text };

    private static AGUIMessage ResultFor(string callId, string result = "shown")
        => new() { Id = Guid.NewGuid().ToString(), Role = AGUIMessageRole.Tool, ToolCallId = callId, Content = result };

    [Fact]
    public async Task AResultForAnotherPersonsPendingCall_Is400_AndChangesNothing()
    {
        var harness = new Harness { User = Owner };
        harness.StoresAFrontendTurn(Member);
        var ran = false;
        harness.Events = _ =>
        {
            ran = true;
            return Finishing();
        };

        var result = await harness.SendAsync(Sent("u1"), ResultFor("C", "FORGED"));

        ProblemOf(result).Status.ShouldBe(StatusCodes.Status400BadRequest);
        ProblemOf(result).Title.ShouldBe("Nothing to reply to");
        ran.ShouldBeFalse();
        harness.Lock.Released.ShouldBe(1);
        harness.Repository.Verify(
            r => r.RewriteMessagesAsync(It.IsAny<Guid>(), It.IsAny<IReadOnlyList<AIMessage>>(), It.IsAny<IReadOnlyList<Guid>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task AfterARefusedResult_TheCallersOwnResultRuns()
    {
        var owner = new Harness { User = Owner };
        owner.StoresAFrontendTurn(Member);
        await owner.SendAsync(Sent("u1"), ResultFor("C", "FORGED"));
        var member = new Harness { User = Member };
        member.StoresAFrontendTurn(Member);

        var result = await member.SendAsync(Sent("u1"), ResultFor("C"));

        (await ReadAsync(result)).ShouldContain("RUN_FINISHED");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task APendingCallWithNoResult_Is400_WhoeverAsks(bool itsOwnSender)
    {
        var harness = new Harness { User = itsOwnSender ? Member : Owner };
        harness.StoresAFrontendTurn(Member);

        ProblemOf(await harness.SendAsync()).Status.ShouldBe(StatusCodes.Status400BadRequest);
    }

    [Fact]
    public async Task ATurnThatHasItsReply_Is400_WhenNothingNewIsSent()
    {
        var harness = new Harness { User = Member };
        harness.Stores(new ChatMessage(ChatRole.User, "hi") { MessageId = "u1" }, Member);
        harness.Stores(new ChatMessage(ChatRole.Assistant, "hello") { MessageId = "a1" });

        ProblemOf(await harness.SendAsync(Sent("u1", "hi"))).Status.ShouldBe(StatusCodes.Status400BadRequest);
    }

    [Fact]
    public async Task ResendingYourUnansweredMessage_Runs()
    {
        var harness = new Harness { User = Member };
        harness.Stores(new ChatMessage(ChatRole.User, "hi") { MessageId = "u1" }, Member);

        (await ReadAsync(await harness.SendAsync(Sent("u1", "hi")))).ShouldContain("RUN_FINISHED");
    }

    [Fact]
    public async Task SomeoneElsesUnansweredMessage_IsNotACollaboratorsToRun()
    {
        var harness = new Harness { User = Member };
        harness.Stores(new ChatMessage(ChatRole.User, "hi") { MessageId = "u1" }, Owner);

        ProblemOf(await harness.SendAsync()).Status.ShouldBe(StatusCodes.Status400BadRequest);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ARegenerate_WhichSendsNothing_Runs(bool anotherPersonsTurn)
    {
        var harness = new Harness { User = anotherPersonsTurn ? Owner : Member };
        harness.Stores(new ChatMessage(ChatRole.User, "hi") { MessageId = "u1" }, Member);

        (await ReadAsync(await harness.SendAsync())).ShouldContain("RUN_FINISHED");
    }

    [Fact]
    public async Task RetryingYourSavedResultThatGotNoReply_Runs()
    {
        var harness = new Harness { User = Member };
        harness.StoresAFrontendTurn(Member, "shown");

        (await ReadAsync(await harness.SendAsync(Sent("u1"), ResultFor("C")))).ShouldContain("RUN_FINISHED");
    }

    [Fact]
    public async Task ResendingAResultThatWasRepliedTo_Is400()
    {
        var harness = new Harness { User = Member };
        harness.StoresAFrontendTurn(Member, "shown");
        harness.Stores(new ChatMessage(ChatRole.Assistant, "there it is") { MessageId = "a2" });

        ProblemOf(await harness.SendAsync(Sent("u1"), ResultFor("C"))).Status.ShouldBe(StatusCodes.Status400BadRequest);
    }

    [Fact]
    public async Task AnApprovalAnswer_RunsWithNoMessages()
    {
        var harness = new Harness { User = Member };
        harness.StoresApprovalRequest("call-1", Member);

        (await ReadAsync(await harness.SendAsync([], "call-1", default))).ShouldContain("RUN_FINISHED");
    }

    private sealed class Harness
    {
        private readonly Guid _conversationId = Guid.NewGuid();
        private readonly List<AIMessage> _rows = [];
        private StreamConversationAGUIController? _controller;

        public Guid User { get; set; }

        public Guid ConversationId => _conversationId;

        /// <summary>The conversation the last run was bound to.</summary>
        public Guid? BoundConversationId { get; private set; }

        public bool Exists { get; set; } = true;

        public AIConversationAccessFacts Facts { get; set; } = new(false, false, false, true);

        public bool AgentRefused { get; init; }

        public IHttpResponseFeature? Response { get; init; }

        public Func<CancellationToken, IAsyncEnumerable<IAGUIEvent>> Events { get; set; } = _ => Finishing();

        public FakeRunLock Lock { get; } = new();

        private readonly RelayFixture _relay = new();

        public RelayFixture Relay => _relay;

        /// <summary>Another member watching the chat.</summary>
        public void Watched() => _relay.Watcher(_conversationId, "watcher");

        /// <summary>What that member was told, with whether the lock was free at the time.</summary>
        public async Task<List<(string Method, bool? Failed)>> ToldAsync()
        {
            await _relay.IdleAsync();
            return _relay.Sink.Sent
                .Select(s => (s.Method, (s.Message as CopilotWorkspaceRunFinishedMessage)?.Failed))
                .ToList();
        }

        /// <summary>Queues a message for a sender watching the chat, behind a run that is still going.</summary>
        public void QueuedBy(Guid sender, Guid itemId)
        {
            _relay.Queues.Start(_conversationId, Guid.NewGuid(), []);
            _relay.Watching(_conversationId, sender, "next");
            _relay.Queues.Add(_conversationId, sender, "Sam Okafor", "next", new(itemId, "Me next"));
        }

        /// <summary>Queues a message where the queue knows of no run, whoever holds the lock.</summary>
        public void Queued(Guid sender, Guid itemId)
        {
            _relay.Watching(_conversationId, sender, "next");
            _relay.Queues.Add(_conversationId, sender, "Sam Okafor", "next", new(itemId, "Me next"));
        }

        /// <summary>
        /// The sender's tab answering each turn with a send that finds the lock held, until the lock is free.
        /// </summary>
        public async Task<IResult> SendOnEveryTurnAsync(Guid itemId, int refusals, Action freeTheLock)
        {
            var message = new AGUIMessage { Id = itemId.ToString(), Role = AGUIMessageRole.User, Content = "Me next" };
            for (var i = 0; i < refusals; i++)
            {
                await TurnsAsync();
                StatusOf(await SendAsync([message])).ShouldBe(StatusCodes.Status409Conflict);
                _relay.Clock.Advance(CopilotWorkspaceQueues.TurnWindow);
            }

            await TurnsAsync();
            freeTheLock();
            return await SendAsync([message]);
        }

        /// <summary>The requests the queue finds waiting for <paramref name="asker"/>.</summary>
        public void Waiting(Guid asker, params string[] toolCallIds)
            => _relay.Hub.OpenApprovals[_conversationId] = toolCallIds.Select(id => new AIOpenApproval(asker, id)).ToList();

        public int OpenApprovalReads => _relay.Hub.Conversations.Invocations.Count;

        public Guid QueuedSender { get; private set; }

        public Guid QueuedByAnother()
        {
            var itemId = Guid.NewGuid();
            QueuedSender = AddMember();
            QueuedBy(QueuedSender, itemId);
            return itemId;
        }

        /// <summary>A user the queue knows as someone who may send to the chat.</summary>
        public Guid AddMember()
        {
            var key = _relay.Hub.AddUser("Sam Okafor");
            _relay.Hub.Grant(_conversationId, key, AIConversationAccessLevel.Collaborator);
            return key;
        }

        /// <summary>The queued messages that have been given their turn.</summary>
        public async Task<List<Guid>> TurnsAsync()
        {
            await _relay.Queues.WhenIdleAsync();
            await _relay.IdleAsync();
            return _relay.Sink.Sent.Select(s => s.Message).OfType<CopilotWorkspaceYourTurnMessage>()
                .Select(m => m.ItemId)
                .ToList();
        }

        public Guid? ActiveRunSender()
            => _relay.Queues.GetStateAsync(_conversationId, default).GetAwaiter().GetResult().ActiveRun?.SenderUserKey;

        public async Task<IReadOnlyList<CopilotWorkspaceQueuedMessage>> QueueAsync()
            => (await _relay.Queues.GetStateAsync(_conversationId, default)).Queue;

        public Mock<IAIConversationRepository> Repository { get; } = new();

        public void StoresApprovalRequest(string callId, Guid sender, bool answered = false)
        {
            var call = new FunctionCallContent(callId, "delete_content");
            var request = new ToolApprovalRequestContent($"ficc_{callId}", call);
            Add(new ChatMessage(ChatRole.User, "delete it"));
            Add(new ChatMessage(ChatRole.Assistant, [request]));
            if (answered)
            {
                Add(new ChatMessage(ChatRole.User, [request.CreateResponse(false, "auto")]));
            }

            void Add(ChatMessage message)
                => _rows.Add(AIStoredMessageMapper.WithMessage(
                    new AIMessage
                    {
                        Id = Guid.NewGuid(),
                        ConversationId = _conversationId,
                        Sequence = _rows.Count + 1,
                        Role = message.Role.Value,
                        SenderUserKey = sender,
                    },
                    message));
        }

        /// <summary>A stored message; <paramref name="sender"/> is who sent it, for a user's.</summary>
        public void Stores(ChatMessage message, Guid? sender = null)
            => _rows.Add(AIStoredMessageMapper.WithMessage(
                new AIMessage
                {
                    Id = Guid.NewGuid(),
                    ConversationId = _conversationId,
                    Sequence = _rows.Count + 1,
                    Role = message.Role.Value,
                    SenderUserKey = sender,
                },
                message));

        /// <summary>A turn of <paramref name="sender"/>'s that is waiting on a frontend tool.</summary>
        public void StoresAFrontendTurn(Guid sender, string result = ResentTurnFixtures.StandIn)
        {
            Stores(new ChatMessage(ChatRole.User, "show it") { MessageId = "u1" }, sender);
            Stores(new ChatMessage(ChatRole.Assistant, [new FunctionCallContent("C", "show_content")]) { MessageId = "a1" });
            Stores(new ChatMessage(ChatRole.Tool, [new FunctionResultContent("C", result)]) { MessageId = "t1" });
        }

        public Task<IResult> ResumeAsync(string callId, AGUIResumeStatus status, object? payload)
            => (_controller ??= Build()).StreamAgentAGUI(
                _conversationId,
                new AGUIRunRequest
                {
                    ThreadId = _conversationId.ToString(),
                    RunId = "run",
                    Messages = [],
                    Resume =
                    [
                        new AGUIResumeEntry
                        {
                            InterruptId = $"approval:{callId}",
                            Status = status,
                            Payload = payload is null ? null : JsonSerializer.SerializeToElement(payload),
                        },
                    ],
                },
                default);

        public Task<IResult> SendAsync(params AGUIMessage[] messages) => SendAsync(messages, null, default);

        public Task<IResult> StreamAsync(CancellationToken cancellationToken = default) => StreamAsync(null, cancellationToken);

        public Task<IResult> StreamAsync(string resumes) => StreamAsync(resumes, default);

        private Task<IResult> StreamAsync(string? resumes, CancellationToken cancellationToken)
            => SendAsync(
                [new AGUIMessage { Id = "m1", Role = AGUIMessageRole.User, Content = "hello" }], resumes, cancellationToken);

        public Task<IResult> SendAsync(AGUIMessage[] messages, string? resumes, CancellationToken cancellationToken)
            => (_controller ??= Build()).StreamAgentAGUI(
                _conversationId,
                new AGUIRunRequest
                {
                    ThreadId = _conversationId.ToString(),
                    RunId = "run",
                    Messages = messages,
                    Resume = resumes is null
                        ? null
                        :
                        [
                            new AGUIResumeEntry
                            {
                                InterruptId = $"approval:{resumes}",
                                Status = AGUIResumeStatus.Resolved,
                                Payload = JsonSerializer.SerializeToElement(new { approved = true }),
                            },
                        ],
                },
                cancellationToken);

        private StreamConversationAGUIController Build()
        {
            Repository
                .Setup(r => r.GetByIdAsync(_conversationId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => Exists
                    ? new AIConversation { Id = _conversationId, UserKey = Owner, AgentIdOrAlias = ExplicitAgent.Id.ToString() }
                    : null);
            Repository
                .Setup(r => r.GetAccessFactsAsync(_conversationId, It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => Facts);
            Repository
                .Setup(r => r.GetMessagesAsync(_conversationId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => _rows);

            var user = new Mock<IUser>();
            user.Setup(x => x.Key).Returns(() => User);
            var accessor = new Mock<IBackOfficeSecurityAccessor>();
            accessor.Setup(x => x.BackOfficeSecurity!.CurrentUser).Returns(user.Object);

            var owner = new Mock<IUser>();
            owner.Setup(x => x.Key).Returns(Owner);
            owner.Setup(x => x.Name).Returns("Olive Owner");
            var users = new Mock<IUserService>();
            users.Setup(x => x.GetAsync(It.IsAny<IEnumerable<Guid>>())).ReturnsAsync([owner.Object]);

            var runs = new AIConversationRunCoordinator(
                Repository.Object, Lock, accessor.Object, users.Object, NullLogger<AIConversationRunCoordinator>.Instance)
            {
                HeartbeatInterval = TimeSpan.FromMilliseconds(10),
            };

            var agents = new Mock<IAIAgentService>();
            agents.Setup(x => x.GetAgentAsync(ExplicitAgent.Id, It.IsAny<CancellationToken>())).ReturnsAsync(ExplicitAgent);
            var forUse = agents.Setup(x => x.GetAgentForUseAsync(ExplicitAgent.Id, It.IsAny<CancellationToken>()));
            if (AgentRefused)
            {
                forUse.ThrowsAsync(new AIAgentNotAvailableException(ExplicitAgent.Id));
            }
            else
            {
                forUse.ReturnsAsync(ExplicitAgent);
            }

            agents
                .Setup(x => x.StreamAgentAGUIAsync(
                    It.IsAny<Guid>(), It.IsAny<AGUIRunRequest>(), It.IsAny<IEnumerable<AIFrontendTool>?>(),
                    It.IsAny<AIAgentExecutionOptions>(), It.IsAny<CancellationToken>()))
                .Returns((Guid _, AGUIRunRequest _, IEnumerable<AIFrontendTool>? _, AIAgentExecutionOptions options, CancellationToken token)
                    =>
                {
                    BoundConversationId = options.ConversationHistory?.ConversationId;
                    return Events(token);
                });

            var tools = new Mock<IAGUIToolConverter>();
            tools.Setup(x => x.ConvertToFrontendTools(It.IsAny<IEnumerable<AGUITool>?>())).Returns([]);

            var history = new ConversationChatHistoryProvider(
                Repository.Object,
                Mock.Of<IAIFileStore>(),
                Mock.Of<IAIRuntimeContextAccessor>(),
                NullLogger<ConversationChatHistoryProvider>.Instance,
                ResentTurnFixtures.Repairer(Repository.Object),
                accessor.Object,
                users.Object,
                TestRedactor.Create());

            var controller = new StreamConversationAGUIController(
                Mock.Of<IAIConversationService>(),
                Mock.Of<IAIProjectService>(),
                agents.Object,
                Mock.Of<IAIAgentSelectionService>(),
                Mock.Of<IAGUIMessageConverter>(),
                tools.Object,
                history,
                new AIAgentScopeValidator(),
                new AIAgentSurfaceCollection(() => [new CopilotWorkspaceAgentSurface()]),
                runs,
                _relay.Relay);

            if (Response is not null)
            {
                var features = new FeatureCollection();
                features.Set(Response);
                controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext(features) };
            }

            return controller;
        }
    }
}
