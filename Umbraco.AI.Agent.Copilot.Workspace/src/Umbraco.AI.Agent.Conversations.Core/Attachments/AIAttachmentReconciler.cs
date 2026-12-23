using System.Text.Json;
using System.Text.Json.Nodes;

namespace Umbraco.AI.Agent.Conversations.Core.Attachments;

/// <summary>
/// Turns a requested set of attachments into the one to store: it decides who added each item from the
/// stored record and the acting user (never from the request), and refuses changes the acting user may not
/// make. A stored item with no contributor counts as the owner's.
/// </summary>
internal static class AIAttachmentReconciler
{
    /// <summary>
    /// Reconciles <paramref name="requested"/> against <paramref name="stored"/>. Run it against the stored
    /// entity inside the write scope, so the check and the write can't be separated.
    /// </summary>
    /// <param name="stored">What is stored now, or null on create.</param>
    /// <param name="requested">The full lists the caller wants. Its resource instances are updated.</param>
    /// <param name="actingUserKey">The user making the change.</param>
    /// <param name="ownerKey">The owner of the conversation or project.</param>
    /// <param name="vetted">
    /// What the acting user was checked as allowed to use. Nobody, the owner included, can add or retarget
    /// anything outside it. Null means nothing was checked.
    /// </param>
    /// <exception cref="AIAttachmentForbiddenException">The acting user may not make this change.</exception>
    public static AIAttachmentSet Reconcile(
        AIAttachmentSet? stored,
        AIAttachmentSet requested,
        Guid actingUserKey,
        Guid ownerKey,
        AIVettedAttachments? vetted = null)
    {
        stored ??= AIAttachmentSet.Empty;
        var isOwner = actingUserKey == ownerKey;

        var contextIds = requested.ContextIds.Distinct().ToList();
        var contextAddedBy = new Dictionary<Guid, Guid>();
        var storedContextIds = stored.ContextIds.ToHashSet();

        foreach (Guid contextId in contextIds)
        {
            if (storedContextIds.Contains(contextId))
            {
                if (stored.ContextAddedBy.TryGetValue(contextId, out Guid contributor))
                {
                    contextAddedBy[contextId] = contributor;
                }

                continue;
            }

            if (vetted?.ContextIds.Contains(contextId) != true)
            {
                throw AIAttachmentForbiddenException.NotUsable();
            }

            contextAddedBy[contextId] = actingUserKey;
        }

        if (!isOwner && storedContextIds.Except(contextIds)
                .Any(id => !stored.ContextAddedBy.TryGetValue(id, out Guid contributor) || contributor != actingUserKey))
        {
            throw AIAttachmentForbiddenException.NotTheirs();
        }

        var storedResources = stored.Resources.ToDictionary(r => r.Id);
        var resources = new List<AIAttachedResource>();
        var seen = new HashSet<Guid>();

        foreach (AIAttachedResource resource in requested.Resources)
        {
            if (resource.Id != Guid.Empty && !seen.Add(resource.Id))
            {
                continue;
            }

            if (!storedResources.TryGetValue(resource.Id, out AIAttachedResource? existing))
            {
                if (vetted?.Resources.Contains(resource) != true)
                {
                    throw AIAttachmentForbiddenException.NotUsable();
                }

                if (!isOwner)
                {
                    // A member doesn't choose the id: one matching a context's resource would replace it in a run.
                    resource.Id = Guid.NewGuid();
                }

                resource.AddedByUserKey = actingUserKey;
                resources.Add(resource);
                continue;
            }

            if (!isOwner && existing.AddedByUserKey != actingUserKey)
            {
                if (!IsUnchanged(existing, resource))
                {
                    throw AIAttachmentForbiddenException.NotTheirs();
                }

                // The stored record is kept as it is, its place in the list included.
                resources.Add(existing);
                continue;
            }

            if (!HasSameSource(existing, resource) && vetted?.Resources.Contains(resource) != true)
            {
                throw AIAttachmentForbiddenException.NotUsable();
            }

            resource.AddedByUserKey = existing.AddedByUserKey;
            resources.Add(resource);
        }

        if (!isOwner && stored.Resources.Any(r => !seen.Contains(r.Id) && r.AddedByUserKey != actingUserKey))
        {
            throw AIAttachmentForbiddenException.NotTheirs();
        }

        return new AIAttachmentSet(contextIds, contextAddedBy, resources);
    }

    /// <summary>Whether two sets hold the same items, unchanged. Who added them isn't compared.</summary>
    public static bool AreSame(AIAttachmentSet first, AIAttachmentSet second)
        => first.ContextIds.SequenceEqual(second.ContextIds)
            && first.Resources.Count() == second.Resources.Count()
            && first.Resources.OrderBy(r => r.Id).Zip(second.Resources.OrderBy(r => r.Id))
                .All(p => p.First.Id == p.Second.Id
                    && p.First.SortOrder == p.Second.SortOrder
                    && IsUnchanged(p.First, p.Second));

    /// <summary>
    /// Whether two versions of a resource would read the same thing: the same type and settings.
    /// </summary>
    public static bool HasSameSource(AIAttachedResource stored, AIAttachedResource requested)
        => string.Equals(stored.ResourceTypeId, requested.ResourceTypeId, StringComparison.OrdinalIgnoreCase)
            && JsonNode.DeepEquals(ToJson(stored.Settings), ToJson(requested.Settings));

    // SortOrder is left out: removing one item renumbers the others.
    private static bool IsUnchanged(AIAttachedResource stored, AIAttachedResource requested)
        => HasSameSource(stored, requested)
            && (stored.Name ?? string.Empty) == (requested.Name ?? string.Empty)
            && (stored.Description ?? string.Empty) == (requested.Description ?? string.Empty)
            && stored.InjectionMode == requested.InjectionMode;

    private static JsonNode? ToJson(object? settings)
        => JsonSerializer.SerializeToNode(settings, JsonSerializerOptions.Web);
}
