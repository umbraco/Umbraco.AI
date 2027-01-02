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

/// <summary>What a saved project says changed for its members.</summary>
public class AIProjectServiceNotificationTests
{
    private static readonly Guid UserKey = Guid.NewGuid();

    private readonly Guid _project = Guid.NewGuid();
    private readonly Guid _context = Guid.NewGuid();
    private readonly Mock<IAIProjectRepository> _repository = new();
    private readonly List<AIProjectSavedNotification> _saved = [];

    public AIProjectServiceNotificationTests()
    {
        _repository.Setup(r => r.GetByIdAsync(_project, It.IsAny<CancellationToken>())).ReturnsAsync(() => Stored());
        _repository
            .Setup(r => r.SaveAsync(It.IsAny<AIProject>(), It.IsAny<Action<AIProject?>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AIProject project, Action<AIProject?> reconcile, CancellationToken _) =>
            {
                reconcile(Stored());
                return project;
            });
        _repository
            .Setup(r => r.UpdateAttachmentsAsync(
                _project, UserKey, It.IsAny<Action<AIProject>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, Guid _, Action<AIProject> apply, CancellationToken _) =>
            {
                var stored = Stored();
                apply(stored);
                return stored;
            });
    }

    [Theory]
    [InlineData("name", (int)AIProjectSaveChange.Name)]
    [InlineData("attachments", (int)AIProjectSaveChange.Attachments)]
    [InlineData("description", (int)AIProjectSaveChange.None)]
    [InlineData("instructions", (int)AIProjectSaveChange.None)]
    public async Task SaveProjectAsync_SaysWhatMembersNoLongerSee(string edit, int expected)
    {
        var project = Stored();
        switch (edit)
        {
            case "name":
                project.Name = "Handbook";
                break;
            case "attachments":
                project.ContextIds = [];
                break;
            case "description":
                project.Description = "Another";
                break;
            default:
                project.Instructions = "Another";
                break;
        }

        await Service().SaveProjectAsync(project);

        ((int)_saved.Single().Change).ShouldBe(expected);
    }

    [Theory]
    [InlineData(true, (int)AIProjectSaveChange.Attachments)]
    [InlineData(false, (int)AIProjectSaveChange.None)]
    public async Task UpdateProjectAttachmentsAsync_SaysWhetherTheyChanged(bool removes, int expected)
    {
        await Service().UpdateProjectAttachmentsAsync(_project, removes ? [] : [_context], []);

        ((int)_saved.Single().Change).ShouldBe(expected);
    }

    private AIProject Stored()
        => new() { Id = _project, Name = "Docs", UserKey = UserKey, ContextIds = [_context] };

    private AIProjectService Service()
    {
        var aggregator = new Mock<IEventAggregator>();
        aggregator
            .Setup(x => x.PublishAsync(It.IsAny<AIProjectSavedNotification>(), It.IsAny<CancellationToken>()))
            .Callback((AIProjectSavedNotification n, CancellationToken _) => _saved.Add(n))
            .Returns(Task.CompletedTask);

        var user = new Mock<IUser>();
        user.Setup(x => x.Key).Returns(UserKey);
        var security = new Mock<IBackOfficeSecurity>();
        security.Setup(x => x.CurrentUser).Returns(user.Object);
        var accessor = new Mock<IBackOfficeSecurityAccessor>();
        accessor.Setup(x => x.BackOfficeSecurity).Returns(security.Object);

        var access = new Mock<IAIConversationAccessService>();
        access.Setup(a => a.GetProjectAccessAsync(_project, UserKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(AIConversationAccessLevel.Owner);

        return new AIProjectService(
            _repository.Object,
            accessor.Object,
            aggregator.Object,
            access.Object,
            TestAttachmentGuard.Unused(),
            new Mock<ICoreScopeProvider>().Object);
    }
}
