using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Security;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Projects;

/// <summary>
/// Tests for <see cref="AIProjectService"/> deletion — the delete publishes a cancelable
/// <see cref="AIProjectDeletingNotification"/> and only removes the project if no handler cancels it.
/// </summary>
public class AIProjectServiceDeleteTests
{
    private static readonly Guid UserKey = Guid.NewGuid();

    [Fact]
    public async Task DeleteProjectAsync_WhenNotificationCancelled_ThrowsInUseAndDoesNotDelete()
    {
        // Arrange
        var projectId = Guid.NewGuid();
        var repository = BuildRepositoryForOwnedProject(projectId);
        var aggregator = new Mock<IEventAggregator>();
        aggregator
            .Setup(x => x.PublishAsync(It.IsAny<AIProjectDeletingNotification>(), It.IsAny<CancellationToken>()))
            .Callback<AIProjectDeletingNotification, CancellationToken>((n, _) =>
            {
                n.Messages.Add(new EventMessage("Project in use", "Project is in use by one or more conversations.", EventMessageType.Error));
                n.Cancel = true;
            })
            .Returns(Task.CompletedTask);
        var service = new AIProjectService(repository.Object, BuildSecurityAccessor(), aggregator.Object, Mock.Of<IAIConversationAccessService>(), TestAttachmentGuard.Unused(), new Mock<ICoreScopeProvider>().Object);

        // Act / Assert
        var ex = await Should.ThrowAsync<InvalidOperationException>(() => service.DeleteProjectAsync(projectId));
        ex.Message.ShouldContain("in use");
        repository.Verify(r => r.DeleteAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SaveProjectAsync_WhenSavingCancelled_ThrowsAndDoesNotSave()
    {
        // Arrange
        var projectId = Guid.NewGuid();
        var repository = BuildRepositoryForOwnedProject(projectId);
        var aggregator = new Mock<IEventAggregator>();
        aggregator
            .Setup(x => x.PublishAsync(It.IsAny<AIProjectSavingNotification>(), It.IsAny<CancellationToken>()))
            .Callback<AIProjectSavingNotification, CancellationToken>((n, _) =>
            {
                n.Messages.Add(new EventMessage("Blocked", "Nope.", EventMessageType.Error));
                n.Cancel = true;
            })
            .Returns(Task.CompletedTask);
        var service = new AIProjectService(repository.Object, BuildSecurityAccessor(), aggregator.Object, Mock.Of<IAIConversationAccessService>(), TestAttachmentGuard.Unused(), new Mock<ICoreScopeProvider>().Object);
        var project = new AIProject { Id = projectId, Name = "Docs", UserKey = UserKey };

        // Act / Assert
        var ex = await Should.ThrowAsync<InvalidOperationException>(() => service.SaveProjectAsync(project));
        ex.Message.ShouldContain("cancelled");
        repository.Verify(r => r.SaveAsync(It.IsAny<AIProject>(), It.IsAny<Action<AIProject?>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SaveProjectAsync_WhenNotCancelled_PublishesSavedAfterSave()
    {
        // Arrange
        var projectId = Guid.NewGuid();
        var repository = BuildRepositoryForOwnedProject(projectId);
        var project = new AIProject { Id = projectId, Name = "Docs", UserKey = UserKey };
        repository
            .Setup(r => r.SaveAsync(It.IsAny<AIProject>(), It.IsAny<Action<AIProject?>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(project);
        var aggregator = new Mock<IEventAggregator>();
        aggregator
            .Setup(x => x.PublishAsync(It.IsAny<AIProjectSavingNotification>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var service = new AIProjectService(repository.Object, BuildSecurityAccessor(), aggregator.Object, Mock.Of<IAIConversationAccessService>(), TestAttachmentGuard.Unused(), new Mock<ICoreScopeProvider>().Object);

        // Act
        await service.SaveProjectAsync(project);

        // Assert
        aggregator.Verify(x => x.PublishAsync(It.IsAny<AIProjectSavedNotification>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeleteProjectAsync_WhenNotCancelled_DeletesProject()
    {
        // Arrange
        var projectId = Guid.NewGuid();
        var repository = BuildRepositoryForOwnedProject(projectId);
        var aggregator = new Mock<IEventAggregator>();
        aggregator
            .Setup(x => x.PublishAsync(It.IsAny<AIProjectDeletingNotification>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var service = new AIProjectService(repository.Object, BuildSecurityAccessor(), aggregator.Object, Mock.Of<IAIConversationAccessService>(), TestAttachmentGuard.Unused(), new Mock<ICoreScopeProvider>().Object);

        // Act
        await service.DeleteProjectAsync(projectId);

        // Assert
        repository.Verify(r => r.DeleteAsync(projectId, UserKey, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeleteProjectAsync_WhenConversationsAreFoundAtTheDelete_ThrowsInUseAndPublishesNothing()
    {
        var projectId = Guid.NewGuid();
        var repository = BuildRepositoryForOwnedProject(projectId);
        repository.Setup(r => r.DeleteAsync(projectId, UserKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(AIProjectDeleteResult.InUse);
        var aggregator = new Mock<IEventAggregator>();
        var service = new AIProjectService(repository.Object, BuildSecurityAccessor(), aggregator.Object, Mock.Of<IAIConversationAccessService>(), TestAttachmentGuard.Unused(), new Mock<ICoreScopeProvider>().Object);

        await Should.ThrowAsync<AIProjectInUseException>(() => service.DeleteProjectAsync(projectId));

        aggregator.Verify(x => x.PublishAsync(It.IsAny<AIProjectDeletedNotification>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteProjectAsync_WhenHandedOverInTheMeantime_IsNotFoundAndPublishesNothing()
    {
        var projectId = Guid.NewGuid();
        var repository = BuildRepositoryForOwnedProject(projectId);
        repository.Setup(r => r.DeleteAsync(projectId, UserKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(AIProjectDeleteResult.NotOwner);
        var aggregator = new Mock<IEventAggregator>();
        var service = new AIProjectService(repository.Object, BuildSecurityAccessor(), aggregator.Object, Mock.Of<IAIConversationAccessService>(), TestAttachmentGuard.Unused(), new Mock<ICoreScopeProvider>().Object);

        var exception = await Should.ThrowAsync<InvalidOperationException>(() => service.DeleteProjectAsync(projectId));

        exception.ShouldNotBeOfType<AIProjectInUseException>();
        aggregator.Verify(x => x.PublishAsync(It.IsAny<AIProjectDeletedNotification>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // The stored project as the repository would see it inside the write scope.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SaveProjectAsync_WhenHandedOverOrDeletedInTheMeantime_IsNotFound(bool deleted)
    {
        var projectId = Guid.NewGuid();
        var repository = BuildRepositoryForOwnedProject(projectId);
        repository
            .Setup(r => r.SaveAsync(It.IsAny<AIProject>(), It.IsAny<Action<AIProject?>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AIProject project, Action<AIProject?> reconcile, CancellationToken _) =>
            {
                reconcile(deleted ? null : new AIProject { Id = projectId, UserKey = Guid.NewGuid() });
                return project;
            });
        var service = new AIProjectService(repository.Object, BuildSecurityAccessor(), Mock.Of<IEventAggregator>(), Mock.Of<IAIConversationAccessService>(), TestAttachmentGuard.Unused(), new Mock<ICoreScopeProvider>().Object);

        await Should.ThrowAsync<InvalidOperationException>(
            () => service.SaveProjectAsync(new AIProject { Id = projectId, Name = "Docs", Instructions = "Mine" }));
    }

    private static Mock<IAIProjectRepository> BuildRepositoryForOwnedProject(Guid projectId)
    {
        var repository = new Mock<IAIProjectRepository>();
        repository
            .Setup(r => r.GetByIdAsync(projectId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIProject { Id = projectId, Name = "Docs", UserKey = UserKey });
        return repository;
    }

    private static IBackOfficeSecurityAccessor BuildSecurityAccessor()
    {
        var user = new Mock<IUser>();
        user.Setup(x => x.Key).Returns(UserKey);
        var security = new Mock<IBackOfficeSecurity>();
        security.Setup(x => x.CurrentUser).Returns(user.Object);
        var accessor = new Mock<IBackOfficeSecurityAccessor>();
        accessor.Setup(x => x.BackOfficeSecurity).Returns(security.Object);
        return accessor.Object;
    }
}
