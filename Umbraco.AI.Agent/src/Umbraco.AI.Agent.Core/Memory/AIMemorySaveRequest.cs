namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// A new memory to save.
/// </summary>
public sealed class AIMemorySaveRequest
{
    /// <summary>
    /// The space to save into.
    /// </summary>
    public required AIMemorySpace Space { get; init; }

    /// <summary>
    /// The note, at most 300 characters.
    /// </summary>
    public required string Text { get; init; }

    /// <summary>
    /// Whether this is a fact or a lesson. Lessons can't go in "about you".
    /// </summary>
    public AIMemoryKind Kind { get; init; } = AIMemoryKind.Fact;

    /// <summary>
    /// When the memory stops loading, or <c>null</c> for never.
    /// </summary>
    public DateTime? ExpiresAt { get; init; }

    /// <summary>
    /// Set to store the memory <see cref="AIMemoryStatus.Held"/> with this reason; <c>null</c> stores it active.
    /// </summary>
    public string? HoldReason { get; init; }

    /// <summary>
    /// The ids of active memories in the same space that this one updates or merges, up to 10.
    /// They turn <see cref="AIMemoryStatus.Replaced"/> when this memory is active, or on Keep when it is held.
    /// </summary>
    public IReadOnlyCollection<Guid> Replaces { get; init; } = [];
}
