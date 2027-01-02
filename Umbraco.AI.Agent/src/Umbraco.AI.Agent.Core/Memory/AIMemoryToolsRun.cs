namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// What the memory tools know about one run: who the user is, where the run saves, and which memories the model
/// can see. The provider builds it when the run starts, and the tools keep the visible list current.
/// </summary>
internal sealed class AIMemoryToolsRun
{
    /// <summary>
    /// The signed-in backoffice user.
    /// </summary>
    public required Guid UserKey { get; init; }

    /// <summary>
    /// The agent the run is for. A move into "about you" sends it, so the server can check the agent's mode allows it.
    /// </summary>
    public Guid? AgentId { get; init; }

    /// <summary>
    /// The space the <c>space</c> layer saves to, or <c>null</c> when the run has none.
    /// </summary>
    public required AIMemorySpace? Space { get; init; }

    /// <summary>
    /// Whether the <c>about_you</c> layer may be saved to, after the agent's mode, the user's switch and the site policy.
    /// </summary>
    public required bool AboutYouAllowed { get; init; }

    /// <summary>
    /// Whether others can write in the chat, so the run doesn't see the "about you" notes saved earlier.
    /// </summary>
    public bool AboutYouHidden { get; init; }

    /// <summary>
    /// The active memories the run injected, and those it saved since. The tools only act on these.
    /// </summary>
    public List<AIMemory> VisibleMemories { get; init; } = [];

    /// <summary>
    /// The id of the memory block's resource in <c>Umbraco.AI.AdditionalResources</c>, so the tools don't count the
    /// run's own memories as outside content.
    /// </summary>
    public Guid? MemoryBlockResourceId { get; init; }

    /// <summary>
    /// The user's "about you" space.
    /// </summary>
    public AIMemorySpace AboutYouSpace => new(AIMemorySpaceTypes.User, UserKey);
}
