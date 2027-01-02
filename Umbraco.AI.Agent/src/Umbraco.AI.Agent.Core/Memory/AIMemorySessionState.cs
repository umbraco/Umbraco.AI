using Umbraco.AI.Agent.Core.Agents;

namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// What a memory block was built for. When any of it differs on a later turn the block is built again (R16a).
/// </summary>
/// <param name="AgentId">The agent.</param>
/// <param name="SpaceType">The space's type, or <c>null</c> when the run has none.</param>
/// <param name="SpaceKey">The space's key.</param>
/// <param name="SpaceAgentId">The agent a "you + this agent" space is for.</param>
/// <param name="EffectiveMode">The mode the run behaved as.</param>
/// <param name="SiteEnabled">The site's memory switch.</param>
/// <param name="Policy">The site's personal memory policy.</param>
/// <param name="PersonalSwitch">The user's personal switch.</param>
/// <param name="AboutYouHidden">Whether others can write in the chat, so "about you" is not loaded.</param>
internal sealed record AIMemoryFingerprint(
    Guid AgentId,
    string? SpaceType,
    Guid? SpaceKey,
    Guid? SpaceAgentId,
    AIAgentMemoryMode EffectiveMode,
    bool SiteEnabled,
    AIPersonalMemoryPolicy Policy,
    bool PersonalSwitch,
    bool AboutYouHidden = false)
{
    /// <summary>
    /// The fingerprint as one string, which is what the session state keeps and compares.
    /// </summary>
    public string ToKey()
    {
        var key = string.Join('|', AgentId, SpaceType, SpaceKey, SpaceAgentId, (int)EffectiveMode, SiteEnabled, (int)Policy, PersonalSwitch);

        // Only added when set, so every other chat's key is just the parts above.
        return AboutYouHidden ? key + "|hidden" : key;
    }
}

/// <summary>
/// What the block needs of one memory, so the saved session holds no more than that.
/// </summary>
/// <param name="Id">The memory id.</param>
/// <param name="SpaceType">The space's type, which tells the layers apart.</param>
/// <param name="Kind">The memory kind as an integer (a fact or a lesson).</param>
/// <param name="Text">The note.</param>
/// <param name="ExpiresAt">When it stops loading.</param>
internal sealed record AIMemorySnapshot(Guid Id, string SpaceType, int Kind, string Text, DateTime? ExpiresAt)
{
    public static AIMemorySnapshot From(AIMemory memory)
        => new(memory.Id, memory.SpaceType, (int)memory.Kind, memory.Text, memory.ExpiresAt);

    public AIMemory ToMemory()
        => new() { Id = Id, SpaceType = SpaceType, Text = Text, Kind = Kind == (int)AIMemoryKind.Lesson ? AIMemoryKind.Lesson : AIMemoryKind.Fact, ExpiresAt = ExpiresAt, Status = AIMemoryStatus.Active };
}

/// <summary>
/// The memory block's frozen list, saved in the <c>AgentSession</c> so a chat keeps the same block from turn to turn.
/// </summary>
internal sealed class AIMemorySessionState
{
    /// <summary>
    /// What the list was built for (see <see cref="AIMemoryFingerprint.ToKey"/>), or <c>null</c> before the first build.
    /// A plain string, so state saved by another version never fails to read.
    /// </summary>
    public string? FingerprintKey { get; set; }

    /// <summary>
    /// The memories the block shows, as they read when it was built.
    /// </summary>
    public List<AIMemorySnapshot> Memories { get; set; } = [];
}
