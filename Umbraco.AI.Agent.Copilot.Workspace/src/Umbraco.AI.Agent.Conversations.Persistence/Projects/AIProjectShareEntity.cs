namespace Umbraco.AI.Agent.Conversations.Persistence.Projects;

/// <summary>
/// EF Core entity for a project share. Same shape as the conversation share, without a cutoff.
/// </summary>
internal class AIProjectShareEntity
{
    /// <summary>Unique identifier.</summary>
    public Guid Id { get; set; }

    /// <summary>The shared project.</summary>
    public Guid ProjectId { get; set; }

    /// <summary>The recipient backoffice user.</summary>
    public Guid SharedWithUserKey { get; set; }

    /// <summary>The owner who shared it.</summary>
    public Guid SharedByUserKey { get; set; }

    /// <summary>The <c>AIConversationShareScopeMode</c> value: Live = 1, Collaborative = 2.</summary>
    public int ScopeMode { get; set; }

    /// <summary>When the share was created.</summary>
    public DateTime DateShared { get; set; }

    /// <summary>When the share was revoked, or null while active.</summary>
    public DateTime? DateRevoked { get; set; }
}
