namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Models;

/// <summary>
/// API response model for one row of the projects shared with the acting user
/// (<c>GET /projects/shared-with-me</c>).
/// </summary>
public sealed class SharedProjectResponseModel
{
    /// <summary>The shared project's id.</summary>
    public Guid Id { get; set; }

    /// <summary>The project's name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The project owner's display name, resolved at request time.</summary>
    public string OwnerName { get; set; } = string.Empty;

    /// <summary>The acting user's role — <c>"Live"</c> (read only) or <c>"Collaborative"</c>.</summary>
    public string ScopeMode { get; set; } = string.Empty;
}
