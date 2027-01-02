using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Core.FileStore;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Security;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

/// <summary>
/// Tests for the conversation lifecycle notifications published by <see cref="AIConversationService"/>
/// (Saving/Saved on create and update, Deleting/Deleted on delete). Archiving is a field toggle on
/// update and so flows through the same Saving/Saved path.
/// </summary>
public class AIConversationServiceNotificationTests
{
    private static readonly Guid UserKey = Guid.NewGuid();

    [Fact]
    public async Task CreateConversationAsync_PublishesSavedAfterCreate()
    {
        // Arrange
        var (service, repository, aggregator, _) = BuildService();
        var conversation = new AIConversation { Id = Guid.NewGuid() };
        repository
            .Setup(r => r.CreateAsync(It.IsAny<AIConversation>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);

        // Act
        await service.CreateConversationAsync(conversation);

        // Assert
        aggregator.Verify(x => x.PublishAsync(It.IsAny<AIConversationSavedNotification>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateConversationAsync_WhenSavingCancelled_ThrowsAndDoesNotCreate()
    {
        // Arrange
        var (service, repository, aggregator, _) = BuildService();
        aggregator
            .Setup(x => x.PublishAsync(It.IsAny<AIConversationSavingNotification>(), It.IsAny<CancellationToken>()))
            .Callback<AIConversationSavingNotification, CancellationToken>((n, _) => n.Cancel = true)
            .Returns(Task.CompletedTask);

        // Act / Assert
        var ex = await Should.ThrowAsync<InvalidOperationException>(
            () => service.CreateConversationAsync(new AIConversation { Id = Guid.NewGuid() }));
        ex.Message.ShouldContain("cancelled");
        repository.Verify(r => r.CreateAsync(It.IsAny<AIConversation>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteConversationAsync_WhenDeletingCancelled_ThrowsAndDoesNotDelete()
    {
        // Arrange
        var conversationId = Guid.NewGuid();
        var (service, repository, aggregator, fileStore) = BuildService();
        repository
            .Setup(r => r.GetByIdAsync(conversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIConversation { Id = conversationId, UserKey = UserKey });
        aggregator
            .Setup(x => x.PublishAsync(It.IsAny<AIConversationDeletingNotification>(), It.IsAny<CancellationToken>()))
            .Callback<AIConversationDeletingNotification, CancellationToken>((n, _) => n.Cancel = true)
            .Returns(Task.CompletedTask);

        // Act / Assert
        var ex = await Should.ThrowAsync<InvalidOperationException>(() => service.DeleteConversationAsync(conversationId));
        ex.Message.ShouldContain("cancelled");
        repository.Verify(
            r => r.DeleteAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        fileStore.Verify(f => f.CleanupThreadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("title", (int)AIConversationSaveChange.Title)]
    [InlineData("agent", (int)AIConversationSaveChange.None)]
    public async Task UpdateConversationAsync_SaysWhatListsNoLongerShow(string edit, int expected)
    {
        var conversationId = Guid.NewGuid();
        var (service, repository, aggregator, _) = BuildService();
        repository
            .Setup(r => r.GetByIdAsync(conversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new AIConversation { Id = conversationId, UserKey = UserKey, Title = "Plan" });
        var saved = SavedNotifications(aggregator);
        var update = new AIConversation
        {
            Id = conversationId,
            Title = edit == "title" ? "Another plan" : "Plan",
            AgentIdOrAlias = edit == "agent" ? "writer" : null,
        };
        repository
            .Setup(r => r.UpdateAsync(
                update, UserKey, It.IsAny<Action<AIConversation>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await service.UpdateConversationAsync(update);

        ((int)saved.Single().Change).ShouldBe(expected);
    }

    [Theory]
    [InlineData(true, false, (int)AIConversationSaveChange.Moved)]
    [InlineData(false, true, (int)AIConversationSaveChange.Moved)]
    [InlineData(true, true, (int)AIConversationSaveChange.Moved)]
    public async Task UpdateConversationAsync_SaysItMovedAndGivesHandlersWhatWasStored(bool from, bool to, int expected)
    {
        var conversationId = Guid.NewGuid();
        var access = new Mock<IAIConversationAccessService>();
        access.Setup(a => a.GetProjectAccessAsync(It.IsAny<Guid>(), UserKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(AIConversationAccessLevel.Owner);
        var (service, repository, aggregator, _) = BuildService(access.Object);
        Guid? oldProject = from ? Guid.NewGuid() : null;
        repository
            .Setup(r => r.GetByIdAsync(conversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new AIConversation
            {
                Id = conversationId,
                UserKey = UserKey,
                Title = "Plan",
                ProjectId = oldProject,
            });
        repository
            .Setup(r => r.IsProjectConversationOwnerAsync(
                It.IsAny<Guid>(), UserKey, UserKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        AIConversation? stored = null;
        aggregator
            .Setup(x => x.PublishAsync(It.IsAny<AIConversationSavingNotification>(), It.IsAny<CancellationToken>()))
            .Callback((AIConversationSavingNotification n, CancellationToken _) => stored = n.Stored)
            .Returns(Task.CompletedTask);
        var saved = SavedNotifications(aggregator);
        var update = new AIConversation { Id = conversationId, Title = "Plan", ProjectId = to ? Guid.NewGuid() : null };

        await service.UpdateConversationAsync(update);

        ((int)saved.Single().Change).ShouldBe(expected);
        stored.ShouldNotBeNull().ProjectId.ShouldBe(oldProject);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task UpdateConversationAsync_SaysItWasArchivedOrRestoredForEveryone(bool before, bool after)
    {
        var conversationId = Guid.NewGuid();
        var (service, repository, aggregator, _) = BuildService();
        repository
            .Setup(r => r.GetByIdAsync(conversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new AIConversation
            {
                Id = conversationId,
                UserKey = UserKey,
                IsArchived = before,
                IsArchivedForEveryone = before,
            });
        var saved = SavedNotifications(aggregator);
        var update = new AIConversation { Id = conversationId, IsArchived = after };
        repository
            .Setup(r => r.UpdateAsync(update, UserKey, It.IsAny<Action<AIConversation>>(), It.IsAny<CancellationToken>()))
            .Callback(() => update.IsArchivedForEveryone = after)
            .Returns(Task.CompletedTask);

        await service.UpdateConversationAsync(update);

        saved.Single().Change.ShouldBe(AIConversationSaveChange.Archived);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UpdateConversationAsync_WithTheArchiveLeftOut_ShowsHandlersTheStoredOne(bool handlerChangesIt)
    {
        var conversationId = Guid.NewGuid();
        var (service, repository, aggregator, _) = BuildService();
        repository
            .Setup(r => r.GetByIdAsync(conversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new AIConversation
            {
                Id = conversationId,
                UserKey = UserKey,
                IsArchived = true,
                IsArchivedForEveryone = true,
            });
        bool? seen = null;
        aggregator
            .Setup(x => x.PublishAsync(It.IsAny<AIConversationSavingNotification>(), It.IsAny<CancellationToken>()))
            .Callback((AIConversationSavingNotification n, CancellationToken _) =>
            {
                seen = n.Entity.IsArchived;
                n.Entity.IsArchived = !handlerChangesIt;
            })
            .Returns(Task.CompletedTask);
        var update = new AIConversation { Id = conversationId, KeepsStoredArchive = true };

        await service.UpdateConversationAsync(update);

        (seen, update.KeepsStoredArchive).ShouldBe((true, !handlerChangesIt));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SetConversationArchivedForEveryoneAsync_SaysSoOnlyWhenItChanged(bool wasArchived)
    {
        var conversationId = Guid.NewGuid();
        var access = new Mock<IAIConversationAccessService>();
        access.Setup(a => a.GetConversationAccessAsync(conversationId, UserKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(AIConversationAccessLevel.Owner);
        var (service, repository, aggregator, _) = BuildService(access.Object);
        repository
            .Setup(r => r.GetByIdAsync(conversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIConversation
            {
                Id = conversationId,
                UserKey = UserKey,
                IsArchivedForEveryone = wasArchived,
            });
        repository
            .Setup(r => r.SetArchivedForEveryoneAsync(conversationId, UserKey, true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        var saved = SavedNotifications(aggregator);

        await service.SetConversationArchivedForEveryoneAsync(conversationId, true);

        saved.Select(n => n.Change).ShouldBe(wasArchived ? [] : [AIConversationSaveChange.Archived]);
    }

    // Guard for R25 and R26: a pin or a "just me" archive is nobody else's business.
    [Theory]
    [InlineData("pin")]
    [InlineData("archive for me")]
    public async Task APersonalPinOrArchivePublishesNothing(string action)
    {
        var conversationId = Guid.NewGuid();
        var access = new Mock<IAIConversationAccessService>();
        access.Setup(a => a.GetConversationAccessAsync(conversationId, UserKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(AIConversationAccessLevel.Collaborator);
        var (service, _, aggregator, _) = BuildService(access.Object);

        if (action == "pin")
        {
            await service.SetConversationPinnedAsync(conversationId, true);
        }
        else
        {
            await service.SetConversationArchivedForMeAsync(conversationId, true);
        }

        aggregator.Invocations.ShouldBeEmpty();
    }

    [Fact]
    public async Task CreateConversationAsync_WhenTheClientGoesAfterTheWrite_StillAnnouncesTheFirstSave()
    {
        var (service, repository, aggregator, _) = BuildService();
        using var request = new CancellationTokenSource();
        var conversation = new AIConversation { Id = Guid.NewGuid() };
        repository
            .Setup(r => r.CreateAsync(It.IsAny<AIConversation>(), It.IsAny<CancellationToken>()))
            .Callback(request.Cancel)
            .ReturnsAsync(conversation);
        var saved = SavedNotifications(aggregator);

        await service.CreateConversationAsync(conversation, request.Token);

        saved.Single().Change.ShouldBe(AIConversationSaveChange.Created);
        aggregator.Verify(x => x.PublishAsync(It.IsAny<AIConversationSavedNotification>(), CancellationToken.None));
    }

    [Fact]
    public async Task DeleteConversationAsync_WhenTheClientGoesAfterTheDelete_StillAnnouncesIt()
    {
        var conversationId = Guid.NewGuid();
        var (service, repository, aggregator, _) = BuildService();
        using var request = new CancellationTokenSource();
        repository
            .Setup(r => r.GetByIdAsync(conversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIConversation { Id = conversationId, UserKey = UserKey });
        repository
            .Setup(r => r.DeleteAsync(conversationId, UserKey, It.IsAny<CancellationToken>()))
            .Callback(request.Cancel)
            .ReturnsAsync(true);

        await service.DeleteConversationAsync(conversationId, request.Token);

        aggregator.Verify(x => x.PublishAsync(It.IsAny<AIConversationDeletedNotification>(), CancellationToken.None));
    }

    [Fact]
    public async Task DeleteConversationAsync_WhenTheFilesCannotBeCleanedUp_StillAnnouncesTheDelete()
    {
        var conversationId = Guid.NewGuid();
        var (service, repository, aggregator, fileStore) = BuildService();
        repository
            .Setup(r => r.GetByIdAsync(conversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIConversation { Id = conversationId, UserKey = UserKey });
        repository
            .Setup(r => r.DeleteAsync(conversationId, UserKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        fileStore
            .Setup(f => f.CleanupThreadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new IOException("Locked"));

        await Should.ThrowAsync<IOException>(() => service.DeleteConversationAsync(conversationId));

        aggregator.Verify(x => x.PublishAsync(It.IsAny<AIConversationDeletedNotification>(), CancellationToken.None));
    }

    private static List<AIConversationSavedNotification> SavedNotifications(Mock<IEventAggregator> aggregator)
    {
        var saved = new List<AIConversationSavedNotification>();
        aggregator
            .Setup(x => x.PublishAsync(It.IsAny<AIConversationSavedNotification>(), It.IsAny<CancellationToken>()))
            .Callback((AIConversationSavedNotification n, CancellationToken _) => saved.Add(n))
            .Returns(Task.CompletedTask);
        return saved;
    }

    private static (AIConversationService Service, Mock<IAIConversationRepository> Repository, Mock<IEventAggregator> Aggregator, Mock<IAIFileStore> FileStore) BuildService(
        IAIConversationAccessService? access = null)
    {
        var repository = new Mock<IAIConversationRepository>();
        var fileStore = new Mock<IAIFileStore>();
        var aggregator = new Mock<IEventAggregator>();

        var user = new Mock<IUser>();
        user.Setup(x => x.Key).Returns(UserKey);
        var security = new Mock<IBackOfficeSecurity>();
        security.Setup(x => x.CurrentUser).Returns(user.Object);
        var accessor = new Mock<IBackOfficeSecurityAccessor>();
        accessor.Setup(x => x.BackOfficeSecurity).Returns(security.Object);

        var service = new AIConversationService(repository.Object, fileStore.Object, accessor.Object, aggregator.Object, ResentTurnFixtures.Repairer(repository.Object), access ?? Mock.Of<IAIConversationAccessService>(), TestRedactor.Create(), TestAttachmentGuard.Unused(), TestRunLock.Free(), new Mock<ICoreScopeProvider>().Object);
        return (service, repository, aggregator, fileStore);
    }
}
