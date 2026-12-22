using Umbraco.AI.Agent.Core.Memory;

namespace Umbraco.AI.Agent.Persistence.Memory;

/// <summary>
/// Converts between <see cref="AIMemory"/> and <see cref="AIMemoryEntity"/>.
/// </summary>
internal static class AIMemoryEntityFactory
{
    public static AIMemory BuildDomain(AIMemoryEntity entity) => new()
    {
        Id = entity.Id,
        SpaceType = entity.SpaceType,
        SpaceKey = entity.SpaceKey,
        AgentId = entity.AgentId,
        Text = entity.Text,
        Kind = (AIMemoryKind)entity.Kind,
        Status = (AIMemoryStatus)entity.Status,
        HoldReason = entity.HoldReason,
        ReplacedById = entity.ReplacedById,
        ExpiresAt = entity.ExpiresAt,
        LastConfirmedAt = entity.LastConfirmedAt,
        CreatedByUserKey = entity.CreatedByUserKey,
        DateCreated = entity.DateCreated,
        DateModified = entity.DateModified,
    };

    public static AIMemoryEntity BuildEntity(AIMemory memory) => new()
    {
        Id = memory.Id,
        SpaceType = memory.SpaceType,
        SpaceKey = memory.SpaceKey,
        AgentId = memory.AgentId,
        Text = memory.Text,
        Kind = (int)memory.Kind,
        Status = (int)memory.Status,
        HoldReason = memory.HoldReason,
        ReplacedById = memory.ReplacedById,
        ExpiresAt = memory.ExpiresAt,
        LastConfirmedAt = memory.LastConfirmedAt,
        CreatedByUserKey = memory.CreatedByUserKey,
        DateCreated = memory.DateCreated,
        DateModified = memory.DateModified,
    };

    public static void UpdateEntity(AIMemoryEntity entity, AIMemory memory)
    {
        entity.SpaceType = memory.SpaceType;
        entity.SpaceKey = memory.SpaceKey;
        entity.AgentId = memory.AgentId;
        entity.Text = memory.Text;
        entity.Kind = (int)memory.Kind;
        entity.Status = (int)memory.Status;
        entity.HoldReason = memory.HoldReason;
        entity.ReplacedById = memory.ReplacedById;
        entity.ExpiresAt = memory.ExpiresAt;
        entity.LastConfirmedAt = memory.LastConfirmedAt;
        entity.CreatedByUserKey = memory.CreatedByUserKey;
        entity.DateCreated = memory.DateCreated;
        entity.DateModified = memory.DateModified;
    }
}
