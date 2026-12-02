using System.Text.Json;

using Microsoft.Extensions.AI;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;

using Xunit;

using static Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations.ResentTurnFixtures;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

/// <summary>
/// Feature: a stored tool result comes back the way it went in. A string result must stay a string, or a provider
/// adapter sends it JSON-quoted and the history no longer matches what the model signed.
/// </summary>
public class AIStoredMessageMapperToolResultTests
{
    private const string Text = "The user denied this tool call.";

    private static FunctionResultContent ReadResult(ChatMessage message)
        => AIStoredMessageMapper.TryDeserialize(AIStoredMessageMapper.Serialize(message))!
            .Contents.OfType<FunctionResultContent>().Single();

    // Scenario: a string result round-trips as a string
    [Fact]
    public void TryDeserialize_WhenResultWasAString_ReturnsAString()
    {
        var result = ReadResult(Result("t1", ("C", Text)));

        result.Result.ShouldBeOfType<string>().ShouldBe(Text);
    }

    [Fact]
    public void TryDeserialize_WhenResultWasAString_KeepsCallId()
    {
        ReadResult(Result("t1", ("C", Text))).CallId.ShouldBe("C");
    }

    // Scenario: serializing the read-back message gives the original JSON
    [Fact]
    public void TryDeserialize_WhenResultWasAString_SerializesToTheSameJson()
    {
        var original = AIStoredMessageMapper.Serialize(Result("t1", ("C", Text)));

        var roundTripped = AIStoredMessageMapper.Serialize(AIStoredMessageMapper.TryDeserialize(original)!);

        roundTripped.ShouldBe(original);
    }

    // Scenario: an object result is left alone
    [Fact]
    public void TryDeserialize_WhenResultWasAnObject_StaysAJsonElement()
    {
        var message = new ChatMessage(ChatRole.Tool, [new FunctionResultContent("C", new { ok = true })]);

        var result = ReadResult(message);

        result.Result.ShouldBeOfType<JsonElement>().ValueKind.ShouldBe(JsonValueKind.Object);
    }

    // Scenario: the read path the history provider uses (DeserializeReadable) gives the same strings
    [Fact]
    public void DeserializeReadable_WhenResultWasAString_ReturnsAString()
    {
        var rows = Rows(User("u1"), Call("a1", "C"), Result("t1", ("C", Text)));

        var readable = AIStoredMessageMapper.DeserializeReadable(rows);

        readable[2].Message.Contents.OfType<FunctionResultContent>().Single().Result.ShouldBeOfType<string>();
    }
}
