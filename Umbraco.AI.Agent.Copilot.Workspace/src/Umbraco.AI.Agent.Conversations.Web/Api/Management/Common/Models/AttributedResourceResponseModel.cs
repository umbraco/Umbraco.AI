using Umbraco.AI.Web.Api.Management.Context.Models;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Common.Models;

/// <summary>
/// A resource attached to a conversation or project, with who attached it.
/// </summary>
public sealed class AttributedResourceResponseModel : ContextResourceModel
{
    /// <summary>The user who attached it. Null on one from before this was recorded, which counts as the owner's.</summary>
    public Guid? AddedByUserKey { get; set; }

    /// <summary>That user's display name, resolved at request time.</summary>
    public string? AddedByName { get; set; }

    internal static AttributedResourceResponseModel From(ContextResourceModel resource)
        => resource as AttributedResourceResponseModel ?? new AttributedResourceResponseModel
        {
            Id = resource.Id,
            ResourceTypeId = resource.ResourceTypeId,
            Name = resource.Name,
            Description = resource.Description,
            SortOrder = resource.SortOrder,
            Settings = resource.Settings,
            InjectionMode = resource.InjectionMode,
        };
}
