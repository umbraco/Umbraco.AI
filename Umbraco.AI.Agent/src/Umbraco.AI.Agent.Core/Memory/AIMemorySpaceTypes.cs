namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// The memory space types the Agent package owns. Other packages add their own strings,
/// such as <c>project</c> or <c>conversation</c>.
/// </summary>
public static class AIMemorySpaceTypes
{
    /// <summary>
    /// "About you": one user, shared by every agent that has personal memory on.
    /// </summary>
    public const string User = "user";

    /// <summary>
    /// "You + this agent": one user and one agent.
    /// </summary>
    public const string UserAgent = "user-agent";

    /// <summary>
    /// Whether a space type is shared between people, which is any type other than <see cref="User"/> or <see cref="UserAgent"/>.
    /// </summary>
    internal static bool IsShared(string spaceType)
        => spaceType != User && spaceType != UserAgent;
}
