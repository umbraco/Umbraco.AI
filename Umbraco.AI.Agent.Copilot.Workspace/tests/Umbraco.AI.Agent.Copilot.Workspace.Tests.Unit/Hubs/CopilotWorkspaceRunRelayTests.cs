using System.Runtime.CompilerServices;
using System.Text.Json;

using Microsoft.Extensions.AI;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.AGUI.Events;
using Umbraco.AI.AGUI.Events.Lifecycle;
using Umbraco.AI.AGUI.Events.Messages;
using Umbraco.AI.AGUI.Events.Special;
using Umbraco.AI.AGUI.Events.Tools;
using Umbraco.AI.AGUI.Models;
using Umbraco.AI.AGUI.Streaming;
using Umbraco.Cms.Core;

using Xunit;

using Level = Umbraco.AI.Agent.Conversations.Core.Access.AIConversationAccessLevel;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Hubs;

public class CopilotWorkspaceRunRelayTests
{
    private const string Secret = "I am allergic to nuts";
    private const string Shared = "Releases go out on Tuesdays";

    private readonly RelayFixture _f = new();
    private readonly Guid _chat = Guid.NewGuid();
    private readonly Guid _sender;

    public CopilotWorkspaceRunRelayTests()
    {
        _sender = _f.Watcher(_chat, "sender-tab", name: "Sam Okafor");
        _f.Memories
            .Setup(x => x.GetMemoryAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Attempt<AIMemory?, AIMemoryOperationStatus>.Fail(AIMemoryOperationStatus.NotFound));
    }

    private static RunStartedEvent Started() => new() { ThreadId = "t", RunId = "r" };

    private static TextMessageChunkEvent Chunk(string delta)
        => new() { MessageId = "m", Role = AGUITextMessageRole.Assistant, Delta = delta };

    private static RunFinishedEvent Finished()
        => new() { ThreadId = "t", RunId = "r", Outcome = new AGUIRunOutcomeSuccess() };

    private static ToolCallChunkEvent Call(string tool, string args = "{}", string id = "call-1")
        => new() { ToolCallId = id, ToolCallName = tool, Delta = args };

    private static ToolCallResultEvent Result(object result, string id = "call-1")
        => new() { MessageId = "r1", ToolCallId = id, Content = JsonSerializer.Serialize(result) };

    private static object Saved(string status, string text, string spaceType, Guid spaceKey)
        => new { status, memory = new { id = Guid.NewGuid(), text, spaceType, spaceKey } };

    private static async IAsyncEnumerable<IAGUIEvent> Stream(params IAGUIEvent[] events)
    {
        foreach (var evt in events)
        {
            await Task.Yield();
            yield return evt;
        }
    }

    private IAsyncEnumerable<IAGUIEvent> Relay(IAsyncEnumerable<IAGUIEvent> events)
        => _f.Relay.RelayAsync(_f.Relay.BeginRun(_chat, _sender, []), events);

    private async Task<List<IAGUIEvent>> RunAsync(params IAGUIEvent[] events)
    {
        var seen = new List<IAGUIEvent>();
        await foreach (var evt in Relay(Stream(events)))
        {
            seen.Add(evt);
        }

        await _f.IdleAsync();
        return seen;
    }

    private List<CopilotWorkspaceAGUIEventMessage> EventsTo(string connectionId)
        => _f.Sink.To(connectionId).OfType<CopilotWorkspaceAGUIEventMessage>().ToList();

    // Everything a connection was sent, as the text a client would receive.
    private string WireTo(string connectionId)
        => string.Join("\n", _f.Sink.To(connectionId).Select(m => JsonSerializer.Serialize(m, m.GetType())));

    private static string Sse(IAGUIEvent evt) => new AGUIEventSerializer().Serialize(evt)["data: ".Length..].Trim();

    [Fact]
    public async Task EventsReachAWatcherInOrder_BetweenStartAndFinish()
    {
        _f.Watcher(_chat, "other");

        await RunAsync(Started(), Chunk("a"), Chunk("b"), Finished());

        var sent = _f.Sink.To("other");
        sent.First().ShouldBeOfType<CopilotWorkspaceRunStartedMessage>().SenderName.ShouldBe("Sam Okafor");
        sent.Last().ShouldBeOfType<CopilotWorkspaceRunFinishedMessage>().Failed.ShouldBeFalse();
        EventsTo("other").Select(e => e.Seq).ShouldBe([1, 2, 3, 4]);
        EventsTo("other").Select(e => e.Event.GetProperty("type").GetString())
            .ShouldBe(["RUN_STARTED", "TEXT_MESSAGE_CHUNK", "TEXT_MESSAGE_CHUNK", "RUN_FINISHED"]);
    }

    private static readonly CopilotWorkspaceSentMessage Sent = new("u1", "hello", ["notes.pdf"]);

    // The sender's message is known from the first piece of the answer.
    private IAsyncEnumerable<IAGUIEvent> RelayWithMessage(bool answered, params IAGUIEvent[] events)
    {
        var output = false;

        async IAsyncEnumerable<IAGUIEvent> Answer()
        {
            await foreach (var evt in Stream(events))
            {
                output |= answered && evt is TextMessageChunkEvent;
                yield return evt;
            }
        }

        return _f.Relay.RelayAsync(
            _f.Relay.BeginRun(_chat, _sender, []), Answer(), sentMessages: () => output ? [Sent] : null);
    }

    [Fact]
    public async Task TheSendersMessageReachesAWatcher_OnceWithTheFirstOfTheAnswer()
    {
        _f.Watcher(_chat, "other");

        await foreach (var _ in RelayWithMessage(true, Started(), Chunk("a"), Chunk("b"), Finished()))
        {
        }

        await _f.IdleAsync();

        var sent = _f.Sink.To("other");
        sent.Select(m => m.GetType()).ShouldBe(
        [
            typeof(CopilotWorkspaceRunStartedMessage),
            typeof(CopilotWorkspaceAGUIEventMessage),
            typeof(CopilotWorkspaceUserMessage),
            typeof(CopilotWorkspaceAGUIEventMessage),
            typeof(CopilotWorkspaceAGUIEventMessage),
            typeof(CopilotWorkspaceAGUIEventMessage),
            typeof(CopilotWorkspaceRunFinishedMessage),
        ]);
        var message = sent.OfType<CopilotWorkspaceUserMessage>().Single();
        (message.MessageId, message.Text, message.SenderUserKey, message.SenderName)
            .ShouldBe(("u1", "hello", _sender, "Sam Okafor"));
        message.AttachmentNames.ShouldBe(["notes.pdf"]);
    }

    [Fact]
    public async Task TheSendersMessageIsNotSent_WhenTheModelNeverAnswers()
    {
        _f.Watcher(_chat, "other");

        await foreach (var _ in RelayWithMessage(false, Started(), Finished()))
        {
        }

        await _f.IdleAsync();

        _f.Sink.To("other").OfType<CopilotWorkspaceUserMessage>().ShouldBeEmpty();
    }

    [Fact]
    public async Task ATabThatWatchesMidRun_IsGivenTheSendersMessage()
    {
        CopilotWorkspaceWatchState? state = null;

        await foreach (var evt in RelayWithMessage(true, Started(), Chunk("a"), Finished()))
        {
            if (evt is TextMessageChunkEvent)
            {
                state = await _f.Queues.GetStateAsync(_chat, CancellationToken.None);
            }
        }

        state!.ActiveRun!.Messages.ShouldBe([Sent]);
    }

    [Fact]
    public void NothingIsReadFromARun_UntilTheModelHasAnswered()
    {
        var recorder = new AIRunRecorder();
        recorder.Start(new AIRecordedRun(
            new Moq.Mock<Microsoft.Agents.AI.AIAgent>().Object,
            null,
            _chat,
            _sender,
            null,
            [new ChatMessage(ChatRole.User, "hello") { MessageId = "u1" }]));

        var before = CopilotWorkspaceSentMessages.Of(recorder);
        recorder.Add(new ChatResponseUpdate(ChatRole.Assistant, "hi"));

        before.ShouldBeNull();
        CopilotWorkspaceSentMessages.Of(recorder).ShouldHaveSingleItem().Text.ShouldBe("hello");
    }

    [Fact]
    public void OnlyMessagesThePersonWroteAreSent_WithTheNamesOfTheirFiles()
    {
        var withFile = new ChatMessage(ChatRole.User, [new TextContent("look"), new DataContent(new byte[] { 1 }, "text/plain") { Name = "a.txt" }])
        {
            MessageId = "u1",
        };
        var approval = new ChatMessage(ChatRole.User, []) { MessageId = "u2" };
        var toolResult = new ChatMessage(ChatRole.Tool, [new FunctionResultContent("c", "secret")]) { MessageId = "t1" };

        var sent = CopilotWorkspaceSentMessages.From([withFile, approval, toolResult]).ShouldHaveSingleItem();

        (sent.MessageId, sent.Text).ShouldBe(("u1", "look"));
        sent.AttachmentNames.ShouldBe(["a.txt"]);
    }

    [Fact]
    public async Task EveryMessageOfARunCarriesOneRunId()
    {
        _f.Watcher(_chat, "other");

        await RunAsync(Started(), Finished());

        var runId = _f.Sink.To("other").OfType<CopilotWorkspaceRunStartedMessage>().Single().RunId;
        EventsTo("other").ShouldAllBe(e => e.RunId == runId && e.Event.GetProperty("runId").GetString() == runId);
    }

    [Fact]
    public async Task TheEventHasTheShapeTheSseStreamUses()
    {
        _f.Watcher(_chat, "other");
        var chunk = Chunk("hello");

        await RunAsync(chunk);

        EventsTo("other").Single().Event.GetRawText().ShouldBe(Sse(chunk));
    }

    [Fact]
    public async Task TheSendersStreamIsUnchanged()
    {
        _f.Watcher(_chat, "other");
        IAGUIEvent[] events = [Started(), Call(AIMemoryTools.RememberName, "{\"text\":\"x\"}"), Result("secret"), Finished()];
        var before = events.Select(Sse).ToList();

        var seen = await RunAsync(events);

        seen.Count.ShouldBe(events.Length);
        seen.Zip(events).ShouldAllBe(pair => ReferenceEquals(pair.First, pair.Second));
        seen.Select(Sse).ShouldBe(before);
    }

    [Fact]
    public async Task TheSendersOtherTabsGetTheRun()
    {
        await RunAsync(Started(), Finished());

        _f.Sink.Sent.Select(sent => sent.ConnectionId).Distinct().ShouldBe(["sender-tab"]);
    }

    [Fact]
    public async Task AViewerAndSomeoneElsewhereGetNothing()
    {
        _f.Watcher(_chat, "viewer", Level.Viewer);
        _f.Watcher(Guid.NewGuid(), "elsewhere");

        await RunAsync(Started(), Finished());

        _f.Sink.Sent.Select(sent => sent.ConnectionId).Distinct().ShouldBe(["sender-tab"]);
        _f.Connections.GetWatchers(_chat).Values.SelectMany(v => v).ShouldBe(["sender-tab"]);
    }

    [Fact]
    public async Task AFailingSendDoesNotStopTheRunOrTheOtherWatchers()
    {
        _f.Watcher(_chat, "broken");
        _f.Watcher(_chat, "other");
        _f.Sink.Failing.Add("broken");

        var seen = await RunAsync(Started(), Chunk("a"), Finished());

        seen.Count.ShouldBe(3);
        EventsTo("other").Count.ShouldBe(3);
    }

    [Fact]
    public async Task AStalledWatcherDelaysNeitherTheSenderNorTheOtherWatchers()
    {
        _f.Watcher(_chat, "stalled");
        _f.Watcher(_chat, "other");
        var release = new TaskCompletionSource();
        _f.Sink.Stalled["stalled"] = release;
        var seen = 0;

        await Task.Run(async () =>
        {
            await foreach (var _ in Relay(Stream(Chunk("a"), Chunk("b"), Finished())))
            {
                seen++;
            }
        }).WaitAsync(TimeSpan.FromSeconds(10));

        seen.ShouldBe(3);
        SpinWait.SpinUntil(() => _f.Sink.To("other").Count == 5, TimeSpan.FromSeconds(10)).ShouldBeTrue();
        release.SetResult();
        await _f.IdleAsync();
        EventsTo("stalled").Select(e => e.Seq).ShouldBe([1, 2, 3]);
    }

    [Fact]
    public async Task AFullQueueDropsEvents_ButNeverRunFinished()
    {
        _f.Watcher(_chat, "stalled");
        var release = new TaskCompletionSource();
        _f.Sink.Stalled["stalled"] = release;
        var events = Enumerable.Range(0, CopilotWorkspaceHubOutbox.MaxItems + 50).Select(_ => (IAGUIEvent)Chunk("a")).ToArray();

        await foreach (var _ in Relay(Stream(events)))
        {
        }

        release.SetResult();
        await _f.IdleAsync();

        EventsTo("stalled").Count.ShouldBeLessThan(events.Length);
        _f.Sink.To("stalled").Last().ShouldBeOfType<CopilotWorkspaceRunFinishedMessage>();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ARunThatEndsInAnErrorOrEarly_IsFinishedAsFailed(bool error)
    {
        _f.Watcher(_chat, "other");

        if (error)
        {
            await RunAsync(Started(), new RunErrorEvent { Message = "boom" });
        }
        else
        {
            await foreach (var _ in Relay(Stream(Started(), Chunk("a"))))
            {
                break;
            }

            await _f.IdleAsync();
        }

        _f.Sink.To("other").OfType<CopilotWorkspaceRunFinishedMessage>().Single().Failed.ShouldBeTrue();
    }

    [Fact]
    public async Task AnErrorReachesAWatcherWithoutItsDetail()
    {
        _f.Watcher(_chat, "other");

        await RunAsync(
            Chunk("\n\n[Provider error key_123: host db01 refused]\n\n"),
            new RunErrorEvent { Message = "host db01 refused", Code = "GuardrailBlocked", RawEvent = "db01" });

        WireTo("other").ShouldNotContain("db01");
        WireTo("other").ShouldNotContain("GuardrailBlocked");
    }

    [Fact]
    public async Task ApprovalInterruptsAreNotRelayed()
    {
        _f.Watcher(_chat, "other");
        var finished = new RunFinishedEvent
        {
            ThreadId = "t",
            RunId = "r",
            Outcome = new AGUIRunOutcomeInterrupt(
            [
                new AGUIInterruptInfo { Id = "approval:call-1", Reason = "human_approval", ToolCallId = "call-1" },
            ]),
            Result = "approval:call-1",
        };

        await RunAsync(finished);

        WireTo("other").ShouldNotContain("approval:");
        EventsTo("other").Last().Event.GetProperty("outcome").GetProperty("type").GetString().ShouldBe("success");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ARemovedMemberGetsNothingMore_OnceTheChangeIsPublished(bool queued)
    {
        var other = _f.Watcher(_chat, "other");
        var release = new TaskCompletionSource();
        if (queued)
        {
            _f.Sink.Stalled["other"] = release;
        }

        await foreach (var evt in Relay(Stream(Chunk("before"), Chunk("after"))))
        {
            if (((TextMessageChunkEvent)evt).Delta == "before" && !queued)
            {
                await _f.IdleAsync();
                Remove(other);
            }
        }

        // Queued while still a member: the send is under way, everything behind it is checked when its turn comes.
        if (queued)
        {
            SpinWait.SpinUntil(() => _f.Hub.Access.Invocations.Count > 0, TimeSpan.FromSeconds(10)).ShouldBeTrue();
            Remove(other);
            release.SetResult();
        }

        await _f.IdleAsync();

        WireTo("other").ShouldNotContain("after");
        _f.Sink.To("other").OfType<CopilotWorkspaceRunFinishedMessage>().ShouldBeEmpty();
        _f.Connections.GetWatchers(_chat).ContainsKey(other).ShouldBeFalse();

        void Remove(Guid user)
        {
            _f.Hub.Grant(_chat, user, Level.None);
            _f.Members.Invalidate();
        }
    }

    [Fact]
    public async Task ADowngradeThatPublishesNothing_TakesEffectWithinASecond()
    {
        var other = _f.Watcher(_chat, "other");
        await RunAsync(Chunk("before"));
        _f.Hub.Grant(_chat, other, Level.Viewer);
        _f.Clock.Advance(CopilotWorkspaceHubMembers.Lifetime);

        await RunAsync(Chunk("after"));

        WireTo("other").ShouldContain("before");
        WireTo("other").ShouldNotContain("after");
    }

    [Fact]
    public async Task AccessIsNotReadForEveryEvent()
    {
        _f.Connections.Unwatch("sender-tab", _chat);
        _f.Watcher(_chat, "other");

        await RunAsync(Enumerable.Range(0, 100).Select(_ => (IAGUIEvent)Chunk("a")).ToArray());

        _f.Hub.Access.Invocations.Count.ShouldBe(1);
    }

    [Theory]
    [InlineData(AIMemoryTools.RememberName)]
    [InlineData(AIMemoryTools.ForgetName)]
    public async Task AMemoryCallsArgumentsAreNeverRelayed_InOnePieceOrMany(string tool)
    {
        _f.Watcher(_chat, "other");

        await RunAsync(
            Call(tool, $"{{\"text\":\"{Secret}\"}}"),
            new ToolCallStartEvent { ToolCallId = "call-2", ToolCallName = tool },
            new ToolCallArgsEvent { ToolCallId = "call-2", Delta = Secret },
            new ToolCallEndEvent { ToolCallId = "call-2" });

        WireTo("other").ShouldNotContain("allergic");
        EventsTo("other").Count.ShouldBe(3);
    }

    [Fact]
    public async Task APersonalMemoryResultShowsOnlyToWhoItIsAbout()
    {
        _f.Watcher(_chat, "other");
        var subject = _f.Watcher(_chat, "subject");

        await RunAsync(Call(AIMemoryTools.RememberName), Result(Saved("saved", Secret, "user", subject)));

        WireTo("other").ShouldNotContain("allergic");
        WireTo("other").ShouldContain("private");
        WireTo("subject").ShouldContain("allergic");
    }

    [Fact]
    public async Task ASendersAboutYouResultIsHiddenFromOthers_AndASharedOneShows()
    {
        _f.Watcher(_chat, "other");

        await RunAsync(
            Call(AIMemoryTools.RememberName),
            Result(Saved("saved", Secret, "user", _sender)),
            Call(AIMemoryTools.RememberName, id: "call-2"),
            Result(Saved("saved", Shared, "conversation", _chat), "call-2"));

        WireTo("other").ShouldNotContain("allergic");
        WireTo("other").ShouldContain("Tuesdays");
    }

    [Fact]
    public async Task AHeldMemoryShowsOnlyToSomeoneTheMemoryServiceGivesItTo()
    {
        var trusted = _f.Watcher(_chat, "trusted");
        _f.Watcher(_chat, "other");
        _f.Memories
            .Setup(x => x.GetMemoryAsync(It.IsAny<Guid>(), trusted, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Attempt<AIMemory?, AIMemoryOperationStatus>.Succeed(
                AIMemoryOperationStatus.Success,
                new AIMemory { SpaceType = "conversation", Text = Shared, Status = AIMemoryStatus.Held }));

        await RunAsync(Call(AIMemoryTools.RememberName), Result(Saved("held", Shared, "conversation", _chat)));

        WireTo("trusted").ShouldContain("Tuesdays");
        WireTo("other").ShouldNotContain("Tuesdays");
        WireTo("other").ShouldContain("held");
    }

    [Theory]
    // An id nothing introduced.
    [InlineData(null, null)]
    // A repeated id, whichever tool used it first.
    [InlineData(AIMemoryTools.RememberName, "search")]
    [InlineData("search", AIMemoryTools.RememberName)]
    public async Task AnUnknownOrRepeatedCallIdOpensNothing(string? first, string? second)
    {
        _f.Watcher(_chat, "other");
        var events = new List<IAGUIEvent>();
        foreach (var tool in new[] { first, second }.OfType<string>())
        {
            events.Add(new ToolCallStartEvent { ToolCallId = "call-1", ToolCallName = tool });
        }

        events.Add(new ToolCallArgsEvent { ToolCallId = "call-1", Delta = Secret });
        events.Add(new ToolCallChunkEvent { ToolCallId = "call-1", Delta = Secret });
        events.Add(Result(Secret));

        await RunAsync([.. events]);

        WireTo("other").ShouldNotContain("allergic");
    }

    [Fact]
    public async Task AFrontendCallAndAnOrdinaryResultShowToAWatcher()
    {
        _f.Watcher(_chat, "other");

        await RunAsync(Call("show_content", "{\"key\":\"abc\"}"), Result(new { title = "Home" }));

        WireTo("other").ShouldContain("abc");
        WireTo("other").ShouldContain("Home");
    }

    private static RunFinishedEvent Paused(params AGUIInterruptInfo[] interrupts)
        => new() { ThreadId = "t", RunId = "r", Outcome = new AGUIRunOutcomeInterrupt(interrupts) };

    private static AGUIInterruptInfo Approval(string callId) => new()
    {
        Id = $"approval:{callId}",
        Reason = "human_approval",
        ToolCallId = callId,
        Message = "Delete Home?",
        Metadata = new Dictionary<string, object?> { ["args"] = Secret, ["title"] = "Delete" },
        ResponseSchema = JsonSerializer.SerializeToElement(new { approved = true }),
    };

    [Fact]
    public async Task EachPendingApprovalSaysWhoItWaitsFor_BeforeTheRunEnds()
    {
        _f.Watcher(_chat, "other");

        await RunAsync(Paused(Approval("call-1"), Approval("call-2")));

        var events = EventsTo("other");
        events.Select(e => e.Seq).ShouldBe([1, 2, 3]);
        events.Select(e => e.Event.GetProperty("type").GetString()).ShouldBe(["CUSTOM", "CUSTOM", "RUN_FINISHED"]);
        events[1].Event.GetProperty("name").GetString().ShouldBe("approval_waiting");
        var value = events[1].Event.GetProperty("value");
        value.EnumerateObject().Select(p => p.Name).ShouldBe(["toolCallId", "userKey", "userName"]);
        (value.GetProperty("toolCallId").GetString(), value.GetProperty("userKey").GetGuid(),
            value.GetProperty("userName").GetString()).ShouldBe(("call-2", _sender, "Sam Okafor"));
    }

    [Fact]
    public async Task NothingThatWouldAnswerAnApprovalIsRelayed()
    {
        _f.Watcher(_chat, "other");

        await RunAsync(Paused(Approval("call-1")));

        var wire = WireTo("other");
        wire.ShouldNotContain("approval:");
        wire.ShouldNotContain("approved");
        wire.ShouldNotContain("Delete");
        wire.ShouldNotContain("allergic");
    }

    [Fact]
    public async Task AFrontendToolPauseIsNotAnApproval()
    {
        _f.Watcher(_chat, "other");

        await RunAsync(Paused(new AGUIInterruptInfo { Id = "call-1", Reason = "tool_call", ToolCallId = "call-1" }));

        WireTo("other").ShouldNotContain("approval_waiting");
        EventsTo("other").Count.ShouldBe(1);
    }

    private void AccessFails(Guid user, int times)
    {
        var left = times;
        _f.Hub.Access
            .Setup(a => a.GetConversationAccessAsync(_chat, user, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => left-- > 0 ? throw new TimeoutException("database busy") : Level.Collaborator);
    }

    [Fact]
    public async Task WhileAccessCannotBeDecided_NothingIsSent_AndTheyKeepWatching()
    {
        var other = _f.Watcher(_chat, "other");
        AccessFails(other, int.MaxValue);

        await RunAsync(Chunk("a"));

        _f.Sink.To("other").ShouldBeEmpty();
        _f.Connections.GetWatchers(_chat).ContainsKey(other).ShouldBeTrue();
    }

    [Fact]
    public async Task WhileAccessKeepsChanging_NothingIsSent_AndTheyKeepWatching()
    {
        var other = _f.Watcher(_chat, "other");
        _f.Hub.Access
            .Setup(x => x.GetConversationAccessAsync(_chat, other, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                _f.Members.Invalidate();
                return Level.Collaborator;
            });

        await RunAsync(Chunk("a"));

        _f.Sink.To("other").ShouldBeEmpty();
        _f.Connections.GetWatchers(_chat).ContainsKey(other).ShouldBeTrue();
    }

    [Fact]
    public async Task RunFinishedIsTriedAgain_WhenAccessCouldNotBeRead()
    {
        var other = _f.Watcher(_chat, "other");
        // Fails for runStarted's four tries and runFinished's first one.
        AccessFails(other, 5);

        await RunAsync();

        _f.Sink.To("other").ShouldHaveSingleItem().ShouldBeOfType<CopilotWorkspaceRunFinishedMessage>();
    }

    [Fact]
    public async Task ASenderNameThatCannotBeReadCostsNobodyRunStarted()
    {
        _f.Connections.Unwatch("sender-tab", _chat);
        _f.Watcher(_chat, "other");
        var senderReads = 0;
        var sender = _f.Hub.User(_sender);
        _f.Hub.Users
            .Setup(s => s.GetAsync(_sender))
            .ReturnsAsync(() => senderReads++ == 0 ? throw new TimeoutException("database busy") : sender);

        await RunAsync();

        _f.Sink.To("other").OfType<CopilotWorkspaceRunStartedMessage>().Single().SenderName.ShouldBeEmpty();
    }

    // An agent pick whose value can't be read, so filtering it throws.
    private static CustomEvent Unreadable() => new() { Name = "agent_selected", Value = new Throwing() };

    private sealed class Throwing
    {
        public string AgentName => throw new InvalidOperationException("boom");
    }

    [Fact]
    public async Task AnEventThatCannotBeFilteredLeavesAGap()
    {
        _f.Watcher(_chat, "other");

        var seen = await RunAsync(Chunk("a"), Unreadable(), Chunk("b"));

        seen.Count.ShouldBe(3);
        EventsTo("other").Select(e => e.Seq).ShouldBe([1, 3]);
    }

    [Fact]
    public async Task ASteadyFaultIsLoggedOncePerRun()
    {
        await RunAsync(Unreadable(), Unreadable(), Unreadable());

        _f.RelayLog.Warnings.ShouldBe(1);
    }

    [Fact]
    public async Task HeldBackEventsLeaveNoGapInSeq()
    {
        _f.Watcher(_chat, "other");

        await RunAsync(Chunk("a"), new StepStartedEvent { StepName = "s" }, Chunk("b"));

        EventsTo("other").Select(e => e.Seq).ShouldBe([1, 2]);
    }
}
