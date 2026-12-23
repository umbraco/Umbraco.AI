using System.Text.Json.Serialization;

using Umbraco.AI.Agent.Conversations.Web.Api.Management.Common.Models;
using Umbraco.AI.Web.Api.Management.Context.Models;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;

/// <summary>
/// API response model for a conversation's metadata (messages are fetched separately).
/// </summary>
public sealed class ConversationResponseModel
{
    /// <summary>Unique identifier (also the AG-UI threadId).</summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Optional owning project id. Also null for someone with access to the conversation but none to its project.
    /// </summary>
    public Guid? ProjectId { get; set; }

    /// <summary>Display title.</summary>
    public string? Title { get; set; }

    /// <summary>The agent id or alias this conversation runs (null when using "Auto").</summary>
    public string? AgentIdOrAlias { get; set; }

    /// <summary>Optional profile id override.</summary>
    public Guid? ProfileId { get; set; }

    /// <summary>Referenced <c>AIContext</c> ids attached to this conversation only.</summary>
    public IEnumerable<Guid> ContextIds { get; set; } = [];

    /// <summary>Who attached each of <see cref="ContextIds"/>, where that is recorded.</summary>
    public IEnumerable<ContextAttributionResponseModel> ContextAttributions { get; set; } = [];

    /// <summary>Resources attached to this conversation only.</summary>
    [JsonIgnore]
    public IEnumerable<ContextResourceModel> Resources
    {
        get => AttributedResources;
        set => AttributedResources = value.Select(AttributedResourceResponseModel.From).ToList();
    }

    /// <summary><see cref="Resources"/> with who attached each one. Serialized as <c>resources</c>.</summary>
    [JsonPropertyName("resources")]
    public IEnumerable<AttributedResourceResponseModel> AttributedResources { get; set; } = [];

    /// <summary>
    /// The key of the person who started the conversation, or was handed it: the owner named by the "shared"
    /// signs.
    /// </summary>
    public Guid StartedByUserKey { get; set; }

    /// <summary>The name of <see cref="StartedByUserKey"/>, or "Unknown user".</summary>
    public string StartedByName { get; set; } = string.Empty;

    /// <summary>
    /// What the acting user can do with the conversation: <c>"Owner"</c>, <c>"Collaborator"</c> or
    /// <c>"Viewer"</c> (read it through <c>shared-view</c>). <c>"None"</c> only in the answer to handing it over
    /// and leaving.
    /// </summary>
    public string Access { get; set; } = string.Empty;

    /// <summary>
    /// Whether the acting user has <c>"Owner"</c> access only while the person who owns the conversation is off
    /// its project. They can't hand it over or move it out of the project.
    /// </summary>
    public bool IsStandingIn { get; set; }

    /// <summary>Whether the acting user pinned the conversation. Pins are personal.</summary>
    public bool IsPinned { get; set; }

    /// <summary>
    /// Whether the conversation is archived for the acting user: for everyone
    /// (<see cref="IsArchivedForEveryone"/>) or only for them.
    /// </summary>
    public bool IsArchived { get; set; }

    /// <summary>Whether it is archived for everyone, which only an <c>"Owner"</c> can undo.</summary>
    public bool IsArchivedForEveryone { get; set; }

    /// <summary>
    /// Whether at least one active (non-revoked) share exists for this conversation.
    /// Counts shares of the conversation itself, not of its project. Always <c>false</c> unless
    /// <see cref="Access"/> is <c>"Owner"</c>.
    /// </summary>
    public bool HasActiveShares { get; set; }

    /// <summary>Creation timestamp.</summary>
    public DateTime DateCreated { get; set; }

    /// <summary>Last modification timestamp.</summary>
    public DateTime DateModified { get; set; }

    /// <summary>Timestamp of the most recent message.</summary>
    public DateTime? LastMessageAt { get; set; }
}
