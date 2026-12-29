using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

using Xunit;

using Mode = Umbraco.AI.Agent.Conversations.Core.Conversations.AIConversationShareScopeMode;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Projects;

/// <summary>
/// Sharing a project, leaving, stop sharing, handing over and who gets told. What the storage writes is
/// covered by the integration tests.
/// </summary>
public class ProjectMembershipTests
{
    private readonly Guid _acting = Guid.NewGuid();
    private readonly Guid _other = Guid.NewGuid();
    private readonly Guid _id = Guid.NewGuid();

    private readonly Mock<IAIProjectShareRepository> _shares = new();
    private readonly Mock<IAIProjectRepository> _repository = new();
    private readonly Mock<IAIProjectService> _projects = new();
    private readonly Mock<IAIConversationAccessService> _access = new();
    private readonly Mock<IUserService> _users = new();
    private readonly Mock<IEventAggregator> _events = new();
    private readonly Mock<ICoreScopeProvider> _scopes = new();
    private readonly List<AIProjectMembersChangedNotification> _changes = [];
    private readonly List<AIProjectShareCreatedNotification> _invites = [];

    public ProjectMembershipTests()
    {
        _users.Setup(u => u.GetAsync(It.IsAny<Guid>())).ReturnsAsync(Mock.Of<IUser>(u => u.IsApproved));
        _events
            .Setup(e => e.PublishAsync(It.IsAny<AIProjectMembersChangedNotification>(), It.IsAny<CancellationToken>()))
            .Callback((AIProjectMembersChangedNotification n, CancellationToken _) => _changes.Add(n))
            .Returns(Task.CompletedTask);
        _events
            .Setup(e => e.PublishAsync(It.IsAny<AIProjectShareCreatedNotification>(), It.IsAny<CancellationToken>()))
            .Callback((AIProjectShareCreatedNotification n, CancellationToken _) => _invites.Add(n))
            .Returns(Task.CompletedTask);
        _shares
            .Setup(r => r.SaveAsync(It.IsAny<AIProjectShare>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AIProjectShare share, CancellationToken _) => (share, true));
    }

    private AIProjectShareService Service
    {
        get
        {
            var security = new Mock<IBackOfficeSecurity>();
            security.Setup(s => s.CurrentUser).Returns(Mock.Of<IUser>(u => u.Key == _acting));

            return new AIProjectShareService(
                _shares.Object,
                _repository.Object,
                _projects.Object,
                _access.Object,
                _users.Object,
                Mock.Of<IBackOfficeSecurityAccessor>(a => a.BackOfficeSecurity == security.Object),
                _events.Object,
                _scopes.Object);
        }
    }

    private void ActingUserOwnsTheProject()
        => _projects.Setup(p => p.GetProjectAsync(_id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIProject { Id = _id, UserKey = _acting, Name = "Project" });

    private void TransferReturns(AIConversationTransferResult result)
        => _shares.Setup(r => r.TransferOwnerAsync(
                _id, _acting, _other, It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(result);

    private void NothingIsSaved()
        => _shares.Verify(r => r.SaveAsync(It.IsAny<AIProjectShare>(), It.IsAny<CancellationToken>()), Times.Never);

    // --- A changed access ---

    [Fact]
    public async Task SharingAgainWithOtherAccessSaysWhoseAccessChanged()
    {
        ActingUserOwnsTheProject();
        _shares
            .Setup(r => r.SaveAsync(It.IsAny<AIProjectShare>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AIProjectShare share, CancellationToken _) => (share, false));

        await Service.ShareProjectAsync(_id, [_other], Mode.Live);

        var change = _changes.ShouldHaveSingleItem();
        change.ChangedUserKeys.ShouldBe([_other]);
        change.RemovedUserKeys.ShouldBeEmpty();
        _invites.ShouldBeEmpty();
    }

    // --- Share ---

    [Theory]
    [InlineData(Mode.Live)]
    [InlineData(Mode.Collaborative)]
    public async Task SharingSavesAShareWithTheChosenAccess(Mode mode)
    {
        ActingUserOwnsTheProject();

        await Service.ShareProjectAsync(_id, [_other], mode);

        _shares.Verify(r => r.SaveAsync(
            It.Is<AIProjectShare>(s => s.ProjectId == _id && s.SharedWithUserKey == _other
                && s.SharedByUserKey == _acting && s.ScopeMode == mode),
            It.IsAny<CancellationToken>()));
    }

    [Theory]
    [InlineData(Mode.Snapshot)]
    [InlineData((Mode)7)]
    public async Task SharingAsSnapshotOrAnUnknownModeIsRefused(Mode mode)
    {
        ActingUserOwnsTheProject();

        await Should.ThrowAsync<AIProjectShareScopeInvalidException>(
            () => Service.ShareProjectAsync(_id, [_other], mode));

        NothingIsSaved();
    }

    [Fact]
    public async Task ANewShareIsAnnouncedOnce()
    {
        ActingUserOwnsTheProject();

        await Service.ShareProjectAsync(_id, [_other], Mode.Collaborative);

        _invites.ShouldHaveSingleItem().Share.SharedWithUserKey.ShouldBe(_other);
    }

    [Fact]
    public async Task ChangingAnExistingRecipientsAccessSendsNoSecondInvite()
    {
        ActingUserOwnsTheProject();
        _shares.Setup(r => r.SaveAsync(It.IsAny<AIProjectShare>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AIProjectShare share, CancellationToken _) => (share, false));

        await Service.ShareProjectAsync(_id, [_other], Mode.Collaborative);

        _invites.ShouldBeEmpty();
    }

    [Fact]
    public async Task SharingWithAUserKeyThatIsNotAUserIsRefusedBeforeAnythingIsSaved()
    {
        ActingUserOwnsTheProject();
        var unknown = Guid.NewGuid();
        _users.Setup(u => u.GetAsync(unknown)).ReturnsAsync((IUser?)null);

        await Should.ThrowAsync<AIConversationShareRecipientUnknownException>(
            () => Service.ShareProjectAsync(_id, [_other, unknown], Mode.Collaborative));

        NothingIsSaved();
    }

    [Fact]
    public async Task SharingWithTheOwnerIsRefused()
    {
        ActingUserOwnsTheProject();

        await Should.ThrowAsync<InvalidOperationException>(
            () => Service.ShareProjectAsync(_id, [_other, _acting], Mode.Collaborative));

        NothingIsSaved();
    }

    [Fact]
    public async Task SharingSomeoneElsesProjectIsNotFound()
    {
        await Should.ThrowAsync<InvalidOperationException>(
            () => Service.ShareProjectAsync(_id, [_other], Mode.Collaborative));

        NothingIsSaved();
    }

    [Fact]
    public async Task SharingAfterTheProjectWasHandedOverInTheMeantimeIsNotFound()
    {
        ActingUserOwnsTheProject();
        _shares.Setup(r => r.SaveAsync(It.IsAny<AIProjectShare>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(((AIProjectShare, bool)?)null);

        await Should.ThrowAsync<InvalidOperationException>(
            () => Service.ShareProjectAsync(_id, [_other], Mode.Collaborative));

        _invites.ShouldBeEmpty();
    }

    // --- List ---

    [Fact]
    public async Task TheOwnerReadsTheShares()
    {
        _access.Setup(a => a.GetProjectAccessAsync(_id, _acting, It.IsAny<CancellationToken>()))
            .ReturnsAsync(AIConversationAccessLevel.Owner);
        IReadOnlyList<AIProjectShare> shares = [new AIProjectShare()];
        _shares.Setup(r => r.GetActiveByProjectAsync(_id, It.IsAny<CancellationToken>())).ReturnsAsync(shares);

        (await Service.GetProjectSharesAsync(_id)).ShouldBeSameAs(shares);
    }

    [Fact]
    public async Task ReadingTheSharesOfSomeoneElsesProjectIsNotFound()
        => await Should.ThrowAsync<InvalidOperationException>(() => Service.GetProjectSharesAsync(_id));

    // --- Remove ---

    [Fact]
    public async Task RemovingAMemberNamesThemAsRemoved()
    {
        ActingUserOwnsTheProject();
        _shares.Setup(r => r.RevokeAsync(_id, _acting, _other, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await Service.RevokeProjectShareAsync(_id, _other);

        _changes.ShouldHaveSingleItem().RemovedUserKeys.ShouldBe([_other]);
    }

    [Fact]
    public async Task RemovingSomeoneWithoutAShareIsNotFound()
    {
        ActingUserOwnsTheProject();

        await Should.ThrowAsync<InvalidOperationException>(() => Service.RevokeProjectShareAsync(_id, _other));

        _changes.ShouldBeEmpty();
    }

    [Fact]
    public async Task RemovingFromSomeoneElsesProjectIsNotFound()
    {
        _shares.Setup(r => r.RevokeAsync(_id, _acting, _other, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await Should.ThrowAsync<InvalidOperationException>(() => Service.RevokeProjectShareAsync(_id, _other));

        _changes.ShouldBeEmpty();
    }

    // --- Leave ---

    [Fact]
    public async Task LeavingNamesTheLeaverAsRemoved()
    {
        _shares.Setup(r => r.LeaveAsync(_id, _acting, It.IsAny<CancellationToken>()))
            .ReturnsAsync(AIConversationLeaveResult.Left);

        await Service.LeaveProjectAsync(_id);

        _changes.ShouldHaveSingleItem().RemovedUserKeys.ShouldBe([_acting]);
    }

    [Fact]
    public async Task LeavingAndBeingSharedWithAgainAtOnceRemovesNobody()
    {
        _shares.Setup(r => r.LeaveAsync(_id, _acting, It.IsAny<CancellationToken>()))
            .ReturnsAsync(AIConversationLeaveResult.Left);
        _access.Setup(a => a.GetProjectAccessAsync(_id, _acting, It.IsAny<CancellationToken>()))
            .ReturnsAsync(AIConversationAccessLevel.Viewer);

        await Service.LeaveProjectAsync(_id);

        _changes.ShouldHaveSingleItem().RemovedUserKeys.ShouldBeEmpty();
    }

    [Fact]
    public async Task TheOwnerCannotLeave()
    {
        _shares.Setup(r => r.LeaveAsync(_id, _acting, It.IsAny<CancellationToken>()))
            .ReturnsAsync(AIConversationLeaveResult.IsOwner);

        await Should.ThrowAsync<AIProjectOwnerCannotLeaveException>(() => Service.LeaveProjectAsync(_id));

        _changes.ShouldBeEmpty();
    }

    [Fact]
    public async Task LeavingAProjectThatIsNotSharedWithYouIsNotFound()
    {
        _shares.Setup(r => r.LeaveAsync(_id, _acting, It.IsAny<CancellationToken>()))
            .ReturnsAsync(AIConversationLeaveResult.NotShared);

        await Should.ThrowAsync<InvalidOperationException>(() => Service.LeaveProjectAsync(_id));

        _changes.ShouldBeEmpty();
    }

    // --- Stop sharing ---

    [Fact]
    public async Task StopSharingNamesEveryoneRemoved()
    {
        ActingUserOwnsTheProject();
        var third = Guid.NewGuid();
        _shares.Setup(r => r.RevokeAllAsync(_id, _acting, It.IsAny<CancellationToken>()))
            .ReturnsAsync([_other, third]);

        await Service.StopSharingProjectAsync(_id);

        _changes.ShouldHaveSingleItem().RemovedUserKeys.ShouldBe([_other, third]);
    }

    [Fact]
    public async Task StopSharingAProjectNobodyHasTellsNobody()
    {
        ActingUserOwnsTheProject();
        _shares.Setup(r => r.RevokeAllAsync(_id, _acting, It.IsAny<CancellationToken>())).ReturnsAsync([]);

        await Service.StopSharingProjectAsync(_id);

        _changes.ShouldBeEmpty();
    }

    [Fact]
    public async Task StopSharingSomeoneElsesProjectIsNotFound()
    {
        await Should.ThrowAsync<InvalidOperationException>(() => Service.StopSharingProjectAsync(_id));

        _shares.Verify(
            r => r.RevokeAllAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task StopSharingAfterTheProjectWasHandedOverInTheMeantimeIsNotFound()
    {
        ActingUserOwnsTheProject();
        _shares.Setup(r => r.RevokeAllAsync(_id, _acting, It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<Guid>?)null);

        await Should.ThrowAsync<InvalidOperationException>(() => Service.StopSharingProjectAsync(_id));
    }

    // --- Hand over ---

    [Fact]
    public async Task HandingOverSendsNoInvite()
    {
        ActingUserOwnsTheProject();
        TransferReturns(AIConversationTransferResult.Transferred);
        _repository.Setup(r => r.GetByIdAsync(_id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIProject { Id = _id, UserKey = _other });

        await Service.TransferProjectOwnerAsync(_id, _other, leave: false);

        _invites.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public async Task HandingOverReturnsTheProjectAndNamesTheOldOwnerOnlyWhenLeaving(bool leave, int removed)
    {
        ActingUserOwnsTheProject();
        TransferReturns(AIConversationTransferResult.Transferred);
        var stored = new AIProject { Id = _id, UserKey = _other };
        _repository.Setup(r => r.GetByIdAsync(_id, It.IsAny<CancellationToken>())).ReturnsAsync(stored);

        (await Service.TransferProjectOwnerAsync(_id, _other, leave)).ShouldBeSameAs(stored);

        _shares.Verify(r => r.TransferOwnerAsync(_id, _acting, _other, leave, It.IsAny<CancellationToken>()));
        _changes.ShouldHaveSingleItem().RemovedUserKeys.Count.ShouldBe(removed);
    }

    [Fact]
    public async Task HandingOverToSomeoneWhoIsNotACollaboratorIsRefused()
    {
        ActingUserOwnsTheProject();
        TransferReturns(AIConversationTransferResult.NotCollaborator);

        await Should.ThrowAsync<AIProjectNewOwnerInvalidException>(
            () => Service.TransferProjectOwnerAsync(_id, _other, leave: false));

        _changes.ShouldBeEmpty();
    }

    [Fact]
    public async Task HandingOverAProjectAlreadyHandedOverInTheMeantimeIsNotFound()
    {
        ActingUserOwnsTheProject();
        TransferReturns(AIConversationTransferResult.NotOwner);

        var exception = await Should.ThrowAsync<InvalidOperationException>(
            () => Service.TransferProjectOwnerAsync(_id, _other, leave: false));

        exception.ShouldNotBeOfType<AIProjectNewOwnerInvalidException>();
        _changes.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("disabled")]
    [InlineData("locked out")]
    public async Task HandingOverToSomeoneWhoCannotUseTheBackofficeIsRefused(string state)
    {
        ActingUserOwnsTheProject();
        TransferReturns(AIConversationTransferResult.Transferred);
        _users.Setup(u => u.GetAsync(_other)).ReturnsAsync(state == "missing"
            ? null
            : Mock.Of<IUser>(u => u.IsApproved == (state != "disabled") && u.IsLockedOut == (state == "locked out")));

        await Should.ThrowAsync<AIProjectNewOwnerInvalidException>(() => Service.TransferProjectOwnerAsync(_id, _other, leave: false));

        _shares.Verify(
            r => r.TransferOwnerAsync(
                It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task HandingOverSomeoneElsesProjectIsNotFound()
    {
        await Should.ThrowAsync<InvalidOperationException>(
            () => Service.TransferProjectOwnerAsync(_id, _other, leave: false));

        _shares.Verify(
            r => r.TransferOwnerAsync(
                It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    // --- The client disconnects once the change is committed ---

    [Fact]
    public async Task ADisconnectAfterHandingOverStillNamesTheOldOwner()
    {
        using var request = new CancellationTokenSource();
        ActingUserOwnsTheProject();
        _access.Setup(a => a.GetProjectAccessAsync(_id, It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns((Guid _, Guid _, CancellationToken token) =>
            {
                token.ThrowIfCancellationRequested();
                return Task.FromResult(AIConversationAccessLevel.None);
            });
        _repository.Setup(r => r.GetByIdAsync(_id, It.IsAny<CancellationToken>()))
            .Returns((Guid _, CancellationToken token) =>
            {
                token.ThrowIfCancellationRequested();
                return Task.FromResult<AIProject?>(new AIProject { Id = _id });
            });
        _shares.Setup(r => r.TransferOwnerAsync(_id, _acting, _other, true, It.IsAny<CancellationToken>()))
            .Callback(request.Cancel)
            .ReturnsAsync(AIConversationTransferResult.Transferred);

        await Service.TransferProjectOwnerAsync(_id, _other, leave: true, request.Token);

        _changes.ShouldHaveSingleItem().RemovedUserKeys.ShouldBe([_acting]);
        _events.Verify(e => e.PublishAsync(
            It.IsAny<AIProjectMembersChangedNotification>(),
            It.Is<CancellationToken>(token => !token.IsCancellationRequested)));
    }

    [Fact]
    public async Task ADisconnectAfterSharingStillPublishesTheInvite()
    {
        using var request = new CancellationTokenSource();
        ActingUserOwnsTheProject();
        _shares.Setup(r => r.SaveAsync(It.IsAny<AIProjectShare>(), It.IsAny<CancellationToken>()))
            .Callback(request.Cancel)
            .ReturnsAsync((AIProjectShare share, CancellationToken _) => (share, true));

        await Service.ShareProjectAsync(_id, [_other], Mode.Collaborative, request.Token);

        _events.Verify(e => e.PublishAsync(
            It.IsAny<AIProjectShareCreatedNotification>(),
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
        _events.Setup(e => e.Publish(It.IsAny<AIProjectMembersChangedNotification>()))
            .Callback(() => count++);

        await Service.LeaveProjectAsync(_id);
        count.ShouldBe(0);
        _changes.ShouldBeEmpty();
        onExit.ShouldNotBeNull()(completed);

        count.ShouldBe(published);
    }
}
