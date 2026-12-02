using Umbraco.AI.Core.Contexts;
using Umbraco.Cms.Core;

namespace Umbraco.AI.Core.PersonalContext;

/// <summary>
/// Reads and saves the signed-in backoffice user's personal context.
/// </summary>
public interface IAIPersonalContextService
{
    /// <summary>
    /// Gets the signed-in user's personal context.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// The user's set, with empty lists when they never saved one, or <c>null</c> when no backoffice
    /// user is signed in.
    /// </returns>
    Task<AIPersonalContext?> GetPersonalContextAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Replaces the signed-in user's whole personal context.
    /// </summary>
    /// <param name="contextIds">The picked AI Context ids, in the user's order.</param>
    /// <param name="resources">The user's resources. A resource without an ID gets one.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The saved set, or a status saying why it was refused.</returns>
    Task<Attempt<AIPersonalContext, AIPersonalContextOperationStatus>> SavePersonalContextAsync(
        IEnumerable<Guid> contextIds,
        IEnumerable<AIContextResource> resources,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a user's whole personal context. Does nothing when they have none.
    /// </summary>
    /// <param name="userKey">The key of the user whose personal context is deleted.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task DeletePersonalContextAsync(Guid userKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes an AI Context from every user's picked list.
    /// </summary>
    /// <param name="contextId">The id of the AI Context to drop.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task RemoveContextFromPersonalContextsAsync(Guid contextId, CancellationToken cancellationToken = default);
}
