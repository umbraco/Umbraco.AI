namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// One short note an agent keeps between chats.
/// </summary>
public sealed class AIMemory
{
    /// <summary>
    /// Unique identifier.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The kind of space the memory lives in, for example <see cref="AIMemorySpaceTypes.User"/>.
    /// </summary>
    public required string SpaceType { get; set; }

    /// <summary>
    /// The key of what owns the space: a user key, project id or conversation id.
    /// </summary>
    public Guid SpaceKey { get; set; }

    /// <summary>
    /// The agent, set only for <see cref="AIMemorySpaceTypes.UserAgent"/>.
    /// </summary>
    public Guid? AgentId { get; set; }

    /// <summary>
    /// The note itself, at most 500 characters.
    /// </summary>
    public required string Text { get; set; }

    /// <summary>
    /// Whether this is a fact or a lesson.
    /// </summary>
    public AIMemoryKind Kind { get; set; }

    /// <summary>
    /// Where the memory is in its life.
    /// </summary>
    public AIMemoryStatus Status { get; set; }

    /// <summary>
    /// Why a <see cref="AIMemoryStatus.Held"/> memory was held, for example <c>echoes-content</c>.
    /// </summary>
    public string? HoldReason { get; set; }

    /// <summary>
    /// The memory that merged or updated this one.
    /// </summary>
    public Guid? ReplacedById { get; set; }

    /// <summary>
    /// The memory stops loading after this, and is deleted the next time its list is read.
    /// </summary>
    public DateTime? ExpiresAt { get; set; }

    /// <summary>
    /// The last save, merge, edit or keep.
    /// </summary>
    public DateTime LastConfirmedAt { get; set; }

    /// <summary>
    /// The user who saved it.
    /// </summary>
    public Guid CreatedByUserKey { get; set; }

    /// <summary>
    /// When the memory was created.
    /// </summary>
    public DateTime DateCreated { get; set; }

    /// <summary>
    /// When the memory last changed, including every status change.
    /// </summary>
    public DateTime DateModified { get; set; }
}
