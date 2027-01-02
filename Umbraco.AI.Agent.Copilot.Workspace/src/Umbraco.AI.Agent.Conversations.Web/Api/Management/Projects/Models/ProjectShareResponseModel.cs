namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Models;

/// <summary>
/// API response model for one active recipient of a shared project.
/// </summary>
public sealed class ProjectShareResponseModel
{
    /// <summary>The key (GUID) of the recipient backoffice user.</summary>
    public Guid UserKey { get; set; }

    /// <summary>The recipient's display name, resolved at request time.</summary>
    public string UserName { get; set; } = string.Empty;

    /// <summary>The recipient's role — <c>"Live"</c> (read only) or <c>"Collaborative"</c>.</summary>
    public string ScopeMode { get; set; } = string.Empty;

    /// <summary>When the share was created.</summary>
    public DateTime DateShared { get; set; }
}
