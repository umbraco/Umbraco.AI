using System.Text.Json;

using Microsoft.Extensions.AI;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

// A held memory is for its saver to Keep or Discard, so its text must not reach a recipient through the
// stored remember call and result either: read through the real shared-conversation read service.
public class ReadSharedHeldMemoryTests
{
    private const string HeldText = "Always sign off emails with Best regards, Anna";
    private static readonly Guid RecipientKey = Guid.NewGuid();
    private static readonly Guid MemoryId = Guid.NewGuid();

    private sealed class Harness
    {
        private readonly Mock<IAIMemoryService> _memories = new();
        private readonly Guid _conversationId = Guid.NewGuid();

        public Harness(AIConversationShareScopeMode scopeMode, string rememberStatus = "held", bool cutoffBeforeResult = false, object? rawResult = null, string? unreadableRowJson = null, bool throughProject = false)
        {
            var turn = RememberTurn(_conversationId, rememberStatus, rawResult, unreadableRowJson);
            var conversations = new Mock<IAIConversationRepository>();
            conversations.Setup(r => r.GetByIdAsync(_conversationId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new AIConversation
                {
                    Id = _conversationId,
                    UserKey = Guid.NewGuid(),
                    ProjectId = throughProject ? Guid.NewGuid() : null,
                });
            conversations.Setup(r => r.GetMessagesAsync(_conversationId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(turn);

            var shares = new Mock<IAIConversationShareRepository>();
            shares.Setup(r => r.GetActiveShareAsync(_conversationId, RecipientKey, It.IsAny<CancellationToken>()))
                .ReturnsAsync(throughProject ? null : new AIConversationShare
                {
                    ConversationId = _conversationId,
                    SharedWithUserKey = RecipientKey,
                    ScopeMode = scopeMode,
                    CutoffMessageId = cutoffBeforeResult ? turn[0].Id
                        : scopeMode == AIConversationShareScopeMode.Snapshot ? turn[^1].Id
                        : null,
                });

            var user = new Mock<IUser>();
            user.Setup(x => x.Key).Returns(RecipientKey);
            var security = new Mock<IBackOfficeSecurity>();
            security.Setup(x => x.CurrentUser).Returns(user.Object);
            var accessor = new Mock<IBackOfficeSecurityAccessor>();
            accessor.Setup(x => x.BackOfficeSecurity).Returns(security.Object);

            Service = new AIConversationShareReadService(
                shares.Object,
                conversations.Object,
                accessor.Object,
                new AIHeldMemoryRedactor(_memories.Object),
                Mock.Of<Umbraco.AI.Agent.Conversations.Core.Access.IAIConversationAccessService>(a =>
                    a.GetProjectAccessAsync(It.IsAny<Guid>(), RecipientKey, It.IsAny<CancellationToken>())
                    == Task.FromResult(Umbraco.AI.Agent.Conversations.Core.Access.AIConversationAccessLevel.Viewer)));
        }

        public AIConversationShareReadService Service { get; }

        // What IAIMemoryService answers the recipient with: found (as this status), or not found.
        public Harness MemoryIs(AIMemoryStatus? status)
        {
            _memories.Setup(s => s.GetMemoryAsync(MemoryId, RecipientKey, It.IsAny<CancellationToken>()))
                .ReturnsAsync(status is { } found
                    ? Attempt<AIMemory?, AIMemoryOperationStatus>.Succeed(
                        AIMemoryOperationStatus.Success,
                        new AIMemory { Id = MemoryId, SpaceType = "conversation", Text = HeldText, Status = found })
                    : Attempt<AIMemory?, AIMemoryOperationStatus>.Fail(AIMemoryOperationStatus.NotFound));
            return this;
        }

        public async Task<string> ReadAsync()
        {
            var result = await Service.GetSharedConversationAsync(_conversationId);
            return string.Join("\n", result!.Value.Messages.Select(m => m.ContentJson));
        }

        public async Task<IReadOnlyList<AIMessage>> ReadMessagesAsync()
            => (await Service.GetSharedConversationAsync(_conversationId))!.Value.Messages;
    }

    // The result is the real AIRememberResult, serialized the way the tool writes it (AIJsonUtilities.DefaultOptions,
    // as AIMemoryContextProvider creates the tools).
    private static AIMessage[] RememberTurn(Guid conversationId, string status, object? rawResult, string? unreadableRowJson)
    {
        var call = new ChatMessage(ChatRole.Assistant,
        [
            new FunctionCallContent("call-1", "remember",
                new Dictionary<string, object?> { ["text"] = HeldText, ["layer"] = "space" }),
        ]);
        var held = status == AIMemoryToolStatuses.Held;
        var memory = new AIMemoryToolMemory(
            MemoryId, "abcd1234", HeldText, "fact", "conversation", Guid.NewGuid(), null, null, held ? "instruction-like" : null);
        var tool = new AIRememberResult(status, memory, held ? "instruction-like" : null);
        var result = new ChatMessage(ChatRole.Tool,
        [
            new FunctionResultContent("call-1", rawResult ?? JsonSerializer.SerializeToElement(tool, AIJsonUtilities.DefaultOptions)),
        ]);

        var rows = new List<AIMessage>
        {
            AIStoredMessageMapper.WithMessage(new AIMessage { Id = Guid.NewGuid(), ConversationId = conversationId, Sequence = 1 }, call),
            AIStoredMessageMapper.WithMessage(new AIMessage { Id = Guid.NewGuid(), ConversationId = conversationId, Sequence = 2 }, result),
        };
        if (unreadableRowJson is not null)
        {
            rows.Add(new AIMessage { Id = Guid.NewGuid(), ConversationId = conversationId, Sequence = 3, Role = "tool", ContentJson = unreadableRowJson });
        }

        return [.. rows];
    }

    public class GivenALiveRecipientAndAMemoryStillHeld
    {
        private readonly Harness _harness = new Harness(AIConversationShareScopeMode.Live).MemoryIs(null);

        [Fact]
        public async Task TheMemoryTextIsNotInTheMessages() => (await _harness.ReadAsync()).ShouldNotContain(HeldText);

        [Fact]
        public async Task TheHoldReasonIsNotInTheMessages() => (await _harness.ReadAsync()).ShouldNotContain("instruction-like");

        [Fact]
        public async Task TheResultStillSaysHeld() => (await _harness.ReadAsync()).ShouldContain("held");

        [Fact]
        public async Task TheMessageCountIsUnchanged() => (await _harness.ReadMessagesAsync()).Count.ShouldBe(2);
    }

    public class GivenARecipientWhoCanWriteTheSpace
    {
        // GetMemoryAsync only returns a held memory to someone who can write its space.
        private readonly Harness _harness = new Harness(AIConversationShareScopeMode.Live).MemoryIs(AIMemoryStatus.Held);

        [Fact]
        public async Task TheMemoryTextIsInTheMessages() => (await _harness.ReadAsync()).ShouldContain(HeldText);
    }

    public class GivenAMemoryThatWasKept
    {
        private readonly Harness _harness = new Harness(AIConversationShareScopeMode.Live).MemoryIs(AIMemoryStatus.Active);

        [Fact]
        public async Task TheMemoryTextIsInTheMessages() => (await _harness.ReadAsync()).ShouldContain(HeldText);
    }

    public class GivenAMemoryThatWasDiscarded
    {
        private readonly Harness _harness = new Harness(AIConversationShareScopeMode.Live).MemoryIs(null);

        [Fact]
        public async Task TheMemoryTextIsNotInTheMessages() => (await _harness.ReadAsync()).ShouldNotContain(HeldText);
    }

    public class GivenASnapshotTakenWhileTheMemoryWasHeld
    {
        private readonly Harness _harness = new Harness(AIConversationShareScopeMode.Snapshot).MemoryIs(null);

        [Fact]
        public async Task TheMemoryTextIsNotInTheMessages() => (await _harness.ReadAsync()).ShouldNotContain(HeldText);
    }

    public class GivenAProjectViewerAndAMemoryStillHeld
    {
        private readonly Harness _harness = new Harness(AIConversationShareScopeMode.Live, throughProject: true).MemoryIs(null);

        [Fact]
        public async Task TheMemoryTextIsNotInTheMessages() => (await _harness.ReadAsync()).ShouldNotContain(HeldText);
    }

    public class GivenASavedMemoryInTheChat
    {
        private readonly Harness _harness = new Harness(AIConversationShareScopeMode.Live, rememberStatus: "saved").MemoryIs(null);

        [Fact]
        public async Task TheMemoryTextIsLeftAlone() => (await _harness.ReadAsync()).ShouldContain(HeldText);
    }

    public class GivenASnapshotCutOffBetweenTheRememberCallAndItsResult
    {
        private readonly Harness _harness = new Harness(AIConversationShareScopeMode.Snapshot, cutoffBeforeResult: true).MemoryIs(AIMemoryStatus.Active);

        [Fact]
        public async Task TheCallArgumentTextIsNotInTheMessages() => (await _harness.ReadAsync()).ShouldNotContain(HeldText);
    }

    public class GivenARememberResultThatCannotBeParsed
    {
        private readonly Harness _harness = new Harness(AIConversationShareScopeMode.Live, rawResult: $"not json {HeldText}").MemoryIs(AIMemoryStatus.Active);

        [Fact]
        public async Task TheResultTextIsNotInTheMessages() => (await _harness.ReadAsync()).ShouldNotContain(HeldText);
    }

    public class GivenARememberResultWithoutAStatus
    {
        private readonly Harness _harness = new Harness(AIConversationShareScopeMode.Live, rawResult: JsonSerializer.SerializeToElement(new { note = HeldText })).MemoryIs(AIMemoryStatus.Active);

        [Fact]
        public async Task TheCallArgumentTextIsNotInTheMessages() => (await _harness.ReadAsync()).ShouldNotContain(HeldText);
    }

    public class GivenAStoredRowThatCannotBeRead
    {
        private readonly Harness _harness = new Harness(AIConversationShareScopeMode.Live, unreadableRowJson: "{ remember: " + HeldText).MemoryIs(null);

        [Fact]
        public async Task TheRowTextIsNotInTheMessages() => (await _harness.ReadAsync()).ShouldNotContain(HeldText);

        [Fact]
        public async Task TheRowIsStillThere() => (await _harness.ReadMessagesAsync()).Count.ShouldBe(3);
    }
}
