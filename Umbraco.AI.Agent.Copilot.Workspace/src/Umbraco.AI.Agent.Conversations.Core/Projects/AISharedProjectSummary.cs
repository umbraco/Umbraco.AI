using Umbraco.AI.Agent.Conversations.Core.Conversations;

namespace Umbraco.AI.Agent.Conversations.Core.Projects;

/// <summary>
/// One row of the recipient's list of projects shared with them: an active <see cref="AIProjectShare"/> joined
/// with the project's own display fields.
/// </summary>
public sealed class AISharedProjectSummary
{
    /// <summary>The shared project's id.</summary>
    public Guid ProjectId { get; set; }

    /// <summary>The project's name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The key (GUID) of the backoffice user who owns the project.</summary>
    public Guid OwnerUserKey { get; set; }

    /// <summary>The scope mode this share was granted with.</summary>
    public AIConversationShareScopeMode ScopeMode { get; set; }

    /// <summary>When the share was created.</summary>
    public DateTime DateShared { get; set; }
}
