// SPEC R18: the memory API, and what a member's read of a chat shows, over the real memory service.
using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Copilot.Workspace.Core.Memory;
using Umbraco.AI.Agent.Core.Agents;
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

// SPEC R18: whoever may not change a memory is refused at the service, whatever the client shows.
public class MemoryRefusalTests
{
    private const string ActiveText = "The budget is 250.000 DKK";

    private sealed class Harness
    {
        private readonly Mock<IAIMemoryRepository> _repository = new();
        private readonly AIMemory _active;
        private readonly AIMemory _held;
        private readonly AIMemory _forgotten;
        private readonly Guid _userKey;
        private readonly MemoryAccessFixture _fixture = new();
        private readonly Mock<IAIEffectiveMemoryResolver> _effective = new();
        private readonly AIMemorySpace _space;

        public Harness(string kind, Mode? share)
        {
            _userKey = _fixture.Members.UserKey;
            _fixture.WithSection(_userKey);
            var isProject = kind == "project";
            _space = isProject ? _fixture.ProjectSpace : _fixture.ChatSpace;
            if (share is { } mode)
            {
                if (isProject)
                {
                    _fixture.Members.ProjectShared(mode);
                }
                else
                {
                    _fixture.Members.ChatShared(mode);
                }
            }

            _active = Memory(AIMemoryStatus.Active);
            _held = Memory(AIMemoryStatus.Held);
            _forgotten = Memory(AIMemoryStatus.Forgotten);
            _repository.Setup(r => r.GetByIdAsync(_forgotten.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_forgotten);
            _repository.Setup(r => r.GetByIdAsync(_active.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_active);
            _repository.Setup(r => r.GetByIdAsync(_held.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_held);
            _repository.Setup(r => r.GetBySpaceAsync(_space, It.IsAny<CancellationToken>())).ReturnsAsync([_active, _held, _forgotten]);
            _repository.Setup(r => r.GetBySpaceAsync(AboutYou, It.IsAny<CancellationToken>())).ReturnsAsync([]);

            // "About you" is on, so a move there is stopped by nothing but the source memory's access.
            _effective.Setup(r => r.ResolveAsync(It.IsAny<AIAgentMemoryMode>(), _userKey, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new AIEffectiveMemory(AIAgentMemoryMode.WorkAndPerson, null!));
        }

        private AIMemorySpace AboutYou => new(AIMemorySpaceTypes.User, _userKey);

        private AIMemoryService Service => new(
            _repository.Object,
            new AIMemorySpaceResolverCollection(() => [_fixture.Resolver, new UserAgentMemorySpaceResolver()]),
            _effective.Object,
            Mock.Of<IEventAggregator>(),
            new AIMemorySaveCheckCollection(() => []));

        private AIMemory Memory(AIMemoryStatus status) => new()
        {
            Id = Guid.NewGuid(),
            SpaceType = _space.SpaceType,
            SpaceKey = _space.SpaceKey,
            Text = ActiveText,
            Status = status,
            DateModified = DateTime.UtcNow,
        };

        public async Task<bool> ListAsync() => (await Service.ListMemoriesAsync(_space, _userKey)).Success;

        public async Task<bool> GetAsync() => (await Service.GetMemoryAsync(_active.Id, _userKey)).Success;

        public async Task<bool> UpdateAsync()
            => (await Service.UpdateMemoryAsync(_active.Id, "Changed", null, _userKey)).Success;

        public async Task<bool> DeleteAsync() => (await Service.DeleteMemoryAsync(_active.Id, _userKey)).Success;

        public async Task<bool> KeepAsync() => (await Service.KeepMemoryAsync(_held.Id, _userKey)).Success;

        public async Task<bool> MoveToOwnAboutYouAsync()
            => (await Service.MoveMemoryAsync(_active.Id, AboutYou, AIAgentMemoryMode.WorkAndPerson, _userKey)).Success;

        public async Task<bool> RestoreAsync() => (await Service.RestoreMemoryAsync(_forgotten.Id, _userKey)).Success;

        public void NothingWasWritten()
        {
            _repository.Verify(r => r.UpdateAsync(It.IsAny<AIMemory>(), It.IsAny<CancellationToken>()), Times.Never);
            _repository.Verify(r => r.DeleteAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        }
    }

    public class GivenSomeoneWhoMayNotChangeAMemory
    {
        public static TheoryData<string, Mode?> Cases => new()
        {
            { "chat", null },
            { "chat", Mode.Live },
            { "chat", Mode.Snapshot },
            { "project", null },
            { "project", Mode.Live },
        };

        [Theory]
        [MemberData(nameof(Cases))]
        public async Task CannotEditIt(string kind, Mode? share)
        {
            var harness = new Harness(kind, share);

            (await harness.UpdateAsync()).ShouldBeFalse();
            harness.NothingWasWritten();
        }

        [Theory]
        [MemberData(nameof(Cases))]
        public async Task CannotDeleteIt(string kind, Mode? share)
        {
            var harness = new Harness(kind, share);

            (await harness.DeleteAsync()).ShouldBeFalse();
            harness.NothingWasWritten();
        }

        [Theory]
        [MemberData(nameof(Cases))]
        public async Task CannotKeepAHeldOne(string kind, Mode? share)
        {
            var harness = new Harness(kind, share);

            (await harness.KeepAsync()).ShouldBeFalse();
            harness.NothingWasWritten();
        }

        [Theory]
        [MemberData(nameof(Cases))]
        public async Task CannotMoveIt(string kind, Mode? share)
        {
            var harness = new Harness(kind, share);

            (await harness.MoveToOwnAboutYouAsync()).ShouldBeFalse();
            harness.NothingWasWritten();
        }

        [Theory]
        [MemberData(nameof(Cases))]
        public async Task CannotRestoreAForgottenOne(string kind, Mode? share)
        {
            var harness = new Harness(kind, share);

            (await harness.RestoreAsync()).ShouldBeFalse();
            harness.NothingWasWritten();
        }
    }

    public class GivenSomeoneWhoMayNotReadAMemory
    {
        [Theory]
        [InlineData("chat", null)]
        [InlineData("chat", Mode.Snapshot)]
        [InlineData("project", null)]
        public async Task CannotListOrGetIt(string kind, Mode? share)
        {
            var harness = new Harness(kind, share);

            (await harness.ListAsync()).ShouldBeFalse();
            (await harness.GetAsync()).ShouldBeFalse();
        }
    }
}
