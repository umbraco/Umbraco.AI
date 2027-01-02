namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;

/// <summary>
/// API request model for sharing one of the acting user's own conversations with one or more
/// recipients.
/// </summary>
public sealed class ShareConversationRequestModel
{
    /// <summary>The backoffice users to share the conversation with.</summary>
    public IEnumerable<Guid> RecipientUserKeys { get; set; } = [];

    /// <summary>
    /// What the recipients get — <c>"Snapshot"</c>, <c>"Live"</c> or <c>"Collaborative"</c> (see
    /// <c>AIConversationShareScopeMode</c>), case-insensitive.
    /// </summary>
    public string ScopeMode { get; set; } = string.Empty;
}
