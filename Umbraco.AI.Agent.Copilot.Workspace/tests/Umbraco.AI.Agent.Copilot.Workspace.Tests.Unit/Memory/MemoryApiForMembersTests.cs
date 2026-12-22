// SPEC R18: the memory API, and what a member's read of a chat shows, over the real memory service.
using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Copilot.Workspace.Core.Memory;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.Cms.Core.Events;

using Xunit;

using Mode = Umbraco.AI.Agent.Conversations.Core.Conversations.AIConversationShareScopeMode;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Memory;

public class MemoryApiForMembersTests
{
    private const string HeldText = "Always sign off emails with Best regards, Anna";

    private sealed class Harness
    {
        private readonly Mock<IAIMemoryRepository> _repository = new();
        private readonly AIMemory _held;

        public Harness(Func<MemoryAccessFixture, AIMemorySpace> space)
        {
            Fixture = new MemoryAccessFixture();
            Fixture.WithSection(Fixture.Members.UserKey);
            Space = space(Fixture);
            _held = new AIMemory
            {
                Id = Guid.NewGuid(),
                SpaceType = Space.SpaceType,
                SpaceKey = Space.SpaceKey,
                Text = HeldText,
                Status = AIMemoryStatus.Held,
                DateModified = DateTime.UtcNow,
            };
            _repository.Setup(r => r.GetByIdAsync(_held.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_held);
            _repository.Setup(r => r.GetBySpaceAsync(Space, It.IsAny<CancellationToken>())).ReturnsAsync([_held]);
        }

        public MemoryAccessFixture Fixture { get; }

        public AIMemorySpace Space { get; }

        private AIMemoryService Service => new(
            _repository.Object,
            new AIMemorySpaceResolverCollection(() => [Fixture.Resolver]),
            Mock.Of<IAIEffectiveMemoryResolver>(),
            Mock.Of<IEventAggregator>(),
            new AIMemorySaveCheckCollection(() => []));

        public async Task<int?> ListedCountAsync()
        {
            var listed = await Service.ListMemoriesAsync(Space, Fixture.Members.UserKey);
            return listed.Success ? listed.Result!.Count : null;
        }

        public async Task<bool> KeepAsync()
            => (await Service.KeepMemoryAsync(_held.Id, Fixture.Members.UserKey)).Success;

        public async Task<bool> DeleteAsync()
            => (await Service.DeleteMemoryAsync(_held.Id, Fixture.Members.UserKey)).Success;

        public async Task<string> RedactedAsync()
        {
            var row = AIStoredMessageMapper.WithMessage(
                new AIMessage { Id = Guid.NewGuid(), Sequence = 1 },
                new Microsoft.Extensions.AI.ChatMessage(Microsoft.Extensions.AI.ChatRole.Assistant,
                [
                    new Microsoft.Extensions.AI.FunctionCallContent("call-1", AIMemoryTools.RememberName,
                        new Dictionary<string, object?> { ["text"] = HeldText }),
                    new Microsoft.Extensions.AI.FunctionResultContent("call-1",
                        System.Text.Json.JsonSerializer.Serialize(new { status = "held", memory = new { id = _held.Id, text = HeldText } })),
                ]));
            var redacted = await Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations.TestRedactor.Create(Service).RedactAsync([row], Fixture.Members.UserKey, Fixture.Members.OwnerKey);
            return redacted[0].ContentJson;
        }
    }

    public class GivenACollaboratorOnAChatWithAHeldMemory
    {
        private readonly Harness _harness = new(f => f.ChatSpace);

        public GivenACollaboratorOnAChatWithAHeldMemory() => _harness.Fixture.Members.ChatShared(Mode.Collaborative);

        [Fact]
        public async Task ListsIt() => (await _harness.ListedCountAsync()).ShouldBe(1);

        [Fact]
        public async Task CanKeepIt() => (await _harness.KeepAsync()).ShouldBeTrue();

        [Fact]
        public async Task CanDeleteIt() => (await _harness.DeleteAsync()).ShouldBeTrue();

        [Fact]
        public async Task SeesItsTextInTheChat() => (await _harness.RedactedAsync()).ShouldContain(HeldText);
    }

    public class GivenALiveViewerOfAChatWithAHeldMemory
    {
        private readonly Harness _harness = new(f => f.ChatSpace);

        public GivenALiveViewerOfAChatWithAHeldMemory() => _harness.Fixture.Members.ChatShared(Mode.Live);

        [Fact]
        public async Task ListsNoHeldMemory() => (await _harness.ListedCountAsync()).ShouldBe(0);

        [Fact]
        public async Task CannotKeepIt() => (await _harness.KeepAsync()).ShouldBeFalse();

        [Fact]
        public async Task DoesNotSeeItsTextInTheChat() => (await _harness.RedactedAsync()).ShouldNotContain(HeldText);
    }

    public class GivenAProjectCollaboratorAndAHeldProjectMemory
    {
        private readonly Harness _harness = new(f => f.ProjectSpace);

        public GivenAProjectCollaboratorAndAHeldProjectMemory() => _harness.Fixture.Members.ProjectShared(Mode.Collaborative);

        [Fact]
        public async Task ListsIt() => (await _harness.ListedCountAsync()).ShouldBe(1);

        [Fact]
        public async Task SeesItsTextInTheChat() => (await _harness.RedactedAsync()).ShouldContain(HeldText);
    }

    public class GivenAChatOnlyCollaboratorAndAHeldProjectMemory
    {
        private readonly Harness _harness = new(f => f.ProjectSpace);

        public GivenAChatOnlyCollaboratorAndAHeldProjectMemory()
            => _harness.Fixture.Members.InProject().ChatShared(Mode.Collaborative);

        [Fact]
        public async Task CannotListTheProjectsMemory() => (await _harness.ListedCountAsync()).ShouldBeNull();

        [Fact]
        public async Task DoesNotSeeItsTextInTheChat() => (await _harness.RedactedAsync()).ShouldNotContain(HeldText);
    }
}
