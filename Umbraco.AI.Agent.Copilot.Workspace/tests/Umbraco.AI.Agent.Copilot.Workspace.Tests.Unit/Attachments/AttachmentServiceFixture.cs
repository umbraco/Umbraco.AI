using Moq;

using Umbraco.AI.Agent.Conversations.Core;
using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Attachments;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;
using Umbraco.AI.Agent.Core.FileStore;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.EditableModels;
using Umbraco.AI.Core.Tools.Umbraco;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Attachments;

// One chat and one project owned by Owner, with Member as a collaborator on both, over mocked
// repositories. A write sees StoredContexts as they are at that moment, which a test can change between
// the service's read and its write.
internal sealed class AttachmentServiceFixture
{
    public Guid Owner { get; } = Guid.NewGuid();

    public Guid Member { get; } = Guid.NewGuid();

    public Guid ConversationId { get; } = Guid.NewGuid();

    public Guid ProjectId { get; } = Guid.NewGuid();

    public Guid OwnersContext { get; } = Guid.NewGuid();

    public Guid UsableContext { get; } = Guid.NewGuid();

    public List<Guid> StoredContexts { get; }

    public Guid? StoredProjectId { get; set; }

    public Guid Acting { get; set; }

    public AIConversation? Saved { get; private set; }

    public AIProject? SavedProject { get; private set; }

    public const string ResourceTypeId = "text";

    // Set to have the owner change between the service's read and its write.
    public Guid? StoredOwnerAtWrite { get; set; }

    public AIConversationAccessLevel MemberProjectAccess { get; set; } = AIConversationAccessLevel.Collaborator;

    public Mock<IAIConversationRepository> Conversations { get; } = new();

    public Mock<IAIProjectRepository> Projects { get; } = new();

    public Mock<IAIConversationAccessService> Access { get; } = new();

    public AttachmentServiceFixture()
    {
        Acting = Member;
        StoredContexts = [OwnersContext];

        Conversations.Setup(r => r.GetByIdAsync(ConversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => StoredConversation());
        Conversations.Setup(r => r.CreateAsync(It.IsAny<AIConversation>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AIConversation c, CancellationToken _) => Saved = c);
        Conversations.Setup(r => r.UpdateAsync(
                It.IsAny<AIConversation>(), It.IsAny<Action<AIConversation>>(), It.IsAny<CancellationToken>()))
            .Returns((AIConversation c, Action<AIConversation> reconcile, CancellationToken _) =>
            {
                AIConversation stored = StoredConversation();
                stored.UserKey = StoredOwnerAtWrite ?? stored.UserKey;
                reconcile(stored);
                Saved = c;
                return Task.CompletedTask;
            });
        Conversations.Setup(r => r.UpdateAttachmentsAsync(
                ConversationId, It.IsAny<Guid>(), It.IsAny<Action<AIConversation>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, Guid _, Action<AIConversation> apply, CancellationToken _) =>
            {
                AIConversation stored = StoredConversation();
                apply(stored);
                return Saved = stored;
            });

        Projects.Setup(r => r.GetByIdAsync(ProjectId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => StoredProject());
        Projects.Setup(r => r.UpdateAttachmentsAsync(ProjectId, It.IsAny<Guid>(), It.IsAny<Action<AIProject>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, Guid _, Action<AIProject> apply, CancellationToken _) =>
            {
                AIProject stored = StoredProject();
                apply(stored);
                return SavedProject = stored;
            });
        Projects.Setup(r => r.SaveAsync(It.IsAny<AIProject>(), It.IsAny<Action<AIProject?>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AIProject p, Action<AIProject?> reconcile, CancellationToken _) =>
            {
                reconcile(p.Id == ProjectId ? StoredProject() : null);
                return SavedProject = p;
            });

        Access.Setup(a => a.GetProjectAccessAsync(ProjectId, Owner, It.IsAny<CancellationToken>()))
            .ReturnsAsync(AIConversationAccessLevel.Owner);
        Access.Setup(a => a.GetProjectAccessAsync(ProjectId, Member, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => MemberProjectAccess);
        Access.Setup(a => a.GetConversationAccessAsync(ConversationId, Member, It.IsAny<CancellationToken>()))
            .ReturnsAsync(AIConversationAccessLevel.Collaborator);
    }

    public AIConversationService ConversationService
        => new(
            Conversations.Object,
            Mock.Of<IAIFileStore>(),
            Accessor(),
            Mock.Of<IEventAggregator>(),
            ResentTurnFixtures.Repairer(Conversations.Object),
            Access.Object,
            new AIHeldMemoryRedactor(Mock.Of<IAIMemoryService>()),
            Guard());

    public AIProjectService ProjectService
        => new(Projects.Object, Accessor(), Mock.Of<IEventAggregator>(), Access.Object, Guard());

    private AIConversation StoredConversation() => new()
    {
        Id = ConversationId,
        UserKey = Owner,
        Title = "Stored title",
        ProjectId = StoredProjectId,
        ContextIds = StoredContexts.ToList(),
    };

    private AIProject StoredProject() => new()
    {
        Id = ProjectId,
        UserKey = Owner,
        Name = "Stored name",
        Instructions = "Stored instructions",
        ContextIds = StoredContexts.ToList(),
    };

    private AIAttachmentAccessGuard Guard()
    {
        var contexts = new Mock<IAIContextService>();
        contexts.Setup(c => c.GetContextAsync(UsableContext, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIContext(UsableContext) { Alias = "c", Name = "C" });

        return new AIAttachmentAccessGuard(
            contexts.Object,
            new AIContextResourceTypeCollection(() => [ResourceType()]),
            Mock.Of<IAIEditableModelResolver>(),
            Mock.Of<IUmbracoReadAuthorizer>());
    }

    private static IAIContextResourceType ResourceType()
    {
        var type = new Mock<IAIContextResourceType>();
        type.SetupGet(t => t.Id).Returns(ResourceTypeId);
        return type.Object;
    }

    private IBackOfficeSecurityAccessor Accessor()
    {
        var user = new Mock<IUser>();
        user.Setup(u => u.Key).Returns(() => Acting);
        var security = new Mock<IBackOfficeSecurity>();
        security.Setup(s => s.CurrentUser).Returns(user.Object);
        var accessor = new Mock<IBackOfficeSecurityAccessor>();
        accessor.Setup(a => a.BackOfficeSecurity).Returns(security.Object);
        return accessor.Object;
    }
}
