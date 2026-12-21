namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// What a memory holds. Stored as an integer, so the values must not change.
/// </summary>
public enum AIMemoryKind
{
    /// <summary>
    /// Something true about the user or the work.
    /// </summary>
    Fact = 0,

    /// <summary>
    /// Something learned from a mistake or a correction.
    /// </summary>
    Lesson = 1
}
