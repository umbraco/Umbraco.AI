namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Models;

/// <summary>
/// API request model for sharing one of the acting user's own projects with one or more recipients.
/// </summary>
public sealed class ShareProjectRequestModel
{
    /// <summary>The backoffice users to share the project with.</summary>
    public IEnumerable<Guid> RecipientUserKeys { get; set; } = [];

    /// <summary>
    /// What the recipients get — <c>"Live"</c> (read only) or <c>"Collaborative"</c>, case-insensitive. A project
    /// can't be shared as <c>"Snapshot"</c>.
    /// </summary>
    public string ScopeMode { get; set; } = string.Empty;
}
