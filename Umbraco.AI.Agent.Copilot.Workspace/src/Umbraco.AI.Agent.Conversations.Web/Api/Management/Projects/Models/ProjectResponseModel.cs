using System.Text.Json.Serialization;

using Umbraco.AI.Agent.Conversations.Web.Api.Management.Common.Models;
using Umbraco.AI.Web.Api.Management.Context.Models;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Models;

/// <summary>
/// API response model for a project (with its referenced contexts and directly-attached resources).
/// </summary>
public sealed class ProjectResponseModel
{
    /// <summary>Unique identifier.</summary>
    public Guid Id { get; set; }

    /// <summary>Display name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Optional description.</summary>
    public string? Description { get; set; }

    /// <summary>Optional custom instructions injected into every chat in the project.</summary>
    public string? Instructions { get; set; }

    /// <summary>Referenced <c>AIContext</c> ids (the "attach a context" mechanism).</summary>
    public IEnumerable<Guid> ContextIds { get; set; } = [];

    /// <summary>Who attached each of <see cref="ContextIds"/>, where that is recorded.</summary>
    public IEnumerable<ContextAttributionResponseModel> ContextAttributions { get; set; } = [];

    /// <summary>Directly-attached resources (the "attach a direct resource" mechanism).</summary>
    [JsonIgnore]
    public IEnumerable<ContextResourceModel> Resources
    {
        get => AttributedResources;
        set => AttributedResources = value.Select(AttributedResourceResponseModel.From).ToList();
    }

    /// <summary><see cref="Resources"/> with who attached each one. Serialized as <c>resources</c>.</summary>
    [JsonPropertyName("resources")]
    public IEnumerable<AttributedResourceResponseModel> AttributedResources { get; set; } = [];

    /// <summary>The name of the project's owner, or "Unknown user".</summary>
    public string OwnerName { get; set; } = string.Empty;

    /// <summary>
    /// Whether the project is shared with anyone. Always <c>false</c> unless <see cref="Access"/> is
    /// <c>"Owner"</c>.
    /// </summary>
    public bool HasActiveShares { get; set; }

    /// <summary>
    /// What the acting user can do with the project: <c>"Owner"</c>, <c>"Collaborator"</c> or <c>"Viewer"</c>.
    /// <c>"None"</c> only in the answer to handing it over and leaving.
    /// </summary>
    public string Access { get; set; } = string.Empty;

    /// <summary>Creation timestamp.</summary>
    public DateTime DateCreated { get; set; }

    /// <summary>Last modification timestamp.</summary>
    public DateTime DateModified { get; set; }
}
