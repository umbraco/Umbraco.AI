namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// Where a memory is in its life. Stored as an integer, so the values must not change.
/// </summary>
public enum AIMemoryStatus
{
    /// <summary>
    /// Loaded into the prompt.
    /// </summary>
    Active = 0,

    /// <summary>
    /// Saved but suspect. Never loaded until a person keeps it.
    /// </summary>
    Held = 1,

    /// <summary>
    /// Merged into or updated by a newer memory. Purged after 7 days.
    /// </summary>
    Replaced = 2,

    /// <summary>
    /// Forgotten by the user or the agent. Purged after 7 days.
    /// </summary>
    Forgotten = 3
}
