using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Core.FileStore;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Security;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

/// <summary>
/// Who may regenerate: whoever has the owner's controls, or the member who sent the last user message, and
/// never while a reply runs.
/// </summary>
public class TruncateByRoleTests
{
    private static readonly Guid Me = Guid.NewGuid();
    private static readonly Guid Someone = Guid.NewGuid();
    private static readonly Guid ChatId = Guid.NewGuid();
    private static readonly Guid LockId = Guid.NewGuid();

    private readonly Mock<IAIConversationRepository> _repository = new();
    private readonly Mock<IAIConversationRunLock> _lock = new();
    private readonly Mock<IEventAggregator> _events = new();
    private readonly List<string> _order = [];

    [Fact]
    public async Task ACollaboratorWhoSentTheLastMessage_Deletes_WhileHoldingTheRunLock()
    {
        var service = Build(AIConversationAccessLevel.Collaborator, lastSender: Me);

        (await service.TruncateAfterLastUserMessageAsync(ChatId)).ShouldBe(2);

        _order.ShouldBe(["take", "check sender", "delete", "release"]);
    }

    [Fact]
    public async Task ACollaboratorWhoDidNotSendTheLastMessage_IsRefused_BeforeAnyHandlerHears()
    {
        var service = Build(AIConversationAccessLevel.Collaborator, lastSender: Someone);

        await Should.ThrowAsync<AIConversationTruncateForbiddenException>(() => service.TruncateAfterLastUserMessageAsync(ChatId));

        _order.ShouldBe(["take", "check sender", "release"]);
        _events.Verify(e => e.PublishAsync(It.IsAny<AIConversationSavingNotification>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task TheOwner_DeletesAMembersTurn()
    {
        var service = Build(AIConversationAccessLevel.Owner, lastSender: Someone);

        await service.TruncateAfterLastUserMessageAsync(ChatId);

        _order.ShouldBe(["take", "delete", "release"]);
    }

    [Theory]
    [InlineData(AIConversationAccessLevel.Viewer)]
    [InlineData(AIConversationAccessLevel.None)]
    public async Task SomeoneWhoMayNotSend_IsToldItIsNotThere_AndTakesNoLock(AIConversationAccessLevel access)
    {
        var service = Build(access, lastSender: Me);

        var thrown = await Should.ThrowAsync<InvalidOperationException>(() => service.TruncateAfterLastUserMessageAsync(ChatId));

        thrown.GetType().ShouldBe(typeof(InvalidOperationException));
        _order.ShouldBeEmpty();
    }

    [Fact]
    public async Task WhileAReplyRuns_ItIsRefused()
    {
        var service = Build(AIConversationAccessLevel.Owner, lastSender: Me, heldBy: Someone);

        await Should.ThrowAsync<AIConversationRunActiveException>(() => service.TruncateAfterLastUserMessageAsync(ChatId));

        _order.ShouldBe(["take"]);
    }

    private AIConversationService Build(AIConversationAccessLevel access, Guid lastSender, Guid? heldBy = null)
    {
        _repository.Setup(r => r.GetByIdAsync(ChatId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIConversation { Id = ChatId, UserKey = access == AIConversationAccessLevel.Owner ? Me : Someone });
        _repository.Setup(r => r.GetLastUserMessageSenderAsync(ChatId, It.IsAny<CancellationToken>()))
            .Callback(() => _order.Add("check sender"))
            .ReturnsAsync(lastSender);
        _repository.Setup(r => r.DeleteMessagesAfterLastUserMessageAsync(ChatId, Me, It.IsAny<CancellationToken>()))
            .Callback(() => _order.Add("delete"))
            .ReturnsAsync(2);
        _lock.Setup(l => l.TryTakeAsync(ChatId, Me, It.IsAny<CancellationToken>()))
            .Callback(() => _order.Add("take"))
            .ReturnsAsync(heldBy is null ? new AIConversationRunLockResult(LockId, null) : new AIConversationRunLockResult(null, heldBy));
        _lock.Setup(l => l.ReleaseAsync(ChatId, LockId))
            .Callback(() => _order.Add("release"))
            .Returns(Task.CompletedTask);

        var user = new Mock<IUser>();
        user.Setup(x => x.Key).Returns(Me);
        var accessor = new Mock<IBackOfficeSecurityAccessor>();
        accessor.Setup(x => x.BackOfficeSecurity!.CurrentUser).Returns(user.Object);
        var accessService = Mock.Of<IAIConversationAccessService>(a =>
            a.GetConversationAccessAsync(ChatId, Me, It.IsAny<CancellationToken>()) == Task.FromResult(access));

        return new AIConversationService(
            _repository.Object,
            Mock.Of<IAIFileStore>(),
            accessor.Object,
            _events.Object,
            ResentTurnFixtures.Repairer(_repository.Object),
            accessService,
            TestRedactor.Create(),
            TestAttachmentGuard.Unused(),
            _lock.Object, new Mock<ICoreScopeProvider>().Object);
    }
}
