using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

using Shouldly;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.AGUI.Events.Lifecycle;
using Umbraco.AI.AGUI.Events.Messages;
using Umbraco.AI.AGUI.Events.Tools;
using Umbraco.AI.AGUI.Models;

using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.Agents;

public class AIAgentFinalResponseCollectorTests
{
    [Fact]
    public void Observe_AGUIEvents_KeepsOnlyTheTextAfterTheLastToolCall()
    {
        var collector = new AIAgentFinalResponseCollector();

        collector.Observe(Text("Let me look that up."));
        collector.Observe(new ToolCallChunkEvent { ToolCallId = "1", ToolCallName = "search_umbraco", Delta = "{}" });
        collector.Observe(new ToolCallResultEvent { MessageId = "m2", ToolCallId = "1", Content = "[]" });
        collector.Observe(Text("I found "));
        collector.Observe(Text("two pages."));
        collector.Observe(Finished(new AGUIRunOutcomeSuccess()));

        collector.Text.ShouldBe("I found two pages.");
    }

    [Fact]
    public void Observe_AGUIRunThatStopsForAnApproval_HasNoAnswer()
    {
        var collector = new AIAgentFinalResponseCollector();

        collector.Observe(Text("I'll publish it once you approve."));
        collector.Observe(Finished(new AGUIRunOutcomeInterrupt([])));

        collector.Text.ShouldBeNull();
    }

    [Fact]
    public void Observe_Updates_KeepsOnlyTheTextAfterTheLastToolCall()
    {
        var collector = new AIAgentFinalResponseCollector();

        collector.Observe(new AgentResponseUpdate(ChatRole.Assistant, "Checking. "));
        collector.Observe(new AgentResponseUpdate(ChatRole.Assistant, [new FunctionCallContent("1", "search_umbraco")]));
        collector.Observe(new AgentResponseUpdate(ChatRole.Tool, [new FunctionResultContent("1", "[]")]));
        collector.Observe(new AgentResponseUpdate(ChatRole.Assistant, "Nothing matched."));

        collector.Text.ShouldBe("Nothing matched.");
    }

    [Fact]
    public void FromMessages_SkipsLeadInTextAndToolMessages()
    {
        var messages = new List<ChatMessage>
        {
            new(ChatRole.Assistant, [new TextContent("Let me check."), new FunctionCallContent("1", "search_umbraco")]),
            new(ChatRole.Tool, [new FunctionResultContent("1", "[]")]),
            new(ChatRole.Assistant, "There are no pages about that."),
        };

        AIAgentFinalResponseCollector.FromMessages(messages).ShouldBe("There are no pages about that.");
    }

    [Fact]
    public void FromMessages_WithNoText_ReturnsNull()
    {
        var messages = new List<ChatMessage>
        {
            new(ChatRole.Assistant, [new FunctionCallContent("1", "search_umbraco")]),
        };

        AIAgentFinalResponseCollector.FromMessages(messages).ShouldBeNull();
    }

    private static TextMessageChunkEvent Text(string delta)
        => new() { MessageId = "m1", Role = AGUITextMessageRole.Assistant, Delta = delta };

    private static RunFinishedEvent Finished(AGUIRunOutcome outcome)
        => new() { ThreadId = "t", RunId = "r", Outcome = outcome };
}
