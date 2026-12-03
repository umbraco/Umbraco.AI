using Umbraco.AI.Agent.Core.Agents;

namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// Works out which memory layers a run may read and save.
/// </summary>
internal interface IAIEffectiveMemoryResolver
{
    /// <summary>
    /// Applies the site switch, the personal memory policy and the user's switch to the agent's mode.
    /// </summary>
    /// <param name="agentMode">The agent's configured memory mode.</param>
    /// <param name="userKey">The user the run is for.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<AIEffectiveMemory> ResolveAsync(AIAgentMemoryMode agentMode, Guid userKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a user's "let agents remember things about me" switch after the site policy (R1f), whatever any agent's mode
    /// and whether or not the site's memory switch is on: <c>NotAllowed</c> is off, the user's own choice wins,
    /// otherwise <c>Allowed</c> is on and <c>OptIn</c> is off.
    /// </summary>
    /// <param name="userKey">The user.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<bool> ResolvePersonalSwitchAsync(Guid userKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stores a user's "let agents remember things about me" switch, unless the site doesn't allow personal memory.
    /// </summary>
    /// <param name="userKey">The user.</param>
    /// <param name="enabled">The user's choice.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// Success, <see cref="AIMemoryOperationStatus.AboutYouNotAllowed"/> under <c>NotAllowed</c>, or
    /// <see cref="AIMemoryOperationStatus.PreferenceNotSaved"/> when the choice couldn't be stored.
    /// </returns>
    Task<AIMemoryOperationStatus> SetPersonalSwitchAsync(Guid userKey, bool enabled, CancellationToken cancellationToken = default);
}
