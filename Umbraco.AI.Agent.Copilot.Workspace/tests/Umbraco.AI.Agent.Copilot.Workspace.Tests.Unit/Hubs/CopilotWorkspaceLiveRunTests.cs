using System.Text.Json;

using Shouldly;

using Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;
using Umbraco.AI.Agent.Core.AGUI;
using Umbraco.AI.AGUI.Events;
using Umbraco.AI.AGUI.Events.Activity;
using Umbraco.AI.AGUI.Events.Lifecycle;
using Umbraco.AI.AGUI.Events.Messages;
using Umbraco.AI.AGUI.Events.Special;
using Umbraco.AI.AGUI.Events.State;
using Umbraco.AI.AGUI.Events.Tools;
using Umbraco.AI.AGUI.Models;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Hubs;

// The allowlist of what other members may get, over every AG-UI event type there is.
public class CopilotWorkspaceLiveRunTests
{
    private static readonly JsonElement Json = JsonSerializer.SerializeToElement(new { a = 1 });

    private static readonly Dictionary<Type, (IAGUIEvent Event, bool Relayed)> Events = new (IAGUIEvent Event, bool Relayed)[]
    {
        (new RunStartedEvent { ThreadId = "t", RunId = "r" }, true),
        (new RunFinishedEvent { ThreadId = "t", RunId = "r", Outcome = new AGUIRunOutcomeSuccess() }, true),
        (new RunErrorEvent { Message = "m" }, true),
        (new StepStartedEvent { StepName = "s" }, false),
        (new StepFinishedEvent { StepName = "s" }, false),
        (new TextMessageStartEvent { MessageId = "m", Role = AGUITextMessageRole.Assistant }, true),
        // Their message isn't known to a run that has seen only this event.
        (new TextMessageContentEvent { MessageId = "m", Delta = "d" }, false),
        (new TextMessageEndEvent { MessageId = "m" }, false),
        (new TextMessageChunkEvent { MessageId = "m", Role = AGUITextMessageRole.Assistant, Delta = "d" }, true),
        (new ToolCallStartEvent { ToolCallId = "c", ToolCallName = "search" }, true),
        // Its call isn't known to a run that has seen only this event.
        (new ToolCallArgsEvent { ToolCallId = "c", Delta = "d" }, false),
        (new ToolCallEndEvent { ToolCallId = "c" }, true),
        (new ToolCallChunkEvent { ToolCallId = "c", ToolCallName = "search" }, true),
        (new ToolCallResultEvent { MessageId = "m", ToolCallId = "c", Content = "1" }, true),
        (new StateSnapshotEvent { Snapshot = Json }, false),
        (new StateDeltaEvent { Delta = [Json] }, false),
        (new MessagesSnapshotEvent { Messages = [] }, false),
        (new ActivitySnapshotEvent { MessageId = "m", ActivityType = "a", Content = Json }, false),
        (new ActivityDeltaEvent { MessageId = "m", ActivityType = "a", Patch = [Json] }, false),
        (new CustomEvent { Name = "something_new", Value = Json }, false),
        (new RawEvent { Event = Json }, false),
    }.ToDictionary(e => e.Event.GetType());

    private sealed class FutureEvent : IAGUIEvent;

    private static CopilotWorkspaceLiveEvent? Project(IAGUIEvent evt) => new CopilotWorkspaceLiveRun("run").Project(evt);

    [Fact]
    public void EveryEventTypeThereIsHasADecisionHere()
        => typeof(IAGUIEvent).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(IAGUIEvent).IsAssignableFrom(t))
            .Except(Events.Keys)
            .ShouldBeEmpty();

    [Fact]
    public void OnlyTheAllowedTypesAreRelayed_AsCopies()
    {
        foreach (var (type, (evt, relayed)) in Events)
        {
            var projected = Project(evt);

            (projected is not null).ShouldBe(relayed, type.Name);
            if (projected is { } copy)
            {
                copy.Event.ShouldNotBeSameAs(evt, type.Name);
                copy.Event.GetType().ShouldBe(type);
            }
        }
    }

    [Fact]
    public void AnUnknownEventTypeIsHeldBack() => Project(new FutureEvent()).ShouldBeNull();

    [Theory]
    [InlineData(AGUITextMessageRole.User)]
    [InlineData(AGUITextMessageRole.System)]
    public void TextThatIsNotTheAssistantsIsHeldBack(AGUITextMessageRole role)
        => Project(new TextMessageChunkEvent { MessageId = "m", Role = role, Delta = "d" }).ShouldBeNull();

    private static IEnumerable<IAGUIEvent> RestOfMessage()
        =>
        [
            new TextMessageContentEvent { MessageId = "m", Delta = "d" },
            new TextMessageChunkEvent { MessageId = "m", Delta = "d" },
            new TextMessageEndEvent { MessageId = "m" },
        ];

    [Fact]
    public void TheRestOfAnAssistantsMessageIsRelayed()
    {
        var run = new CopilotWorkspaceLiveRun("run");
        run.Project(new TextMessageStartEvent { MessageId = "m", Role = AGUITextMessageRole.Assistant });

        RestOfMessage().Select(run.Project).ShouldAllBe(e => e != null);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheRestOfAHeldBackMessageIsHeldBackToo(bool introducedByAChunk)
    {
        var run = new CopilotWorkspaceLiveRun("run");
        run.Project(introducedByAChunk
            ? new TextMessageChunkEvent { MessageId = "m", Role = AGUITextMessageRole.User, Delta = "d" }
            : new TextMessageStartEvent { MessageId = "m", Role = AGUITextMessageRole.User });

        RestOfMessage().Select(run.Project).ShouldAllBe(e => e == null);
    }

    [Fact]
    public void AHeldBackMessageIdStaysHeldBack()
    {
        var run = new CopilotWorkspaceLiveRun("run");
        run.Project(new TextMessageStartEvent { MessageId = "m", Role = AGUITextMessageRole.System });

        run.Project(new TextMessageChunkEvent { MessageId = "m", Role = AGUITextMessageRole.Assistant, Delta = "d" })
            .ShouldBeNull();
        RestOfMessage().Select(run.Project).ShouldAllBe(e => e == null);
    }

    [Fact]
    public void AChunkWithNeitherRoleNorIdIsHeldBack()
        => Project(new TextMessageChunkEvent { Delta = "d" }).ShouldBeNull();

    [Fact]
    public void ANamelessToolCallChunkIsHeldBack()
        => Project(new ToolCallChunkEvent { ToolCallId = "c", Delta = "d" }).ShouldBeNull();

    [Fact]
    public void TheAgentPickIsRelayedWithoutHowItWasMade()
    {
        var picked = new CustomEvent
        {
            Name = AGUIAgentSelectedEvent.Name,
            Value = new { agentId = "1", agentName = "Writer", agentAlias = "writer", selectorId = "llm", reason = "because" },
        };

        var value = (IReadOnlyDictionary<string, JsonElement>)((CustomEvent)Project(picked)!.Value.Event).Value;

        value.Keys.ShouldBe(["agentId", "agentName", "agentAlias"]);
    }
}
