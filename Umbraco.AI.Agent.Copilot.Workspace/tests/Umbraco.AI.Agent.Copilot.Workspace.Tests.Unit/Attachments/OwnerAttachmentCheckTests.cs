using Shouldly;

using Umbraco.AI.Agent.Conversations.Core;
using Umbraco.AI.Agent.Conversations.Core.Attachments;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;

using Xunit;

using static Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Attachments.AttachmentServiceFixture;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Attachments;

/// <summary>
/// Feature: nobody attaches what they can't use themselves, the owner included, and what is already
/// attached keeps saving.
/// </summary>
public class OwnerAttachmentCheckTests
{
    public enum SavePath
    {
        ChatCreate,
        ChatUpdate,
        ChatAttachments,
        ProjectCreate,
        ProjectUpdate,
        ProjectAttachments,
    }

    public enum Item
    {
        Content,
        Media,
        Context,
    }

    private static readonly SavePath[] CreatePaths = [SavePath.ChatCreate, SavePath.ProjectCreate];

    private static readonly SavePath[] UpdatePaths =
        [SavePath.ChatUpdate, SavePath.ChatAttachments, SavePath.ProjectUpdate, SavePath.ProjectAttachments];

    private readonly AttachmentServiceFixture _fixture = new();

    public OwnerAttachmentCheckTests()
    {
        _fixture.Acting = _fixture.Owner;
        _fixture.StoredContexts.Clear();
    }

    public static TheoryData<SavePath, Item> EveryPathAndItem() => Cross(Enum.GetValues<SavePath>(), Enum.GetValues<Item>());

    public static TheoryData<SavePath, Item> EveryUpdatePathAndSource() => Cross(UpdatePaths, [Item.Content, Item.Media]);

    public static TheoryData<SavePath> EveryUpdatePath() => new(UpdatePaths);

    public static TheoryData<SavePath> EveryCreatePath() => new(CreatePaths);

    [Theory]
    [MemberData(nameof(EveryPathAndItem))]
    public async Task Owner_AddingWhatTheyCannotUse_IsRefused(SavePath path, Item item)
    {
        (Guid[] contexts, AIAttachedResource[] resources) = Unusable(item);

        await Should.ThrowAsync<AIAttachmentForbiddenException>(() => Save(path, contexts, resources));
    }

    [Theory]
    [MemberData(nameof(EveryPathAndItem))]
    public async Task Owner_AddingWhatTheyCanUse_IsSaved(SavePath path, Item item)
    {
        (Guid[] contexts, AIAttachedResource[] resources) = Usable(item);

        Saved saved = await Save(path, contexts, resources);

        (saved.ContextIds.Count + saved.Resources.Count).ShouldBe(1);
    }

    [Theory]
    [MemberData(nameof(EveryUpdatePathAndSource))]
    public async Task Owner_PointingAResourceAtWhatTheyCannotRead_IsRefused(SavePath path, Item item)
    {
        AIAttachedResource stored = item == Item.Content ? Content(_fixture.ReadableContent) : Media(_fixture.ReadableMedia);
        _fixture.StoredResources.Add(stored);
        AIAttachedResource changed = item == Item.Content ? Content(Guid.NewGuid()) : Media(Guid.NewGuid());
        changed.Id = stored.Id;

        await Should.ThrowAsync<AIAttachmentForbiddenException>(() => Save(path, [], changed));
    }

    // Stored rows from before attribution: nobody recorded as the contributor, and nothing readable any
    // more (deleted content and media, a deleted context, an uninstalled resource type).
    [Theory]
    [MemberData(nameof(EveryUpdatePath))]
    public async Task Owner_SavingOlderAttachmentsBack_KeepsThemAll(SavePath path)
    {
        var deletedContext = Guid.NewGuid();
        _fixture.StoredContexts.AddRange([deletedContext, _fixture.UnreadableContentContext]);
        _fixture.StoredResources.AddRange(
        [
            Content(Guid.NewGuid()),
            Media(Guid.NewGuid()),
            Resource("uninstalled", """{"a":1}"""),
            Resource(ResourceTypeId, """{"content":"Notes"}"""),
        ]);
        List<AIAttachedResource> sent = _fixture.StoredResources.Select(Copy).Reverse().ToList();
        sent[0].Name = "Renamed";
        sent[1].Description = "Described";

        Saved saved = await Save(path, [_fixture.UnreadableContentContext, deletedContext], [.. sent]);

        (saved.ContextIds.Count + saved.Resources.Count).ShouldBe(6);
    }

    [Theory]
    [MemberData(nameof(EveryUpdatePath))]
    public async Task Owner_RemovingAnAttachmentTheyCannotUse_IsAllowed(SavePath path)
    {
        _fixture.StoredResources.Add(Content(Guid.NewGuid()));

        Saved saved = await Save(path, []);

        saved.Resources.ShouldBeEmpty();
    }

    [Theory]
    [MemberData(nameof(EveryCreatePath))]
    public async Task Owner_CreatingWithSeveralUsableAttachments_SavesThemAll(SavePath path)
    {
        Saved saved = await Save(
            path,
            [_fixture.UsableContext, _fixture.ReadableContentContext],
            Content(_fixture.ReadableContent),
            Media(_fixture.ReadableMedia),
            Resource(ResourceTypeId, """{"content":"Notes"}"""),
            Resource(ResourceTypeId, "{}"),
            Resource("content", "{}"),
            Resource("content", """{"contentId":null}"""),
            Resource("content", """{"contentId":""}"""),
            Resource("media", """{"media":[]}"""),
            Resource(OtherPackageTypeId, """{"source":"crm"}"""));

        (saved.ContextIds.Count + saved.Resources.Count).ShouldBe(11);
    }

    private (Guid[] Contexts, AIAttachedResource[] Resources) Unusable(Item item) => item switch
    {
        Item.Content => ([], [Content(Guid.NewGuid())]),
        Item.Media => ([], [Media(Guid.NewGuid())]),
        _ => ([_fixture.UnreadableContentContext], []),
    };

    private (Guid[] Contexts, AIAttachedResource[] Resources) Usable(Item item) => item switch
    {
        Item.Content => ([], [Content(_fixture.ReadableContent)]),
        Item.Media => ([], [Media(_fixture.ReadableMedia)]),
        _ => ([_fixture.ReadableContentContext], []),
    };

    private async Task<Saved> Save(SavePath path, Guid[] contexts, params AIAttachedResource[] resources)
    {
        switch (path)
        {
            case SavePath.ChatCreate:
                return Of(await _fixture.ConversationService.CreateConversationAsync(Chat(Guid.Empty, contexts, resources)));
            case SavePath.ChatUpdate:
                await _fixture.ConversationService.UpdateConversationAsync(Chat(_fixture.ConversationId, contexts, resources));
                return Of(_fixture.Saved!);
            case SavePath.ChatAttachments:
                return Of(await _fixture.ConversationService.UpdateConversationAttachmentsAsync(
                    _fixture.ConversationId, contexts, resources));
            case SavePath.ProjectCreate:
                return Of(await _fixture.ProjectService.SaveProjectAsync(Project(Guid.Empty, contexts, resources)));
            case SavePath.ProjectUpdate:
                return Of(await _fixture.ProjectService.SaveProjectAsync(Project(_fixture.ProjectId, contexts, resources)));
            default:
                return Of(await _fixture.ProjectService.UpdateProjectAttachmentsAsync(_fixture.ProjectId, contexts, resources));
        }
    }

    private static AIConversation Chat(Guid id, Guid[] contexts, AIAttachedResource[] resources)
        => new() { Id = id, Title = "New title", ContextIds = contexts, Resources = resources.ToList() };

    private static AIProject Project(Guid id, Guid[] contexts, AIAttachedResource[] resources)
        => new() { Id = id, Name = "New name", ContextIds = contexts, Resources = resources.ToList() };

    private static Saved Of(AIConversation conversation) => new(conversation.ContextIds, conversation.Resources);

    private static Saved Of(AIProject project) => new(project.ContextIds, project.Resources);

    private static TheoryData<SavePath, Item> Cross(SavePath[] paths, Item[] items)
    {
        var data = new TheoryData<SavePath, Item>();
        foreach (SavePath path in paths)
        {
            foreach (Item item in items)
            {
                data.Add(path, item);
            }
        }

        return data;
    }

    private sealed record Saved(IList<Guid> ContextIds, IList<AIAttachedResource> Resources);
}
