using Moq;

using Shouldly;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

// A collaborator already has the owner's rights over a shared chat's memory, and only a collaborator can
// become its owner, so a new owner is not shown a redacted history.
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
    public async Task ANewOwnerReadsAHeldMemoryFromBeforeTheHandOver()
    {
        var fixture = new MemberAccessFixture();
        fixture.StoresAHeldMemory();
        fixture.Conversation.UserKey = fixture.UserKey;

        var (items, _) = await fixture.Service.GetMessagesPagedAsync(fixture.ConversationId, 0, 10);

        string.Join("\n", items.Select(m => m.ContentJson)).ShouldContain(MemberAccessFixture.HeldText);
    }
}
