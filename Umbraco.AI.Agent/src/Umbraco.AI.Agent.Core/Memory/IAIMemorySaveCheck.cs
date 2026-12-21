namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// Checks a memory before it's saved. Register with <c>builder.AIMemorySaveChecks()</c>.
/// </summary>
/// <remarks>
/// The strictest answer across all checks wins (not saved, then held, then saved), and a
/// not saved answer stops the checks after it.
/// </remarks>
public interface IAIMemorySaveCheck
{
    /// <summary>
    /// Checks one save.
    /// </summary>
    /// <param name="context">The text, its space and this turn's outside content.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The answer, or <c>null</c> for no opinion.</returns>
    Task<AIMemorySaveCheckResult?> CheckSaveAsync(AIMemorySaveCheckContext context, CancellationToken cancellationToken = default);
}
