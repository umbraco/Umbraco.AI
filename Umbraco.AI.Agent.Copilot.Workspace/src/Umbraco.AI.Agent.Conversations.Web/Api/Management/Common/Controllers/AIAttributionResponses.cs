using Umbraco.AI.Agent.Conversations.Core;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Common.Models;
using Umbraco.AI.Web.Api.Management.Context.Models;
using Umbraco.Cms.Core.Mapping;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Common.Controllers;

/// <summary>
/// Says who attached each context and resource of a conversation or project.
/// </summary>
internal static class AIAttributionResponses
{
    /// <summary>The users whose names <see cref="Contexts"/> and <see cref="Resources"/> need.</summary>
    public static IEnumerable<Guid> UserKeys(
        IDictionary<Guid, Guid> contextAddedBy,
        IEnumerable<AIAttachedResource> resources)
        => contextAddedBy.Values.Concat(resources.Select(r => r.AddedByUserKey).OfType<Guid>());

    /// <summary>An entry for each attached context whose contributor is recorded.</summary>
    public static IReadOnlyList<ContextAttributionResponseModel> Contexts(
        IEnumerable<Guid> contextIds,
        IDictionary<Guid, Guid> contextAddedBy,
        IReadOnlyDictionary<Guid, string> names)
        => contextIds
            .Where(contextAddedBy.ContainsKey)
            .Select(id => new ContextAttributionResponseModel
            {
                ContextId = id,
                AddedByUserKey = contextAddedBy[id],
                AddedByName = names[contextAddedBy[id]],
            })
            .ToList();

    public static IReadOnlyList<AttributedResourceResponseModel> Resources(
        IUmbracoMapper umbracoMapper,
        IEnumerable<AIAttachedResource> resources,
        IReadOnlyDictionary<Guid, string> names)
        => resources
            .Select(resource =>
            {
                var attributed = AttributedResourceResponseModel.From(umbracoMapper.Map<ContextResourceModel>(resource)!);
                attributed.AddedByUserKey = resource.AddedByUserKey;
                attributed.AddedByName = resource.AddedByUserKey is { } key ? names[key] : null;
                return attributed;
            })
            .ToList();
}
