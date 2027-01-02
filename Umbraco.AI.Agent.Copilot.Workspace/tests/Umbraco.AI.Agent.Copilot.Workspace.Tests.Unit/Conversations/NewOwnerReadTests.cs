using Moq;

using Shouldly;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

// The chat's owner reads held memory text by their own memory rights, like anyone else, so a new owner doesn't
// get the old owner's held text just by taking the chat over.
public class NewOwnerReadTests
{
    [Fact]
    public async Task ReadingMessagesAsksOnceWhoHasTheOwnersControls()
    {
        var fixture = new MemberAccessFixture().InProject();
        fixture.SignIn(fixture.OwnerKey);

        await fixture.Service.GetMessagesPagedAsync(fixture.ConversationId, 0, 10);

        fixture.Conversations.Verify(
            r => r.IsProjectConversationOwnerAsync(
                fixture.ProjectId, fixture.OwnerKey, fixture.OwnerKey, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ANewOwnerWhoCanChangeAHeldMemoryReadsIt()
        => (await ReadAsNewOwnerAsync(canChangeIt: true)).ShouldContain(MemberAccessFixture.HeldText);

    [Fact]
    public async Task ANewOwnerWhoCannotChangeAHeldMemoryDoesNotReadIt()
        => (await ReadAsNewOwnerAsync(canChangeIt: false)).ShouldNotContain(MemberAccessFixture.HeldText);

    private static async Task<string> ReadAsNewOwnerAsync(bool canChangeIt)
    {
        var fixture = new MemberAccessFixture();
        fixture.StoresAHeldMemory();
        fixture.Conversation.UserKey = fixture.UserKey;
        if (canChangeIt)
        {
            fixture.CanChangeHeldMemory.Add(fixture.UserKey);
        }

        var (items, _) = await fixture.Service.GetMessagesPagedAsync(fixture.ConversationId, 0, 10);
        return string.Join("\n", items.Select(m => m.ContentJson));
    }
}
