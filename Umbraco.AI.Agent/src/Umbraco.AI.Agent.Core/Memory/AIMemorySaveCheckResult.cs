namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// How a save check answered, from least to most strict.
/// </summary>
public enum AIMemorySaveCheckOutcome
{
    /// <summary>
    /// The text can be saved and loaded as usual.
    /// </summary>
    Saved = 0,

    /// <summary>
    /// The text is stored as <see cref="AIMemoryStatus.Held"/> until a person keeps it.
    /// </summary>
    Held = 1,

    /// <summary>
    /// The text is not stored, and no later check runs.
    /// </summary>
    NotSaved = 2
}

/// <summary>
/// A save check's answer.
/// </summary>
/// <param name="Outcome">Saved, held or not saved.</param>
/// <param name="Reason">Why, for a held or not saved answer, for example <c>echoes-content</c>.</param>
public sealed record AIMemorySaveCheckResult(AIMemorySaveCheckOutcome Outcome, string? Reason = null)
{
    /// <summary>
    /// The text is fine.
    /// </summary>
    public static AIMemorySaveCheckResult Saved { get; } = new(AIMemorySaveCheckOutcome.Saved);

    /// <summary>
    /// Holds the text for a person's check.
    /// </summary>
    /// <param name="reason">Why it's held.</param>
    public static AIMemorySaveCheckResult Held(string reason) => new(AIMemorySaveCheckOutcome.Held, reason);

    /// <summary>
    /// Refuses the text.
    /// </summary>
    /// <param name="reason">Why it's refused.</param>
    public static AIMemorySaveCheckResult NotSaved(string reason) => new(AIMemorySaveCheckOutcome.NotSaved, reason);
}
