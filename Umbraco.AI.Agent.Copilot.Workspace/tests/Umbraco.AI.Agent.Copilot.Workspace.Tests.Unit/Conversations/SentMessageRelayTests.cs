using Shouldly;

using Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

using Xunit;

using static Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations.SharedChatHarness;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

/// <summary>What other members are shown of a message while the reply to it streams, through a real run.</summary>
public class SentMessageRelayTests
{
    private readonly SharedChatHarness _chat = new();

    private async Task<List<CopilotWorkspaceUserMessage>> ShownToAnotherMemberAsync(Func<Task> act)
    {
        _chat.Relay.Watcher(_chat.ConversationId, "other");
        await act();
        await _chat.Relay.IdleAsync();
        return _chat.Relay.Sink.To("other").OfType<CopilotWorkspaceUserMessage>().ToList();
    }

    [Fact]
    public async Task AMessageTheModelAnswers_IsShown_UnderTheIdItIsStoredWith()
    {
        var shown = await ShownToAnotherMemberAsync(() => _chat.SayAsync(Anna, "hello"));

        var message = shown.ShouldHaveSingleItem();
        (message.Text, message.SenderUserKey).ShouldBe(("hello", Anna));
        message.MessageId.ShouldBe(_chat.Stored.First().MessageId);
    }

    [Fact]
    public async Task ABlockedMessage_IsNeverShown()
    {
        _chat.IsBlocked();

        var shown = await ShownToAnotherMemberAsync(() => _chat.SayAsync(Anna, "something forbidden"));

        shown.ShouldBeEmpty();
    }
}
