namespace Umbraco.AI.Agent.Core.Agents;

/// <summary>
/// Saves a stored version of an agent back as its current state, for rollback.
/// </summary>
/// <remarks>
/// A version can carry a different <see cref="AIAgent.TemplateId"/> than the agent has now, such as one from
/// before a detach. <see cref="IAIAgentService.SaveAgentAsync"/> refuses that change, so rollback saves
/// through here instead. Every other rule still applies, including the user group change rule.
/// </remarks>
internal interface IAIAgentVersionRestorer
{
    /// <summary>
    /// Saves a stored version of an agent as its current state, restoring its template link.
    /// </summary>
    /// <param name="snapshot">The stored version of the agent.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The saved agent.</returns>
    Task<AIAgent> RestoreAgentVersionAsync(AIAgent snapshot, CancellationToken cancellationToken = default);
}
