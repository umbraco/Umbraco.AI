using Umbraco.Cms.Core.Composing;

namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// The save checks, run in order. The strictest answer wins and a not saved stops the rest.
/// </summary>
public sealed class AIMemorySaveCheckCollection : BuilderCollectionBase<IAIMemorySaveCheck>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AIMemorySaveCheckCollection"/> class.
    /// </summary>
    /// <param name="items">A factory function that returns the check instances.</param>
    public AIMemorySaveCheckCollection(Func<IEnumerable<IAIMemorySaveCheck>> items)
        : base(items)
    { }

    /// <summary>
    /// Runs every check in order and returns the strictest answer.
    /// </summary>
    /// <param name="context">The text, its space and this turn's outside content.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The strictest answer, or saved when no check has an opinion.</returns>
    public async Task<AIMemorySaveCheckResult> CheckSaveAsync(AIMemorySaveCheckContext context, CancellationToken cancellationToken = default)
    {
        var strictest = AIMemorySaveCheckResult.Saved;

        foreach (var check in this)
        {
            var result = await check.CheckSaveAsync(context, cancellationToken).ConfigureAwait(false);
            if (result is null)
            {
                continue;
            }

            if (result.Outcome == AIMemorySaveCheckOutcome.NotSaved)
            {
                return result;
            }

            if (result.Outcome > strictest.Outcome)
            {
                strictest = result;
            }
        }

        return strictest;
    }
}
