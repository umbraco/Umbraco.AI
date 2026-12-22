using Umbraco.AI.Agent.Conversations.Core.Conversations;

namespace Umbraco.AI.Agent.Conversations.Core.Projects;

/// <summary>
/// A grant of access to one project, and every conversation in it, for one recipient (domain model).
/// Same lifecycle as <see cref="AIConversationShare"/>: at most one active row per project and
/// recipient, soft-revoked, and a re-share after a revoke inserts a new row. There is no Snapshot
/// cutoff: a project has many conversations, so there is no single message to cut at.
/// </summary>
public sealed class AIProjectShare
{
    /// <summary>Unique identifier.</summary>
    public Guid Id { get; set; }

    /// <summary>The shared project.</summary>
    public Guid ProjectId { get; set; }

    /// <summary>The key (GUID) of the recipient backoffice user.</summary>
    public Guid SharedWithUserKey { get; set; }

    /// <summary>The key (GUID) of the backoffice user who owned the project when it was shared.</summary>
    public Guid SharedByUserKey { get; set; }

    /// <summary>
    /// <see cref="AIConversationShareScopeMode.Live"/> (read only) or
    /// <see cref="AIConversationShareScopeMode.Collaborative"/>. Snapshot is not valid for a project.
    /// </summary>
    public AIConversationShareScopeMode ScopeMode { get; set; }

    /// <summary>When the share was created.</summary>
    public DateTime DateShared { get; set; }

    /// <summary>When the share was revoked, or <c>null</c> while still active.</summary>
    public DateTime? DateRevoked { get; set; }
}
