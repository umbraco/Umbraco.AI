namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// Whether agents may remember things about people, set site-wide by an admin.
/// </summary>
public enum AIPersonalMemoryPolicy
{
    /// <summary>
    /// "About you" memory is on for every user until they turn it off.
    /// </summary>
    Allowed = 0,

    /// <summary>
    /// "About you" memory is off for each user until they turn it on.
    /// </summary>
    OptIn = 1,

    /// <summary>
    /// No agent reads or saves "about you" memories for anyone. Stored ones are kept, paused.
    /// </summary>
    NotAllowed = 2
}
