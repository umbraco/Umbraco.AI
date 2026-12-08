namespace Umbraco.AI.Agent.Persistence.Memory;

/// <summary>
/// EF Core entity for memory storage.
/// </summary>
internal class AIMemoryEntity
{
    public Guid Id { get; set; }

    public string SpaceType { get; set; } = string.Empty;

    public Guid SpaceKey { get; set; }

    public Guid? AgentId { get; set; }

    public string Text { get; set; } = string.Empty;

    public int Kind { get; set; }

    public int Status { get; set; }

    public string? HoldReason { get; set; }

    public Guid? ReplacedById { get; set; }

    public DateTime? ExpiresAt { get; set; }

    public DateTime LastConfirmedAt { get; set; }

    public Guid CreatedByUserKey { get; set; }

    public DateTime DateCreated { get; set; }

    public DateTime DateModified { get; set; }
}
