namespace Umbraco.AI.Agent.Conversations.Core.Attachments;

/// <summary>
/// The new or changed attachments that a non-owner was checked as allowed to use. Resources are matched
/// by instance.
/// </summary>
internal sealed class AIVettedAttachments
{
    public HashSet<Guid> ContextIds { get; } = [];

    public HashSet<AIAttachedResource> Resources { get; } = new(ReferenceEqualityComparer.Instance);
}
