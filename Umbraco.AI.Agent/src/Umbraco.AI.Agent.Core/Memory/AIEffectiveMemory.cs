using Umbraco.AI.Agent.Core.Agents;

namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// What a run may do with memory once the agent's mode, the site settings and the user's switch are applied.
/// </summary>
/// <param name="Mode">The mode the run behaves as: <c>Off</c>, <c>Work</c> or <c>WorkAndPerson</c>.</param>
/// <param name="Inputs">What this was worked out from, for a fingerprint.</param>
internal sealed record AIEffectiveMemory(AIAgentMemoryMode Mode, AIMemoryInputs Inputs)
{
    /// <summary>
    /// Gets whether the run reads and saves spaces and lessons.
    /// </summary>
    public bool UsesSpaces => Mode != AIAgentMemoryMode.Off;

    /// <summary>
    /// Gets whether the run reads and saves "about you".
    /// </summary>
    public bool UsesAboutYou => Mode == AIAgentMemoryMode.WorkAndPerson;
}

/// <summary>
/// The inputs the effective memory was worked out from.
/// </summary>
/// <param name="AgentMode">The agent's configured mode.</param>
/// <param name="SiteEnabled">The site's memory switch.</param>
/// <param name="Policy">The site's personal memory policy.</param>
/// <param name="PersonalSwitch">
/// The user's switch after the policy (<c>false</c> under <c>NotAllowed</c>). Not looked up when the agent
/// or the site rules personal memory out already, so it reads <c>false</c> then.
/// </param>
internal sealed record AIMemoryInputs(
    AIAgentMemoryMode AgentMode,
    bool SiteEnabled,
    AIPersonalMemoryPolicy Policy,
    bool PersonalSwitch);
