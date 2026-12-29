using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

using Xunit;

using Mode = Umbraco.AI.Agent.Conversations.Core.Conversations.AIConversationShareScopeMode;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

/// <summary>
/// Collaborative shares, leaving, stop sharing, handing over and who gets told. What the storage writes is
/// covered by the integration tests.
/// </summary>
public class ConversationMembershipTests
{
    private readonly Guid _acting = Guid.NewGuid();
    private readonly Guid _other = Guid.NewGuid();
    private readonly Guid _id = Guid.NewGuid();

    private readonly Mock<IAIConversationShareRepository> _shares = new();
    private readonly Mock<IAIConversationRepository> _repository = new();
    private readonly Mock<IAIConversationService> _conversations = new();
    private readonly Mock<IAIConversationAccessService> _access = new();
    private readonly Mock<IUserService> _users = new();
    private readonly Mock<IEventAggregator> _events = new();
    private readonly Mock<ICoreScopeProvider> _scopes = new();
    private readonly List<AIConversationMembersChangedNotification> _changes = [];

    public ConversationMembershipTests()
    {
        _users.Setup(u => u.GetAsync(It.IsAny<Guid>())).ReturnsAsync(Mock.Of<IUser>(u => u.IsApproved));
        _events
            .Setup(e => e.PublishAsync(It.IsAny<AIConversationMembersChangedNotification>(), It.IsAny<CancellationToken>()))
            .Callback((AIConversationMembersChangedNotification n, CancellationToken _) => _changes.Add(n))
            .Returns(Task.CompletedTask);
        _shares
            .Setup(r => r.SaveAsync(It.IsAny<AIConversationShare>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AIConversationShare share, CancellationToken _) => (share, true));
    }

    private AIConversationShareService Service
    {
        get
        {
            var security = new Mock<IBackOfficeSecurity>();
            security.Setup(s => s.CurrentUser).Returns(Mock.Of<IUser>(u => u.Key == _acting));

            return ShareServiceFactory.Create(
                _shares.Object,
                _conversations.Object,
                Mock.Of<IBackOfficeSecurityAccessor>(a => a.BackOfficeSecurity == security.Object),
                _events.Object,
                _repository.Object,
                _access.Object,
                _users.Object,
                _scopes.Object);
        }
    }

    private void ActingUserOwnsTheChat()
        => _conversations.Setup(c => c.GetConversationAsync(_id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIConversation { Id = _id, UserKey = _acting });

    private void KeepsAccess(Guid userKey)
        => _access.Setup(a => a.GetConversationAccessAsync(_id, userKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(AIConversationAccessLevel.Collaborator);

    private void TransferReturns(AIConversationTransferResult result)
        => _shares.Setup(r => r.TransferOwnerAsync(
                _id, _acting, _other, It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(result);

    // --- Collaborative shares ---

    [Fact]
    public async Task SharingAsCollaboratorSavesACollaborativeShareWithNoCutoff()
    {
        ActingUserOwnsTheChat();

        await Service.ShareConversationAsync(_id, [_other], Mode.Collaborative);

        _shares.Verify(r => r.SaveAsync(
            It.Is<AIConversationShare>(s => s.ScopeMode == Mode.Collaborative && s.CutoffMessageId == null),
            It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task ChangingAnExistingRecipientToCollaboratorSendsNoSecondInvite()
    {
        ActingUserOwnsTheChat();
        _shares.Setup(r => r.SaveAsync(It.IsAny<AIConversationShare>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AIConversationShare share, CancellationToken _) => (share, false));

        await Service.ShareConversationAsync(_id, [_other], Mode.Collaborative);

        _events.Verify(
            e => e.PublishAsync(It.IsAny<AIConversationShareCreatedNotification>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task SharingWithAUserKeyThatIsNotAUserIsRefusedBeforeAnythingIsSaved()
    {
        ActingUserOwnsTheChat();
        var unknown = Guid.NewGuid();
        _users.Setup(u => u.GetAsync(unknown)).ReturnsAsync((IUser?)null);

        await Should.ThrowAsync<AIConversationShareRecipientUnknownException>(
            () => Service.ShareConversationAsync(_id, [_other, unknown], Mode.Collaborative));

        _shares.Verify(r => r.SaveAsync(It.IsAny<AIConversationShare>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SharingAfterTheChatWasHandedOverInTheMeantimeIsNotFound()
    {
        ActingUserOwnsTheChat();
        _shares.Setup(r => r.SaveAsync(It.IsAny<AIConversationShare>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(((AIConversationShare, bool)?)null);

        await Should.ThrowAsync<InvalidOperationException>(
            () => Service.ShareConversationAsync(_id, [_other], Mode.Collaborative));
    }

    // --- Remove ---

    [Fact]
    public async Task RemovingAMemberNamesThemAsRemoved()
    {
        ActingUserOwnsTheChat();
        _shares.Setup(r => r.RevokeAsync(_id, _acting, _other, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await Service.RevokeConversationShareAsync(_id, _other);

        _changes.ShouldHaveSingleItem().RemovedUserKeys.ShouldBe([_other]);
    }

    // --- Leave ---

    [Fact]
    public async Task LeavingNamesTheLeaverAsRemoved()
    {
        _shares.Setup(r => r.LeaveAsync(_id, _acting, It.IsAny<CancellationToken>()))
            .ReturnsAsync(AIConversationLeaveResult.Left);

        await Service.LeaveConversationAsync(_id);

        _changes.ShouldHaveSingleItem().RemovedUserKeys.ShouldBe([_acting]);
    }

    [Fact]
    public async Task LeavingAChatStillReachableThroughItsProjectRemovesNobody()
    {
        _shares.Setup(r => r.LeaveAsync(_id, _acting, It.IsAny<CancellationToken>()))
            .ReturnsAsync(AIConversationLeaveResult.Left);
        KeepsAccess(_acting);

        await Service.LeaveConversationAsync(_id);

        _changes.ShouldHaveSingleItem().RemovedUserKeys.ShouldBeEmpty();
    }

    // A direct share can go while the project still gives access, and that access may be less than before.
    [Theory]
    [InlineData("remove")]
    [InlineData("leave")]
    [InlineData("stop sharing")]
    [InlineData("hand over and leave")]
    public async Task SomeoneWhoLosesAShareButKeepsAccessIsNamedAsChanged(string how)
    {
        var losing = how is "remove" or "stop sharing" ? _other : _acting;
        KeepsAccess(losing);

        switch (how)
        {
            case "remove":
                ActingUserOwnsTheChat();
                _shares.Setup(r => r.RevokeAsync(_id, _acting, _other, It.IsAny<CancellationToken>())).ReturnsAsync(true);
                await Service.RevokeConversationShareAsync(_id, _other);
                break;
            case "leave":
                _shares.Setup(r => r.LeaveAsync(_id, _acting, It.IsAny<CancellationToken>()))
                    .ReturnsAsync(AIConversationLeaveResult.Left);
                await Service.LeaveConversationAsync(_id);
                break;
            case "stop sharing":
                ActingUserOwnsTheChat();
                _shares.Setup(r => r.RevokeAllAsync(_id, _acting, It.IsAny<CancellationToken>())).ReturnsAsync([_other]);
                await Service.StopSharingConversationAsync(_id);
                break;
            default:
                ActingUserOwnsTheChat();
                TransferReturns(AIConversationTransferResult.Transferred);
                _repository.Setup(r => r.GetByIdAsync(_id, It.IsAny<CancellationToken>()))
                    .ReturnsAsync(new AIConversation());
                await Service.TransferConversationOwnerAsync(_id, _other, leave: true);
                break;
        }

        var change = _changes.ShouldHaveSingleItem();
        change.RemovedUserKeys.ShouldBeEmpty();
        change.ChangedUserKeys.ShouldBe([losing]);
    }

    [Fact]
    public async Task TheOwnerCannotLeave()
    {
        _shares.Setup(r => r.LeaveAsync(_id, _acting, It.IsAny<CancellationToken>()))
            .ReturnsAsync(AIConversationLeaveResult.IsOwner);

        await Should.ThrowAsync<AIConversationOwnerCannotLeaveException>(() => Service.LeaveConversationAsync(_id));

        _changes.ShouldBeEmpty();
    }

    [Fact]
    public async Task LeavingAChatThatIsNotSharedWithYouIsNotFound()
    {
        _shares.Setup(r => r.LeaveAsync(_id, _acting, It.IsAny<CancellationToken>()))
            .ReturnsAsync(AIConversationLeaveResult.NotShared);

        await Should.ThrowAsync<InvalidOperationException>(() => Service.LeaveConversationAsync(_id));

        _changes.ShouldBeEmpty();
    }

    // --- Stop sharing ---

    [Fact]
    public async Task StopSharingNamesEveryoneRemoved()
    {
        ActingUserOwnsTheChat();
        var third = Guid.NewGuid();
        _shares.Setup(r => r.RevokeAllAsync(_id, _acting, It.IsAny<CancellationToken>()))
            .ReturnsAsync([_other, third]);

        await Service.StopSharingConversationAsync(_id);

        _changes.ShouldHaveSingleItem().RemovedUserKeys.ShouldBe([_other, third]);
    }

    [Fact]
    public async Task StopSharingAChatNobodyHasTellsNobody()
    {
        ActingUserOwnsTheChat();
        _shares.Setup(r => r.RevokeAllAsync(_id, _acting, It.IsAny<CancellationToken>())).ReturnsAsync([]);

        await Service.StopSharingConversationAsync(_id);

        _changes.ShouldBeEmpty();
    }

    [Fact]
    public async Task StopSharingSomeoneElsesChatIsNotFound()
    {
        await Should.ThrowAsync<InvalidOperationException>(() => Service.StopSharingConversationAsync(_id));

        _shares.Verify(
            r => r.RevokeAllAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task StopSharingAfterTheChatWasHandedOverInTheMeantimeIsNotFound()
    {
        ActingUserOwnsTheChat();
        _shares.Setup(r => r.RevokeAllAsync(_id, _acting, It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<Guid>?)null);

        await Should.ThrowAsync<InvalidOperationException>(() => Service.StopSharingConversationAsync(_id));
    }

    // --- Hand over ---

    [Fact]
    public async Task HandingOverSendsNoInvite()
    {
        ActingUserOwnsTheChat();
        TransferReturns(AIConversationTransferResult.Transferred);
        _repository.Setup(r => r.GetByIdAsync(_id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIConversation { Id = _id, UserKey = _other });

        await Service.TransferConversationOwnerAsync(_id, _other, leave: false);

        _events.Verify(
            e => e.PublishAsync(It.IsAny<AIConversationShareCreatedNotification>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HandingOverReturnsTheChatAsItNowIs(bool leave)
    {
        ActingUserOwnsTheChat();
        TransferReturns(AIConversationTransferResult.Transferred);
        var stored = new AIConversation { Id = _id, UserKey = _other };
        _repository.Setup(r => r.GetByIdAsync(_id, It.IsAny<CancellationToken>())).ReturnsAsync(stored);

        (await Service.TransferConversationOwnerAsync(_id, _other, leave)).ShouldBeSameAs(stored);

        _shares.Verify(r => r.TransferOwnerAsync(_id, _acting, _other, leave, It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task HandingOverAndStayingRemovesNobody()
    {
        ActingUserOwnsTheChat();
        TransferReturns(AIConversationTransferResult.Transferred);
        _repository.Setup(r => r.GetByIdAsync(_id, It.IsAny<CancellationToken>())).ReturnsAsync(new AIConversation());

        await Service.TransferConversationOwnerAsync(_id, _other, leave: false);

        _changes.ShouldHaveSingleItem().RemovedUserKeys.ShouldBeEmpty();
    }

    [Fact]
    public async Task HandingOverAndLeavingNamesTheOldOwnerAsRemoved()
    {
        ActingUserOwnsTheChat();
        TransferReturns(AIConversationTransferResult.Transferred);
        _repository.Setup(r => r.GetByIdAsync(_id, It.IsAny<CancellationToken>())).ReturnsAsync(new AIConversation());

        await Service.TransferConversationOwnerAsync(_id, _other, leave: true);

        _changes.ShouldHaveSingleItem().RemovedUserKeys.ShouldBe([_acting]);
    }

    [Fact]
    public async Task HandingOverToSomeoneWhoIsNotACollaboratorIsRefused()
    {
        ActingUserOwnsTheChat();
        TransferReturns(AIConversationTransferResult.NotCollaborator);

        await Should.ThrowAsync<AIConversationNewOwnerInvalidException>(
            () => Service.TransferConversationOwnerAsync(_id, _other, leave: false));

        _changes.ShouldBeEmpty();
    }

    [Fact]
    public async Task HandingOverAChatAlreadyHandedOverInTheMeantimeIsNotFound()
    {
        ActingUserOwnsTheChat();
        TransferReturns(AIConversationTransferResult.NotOwner);

        var exception = await Should.ThrowAsync<InvalidOperationException>(
            () => Service.TransferConversationOwnerAsync(_id, _other, leave: false));

        exception.ShouldNotBeOfType<AIConversationNewOwnerInvalidException>();
        _changes.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("disabled")]
    [InlineData("locked out")]
    public async Task HandingOverToSomeoneWhoCannotUseTheBackofficeIsRefused(string state)
    {
        ActingUserOwnsTheChat();
        TransferReturns(AIConversationTransferResult.Transferred);
        _users.Setup(u => u.GetAsync(_other)).ReturnsAsync(state == "missing"
            ? null
            : Mock.Of<IUser>(u => u.IsApproved == (state != "disabled") && u.IsLockedOut == (state == "locked out")));

        await Should.ThrowAsync<AIConversationNewOwnerInvalidException>(() => Service.TransferConversationOwnerAsync(_id, _other, leave: false));

        _shares.Verify(
            r => r.TransferOwnerAsync(
                It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task HandingOverSomeoneElsesChatIsNotFound()
    {
        await Should.ThrowAsync<InvalidOperationException>(
            () => Service.TransferConversationOwnerAsync(_id, _other, leave: false));

        _shares.Verify(
            r => r.TransferOwnerAsync(
                It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    // --- The client disconnects once the change is committed ---

    // Reads throw and async handlers are skipped on a cancelled token, as with the real ones.
    private CancellationTokenSource DisconnectableRequest()
    {
        _access.Setup(a => a.GetConversationAccessAsync(_id, It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns((Guid _, Guid _, CancellationToken token) =>
            {
                token.ThrowIfCancellationRequested();
                return Task.FromResult(AIConversationAccessLevel.None);
            });
        _repository.Setup(r => r.GetByIdAsync(_id, It.IsAny<CancellationToken>()))
            .Returns((Guid _, CancellationToken token) =>
            {
                token.ThrowIfCancellationRequested();
                return Task.FromResult<AIConversation?>(new AIConversation { Id = _id });
            });
        _events
            .Setup(e => e.PublishAsync(It.IsAny<AIConversationMembersChangedNotification>(), It.IsAny<CancellationToken>()))
            .Callback((AIConversationMembersChangedNotification n, CancellationToken token) =>
            {
                if (!token.IsCancellationRequested)
                {
                    _changes.Add(n);
                }
            })
            .Returns(Task.CompletedTask);
        return new CancellationTokenSource();
    }

    [Fact]
    public async Task ADisconnectAfterLeavingStillNamesTheLeaver()
    {
        using var request = DisconnectableRequest();
        _shares.Setup(r => r.LeaveAsync(_id, _acting, It.IsAny<CancellationToken>()))
            .Callback(request.Cancel)
            .ReturnsAsync(AIConversationLeaveResult.Left);

        await Service.LeaveConversationAsync(_id, request.Token);

        _changes.ShouldHaveSingleItem().RemovedUserKeys.ShouldBe([_acting]);
    }

    [Fact]
    public async Task ADisconnectAfterHandingOverStillNamesTheOldOwner()
    {
        using var request = DisconnectableRequest();
        ActingUserOwnsTheChat();
        _shares.Setup(r => r.TransferOwnerAsync(_id, _acting, _other, true, It.IsAny<CancellationToken>()))
            .Callback(request.Cancel)
            .ReturnsAsync(AIConversationTransferResult.Transferred);

        await Service.TransferConversationOwnerAsync(_id, _other, leave: true, request.Token);

        _changes.ShouldHaveSingleItem().RemovedUserKeys.ShouldBe([_acting]);
    }

    [Fact]
    public async Task ADisconnectAfterStopSharingStillNamesEveryoneRemoved()
    {
        using var request = DisconnectableRequest();
        ActingUserOwnsTheChat();
        _shares.Setup(r => r.RevokeAllAsync(_id, _acting, It.IsAny<CancellationToken>()))
            .Callback(request.Cancel)
            .ReturnsAsync([_other]);

        await Service.StopSharingConversationAsync(_id, request.Token);

        _changes.ShouldHaveSingleItem().RemovedUserKeys.ShouldBe([_other]);
    }

    [Fact]
    public async Task ADisconnectAfterRemovingAMemberStillNamesThem()
    {
        using var request = DisconnectableRequest();
        ActingUserOwnsTheChat();
        _shares.Setup(r => r.RevokeAsync(_id, _acting, _other, It.IsAny<CancellationToken>()))
            .Callback(request.Cancel)
            .ReturnsAsync(true);

        await Service.RevokeConversationShareAsync(_id, _other, request.Token);

        _changes.ShouldHaveSingleItem().RemovedUserKeys.ShouldBe([_other]);
    }

    [Fact]
    public async Task ADisconnectAfterSharingStillPublishesTheInvite()
    {
        using var request = new CancellationTokenSource();
        ActingUserOwnsTheChat();
        _shares.Setup(r => r.SaveAsync(It.IsAny<AIConversationShare>(), It.IsAny<CancellationToken>()))
            .Callback(request.Cancel)
            .ReturnsAsync((AIConversationShare share, CancellationToken _) => (share, true));

        await Service.ShareConversationAsync(_id, [_other], Mode.Collaborative, request.Token);

        _events.Verify(e => e.PublishAsync(
            It.IsAny<AIConversationShareCreatedNotification>(),
            It.Is<CancellationToken>(token => !token.IsCancellationRequested)));
    }

    // --- Inside an outer scope ---

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task InsideAnOuterScopeTheNotificationWaitsForItToCommit(bool completed, int published)
    {
        _shares.Setup(r => r.LeaveAsync(_id, _acting, It.IsAny<CancellationToken>()))
            .ReturnsAsync(AIConversationLeaveResult.Left);
        Action<bool>? onExit = null;
        var scopeContext = new Mock<IScopeContext>();
        scopeContext.Setup(c => c.Enlist(It.IsAny<string>(), It.IsAny<Action<bool>>(), It.IsAny<int>()))
            .Callback((string _, Action<bool> action, int _) => onExit = action);
        _scopes.Setup(s => s.Context).Returns(scopeContext.Object);
        var count = 0;
        _events.Setup(e => e.Publish(It.IsAny<AIConversationMembersChangedNotification>()))
            .Callback(() => count++);

        await Service.LeaveConversationAsync(_id);
        count.ShouldBe(0);
        _changes.ShouldBeEmpty();
        onExit.ShouldNotBeNull()(completed);

        count.ShouldBe(published);
    }
}
