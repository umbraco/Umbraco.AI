namespace Umbraco.AI.Agent.Conversations.Core.Attachments;

/// <summary>
/// The attachments of a conversation or a project: context ids with who attached each, and resources.
/// </summary>
internal sealed record AIAttachmentSet(
    IList<Guid> ContextIds,
    IDictionary<Guid, Guid> ContextAddedBy,
    IList<AIAttachedResource> Resources)
{
    public static AIAttachmentSet Empty => new([], new Dictionary<Guid, Guid>(), []);
}
