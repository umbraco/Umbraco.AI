using System.Text.Json;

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
using Umbraco.AI.Core.Contexts.ResourceTypes.BuiltIn;
using Umbraco.AI.Core.EditableModels;
using Umbraco.AI.Core.Tools.Umbraco;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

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

    // A type another package registers: it resolves whenever it is installed.
    public const string OtherPackageTypeId = "other-package";

    // What the stored chat and project already have attached.
    public List<AIAttachedResource> StoredResources { get; } = [];

    // The only content and media the acting user can read, whoever they are.
    public Guid ReadableContent { get; } = Guid.NewGuid();

    public Guid ReadableMedia { get; } = Guid.NewGuid();

    // Contexts holding a content resource that is, and isn't, readable.
    public Guid ReadableContentContext { get; } = Guid.NewGuid();

    public Guid UnreadableContentContext { get; } = Guid.NewGuid();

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
                It.IsAny<AIConversation>(), It.IsAny<Guid>(), It.IsAny<Action<AIConversation>>(), It.IsAny<CancellationToken>()))
            .Returns((AIConversation c, Guid _, Action<AIConversation> reconcile, CancellationToken _) =>
            {
                reconcile(StoredConversation());
                Saved = c;
                return Task.CompletedTask;
            });
        Conversations.Setup(r => r.UpdateAttachmentsAsync(
                ConversationId, It.IsAny<Guid>(), It.IsAny<Action<AIConversation, bool>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, Guid actor, Action<AIConversation, bool> apply, CancellationToken _) =>
            {
                AIConversation stored = StoredConversation();
                apply(stored, actor == Owner);
                return Saved = stored;
            });

        Conversations.Setup(r => r.IsProjectConversationOwnerAsync(
                ProjectId, Owner, Owner, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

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
            Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations.TestRedactor.Create(),
            Guard(), Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations.TestRunLock.Free(), new Mock<ICoreScopeProvider>().Object);

    public IEventAggregator ProjectEvents { get; set; } = Mock.Of<IEventAggregator>();

    public AIProjectService ProjectService
        => new(Projects.Object, Accessor(), ProjectEvents, Access.Object, Guard(), new Mock<ICoreScopeProvider>().Object);

    private AIConversation StoredConversation() => new()
    {
        Id = ConversationId,
        UserKey = Owner,
        Title = "Stored title",
        ProjectId = StoredProjectId,
        ContextIds = StoredContexts.ToList(),
        Resources = StoredResources.Select(Copy).ToList(),
    };

    private AIProject StoredProject() => new()
    {
        Id = ProjectId,
        UserKey = Owner,
        Name = "Stored name",
        Instructions = "Stored instructions",
        ContextIds = StoredContexts.ToList(),
        Resources = StoredResources.Select(Copy).ToList(),
    };

    public static AIAttachedResource Content(Guid contentId)
        => Resource("content", $$"""{"contentId":"{{contentId}}"}""");

    public static AIAttachedResource Media(Guid mediaKey)
        => Resource("media", $$"""{"media":[{"mediaKey":"{{mediaKey}}"}]}""");

    public static AIAttachedResource Resource(string typeId, string settings) => new()
    {
        Id = Guid.NewGuid(),
        ResourceTypeId = typeId,
        Name = typeId,
        Settings = JsonDocument.Parse(settings).RootElement.Clone(),
    };

    // A fresh instance with the same id and settings, as a client sends a saved resource back.
    public static AIAttachedResource Copy(AIAttachedResource source) => new()
    {
        Id = source.Id,
        ResourceTypeId = source.ResourceTypeId,
        Name = source.Name,
        Description = source.Description,
        SortOrder = source.SortOrder,
        Settings = source.Settings is null ? null : JsonSerializer.SerializeToElement(source.Settings),
        InjectionMode = source.InjectionMode,
        AddedByUserKey = source.AddedByUserKey,
    };

    private AIAttachmentAccessGuard Guard()
    {
        var contexts = new Mock<IAIContextService>();
        contexts.Setup(c => c.GetContextAsync(UsableContext, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIContext(UsableContext) { Alias = "c", Name = "C" });
        SetUpContext(contexts, ReadableContentContext, ReadableContent);
        SetUpContext(contexts, UnreadableContentContext, Guid.NewGuid());

        var authorizer = new Mock<IUmbracoReadAuthorizer>();
        authorizer.Setup(a => a.CanReadContentAsync(ReadableContent)).ReturnsAsync(true);
        authorizer.Setup(a => a.CanReadMediaAsync(ReadableMedia)).ReturnsAsync(true);

        var resolver = new Mock<IAIEditableModelResolver>();
        SetUpResolver<ContentResourceSettings>(resolver);
        SetUpResolver<MediaResourceSettings>(resolver);
        SetUpResolver<TextResourceSettings>(resolver);

        var infrastructure = new Mock<IAIContextResourceTypeInfrastructure>();
        infrastructure.SetupGet(i => i.ModelResolver).Returns(resolver.Object);

        var otherPackage = ResourceType(OtherPackageTypeId, null);
        otherPackage.Setup(t => t.ResolveDataAsync(It.IsAny<object?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new object());

        IAIContextResourceType[] types =
        [
            new TextResourceType(infrastructure.Object),
            ResourceType("content", typeof(ContentResourceSettings)).Object,
            ResourceType("media", typeof(MediaResourceSettings)).Object,
            otherPackage.Object,
        ];

        return new AIAttachmentAccessGuard(
            contexts.Object,
            new AIContextResourceTypeCollection(() => types),
            resolver.Object,
            authorizer.Object,
            // Every key names something.
            Mock.Of<IEntityService>(e => e.Exists(It.IsAny<Guid>(), It.IsAny<UmbracoObjectTypes>())));
    }

    private static void SetUpContext(Mock<IAIContextService> contexts, Guid contextId, Guid contentId)
        => contexts.Setup(c => c.GetContextAsync(contextId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIContext(contextId)
            {
                Alias = "c",
                Name = "C",
                Resources = [new AIContextResource { ResourceTypeId = "content", Name = "Page", Settings = Content(contentId).Settings }],
            });

    private static void SetUpResolver<TModel>(Mock<IAIEditableModelResolver> resolver)
        where TModel : class, new()
        => resolver.Setup(r => r.ResolveModel<TModel>(It.IsAny<object?>(), null))
            .Returns((object? data, AIEditableModelSchema? _) =>
                ((JsonElement)data!).Deserialize<TModel>(JsonSerializerOptions.Web));

    private static Mock<IAIContextResourceType> ResourceType(string id, Type? settingsType)
    {
        var type = new Mock<IAIContextResourceType>();
        type.SetupGet(t => t.Id).Returns(id);
        type.SetupGet(t => t.SettingsType).Returns(settingsType);
        return type;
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
