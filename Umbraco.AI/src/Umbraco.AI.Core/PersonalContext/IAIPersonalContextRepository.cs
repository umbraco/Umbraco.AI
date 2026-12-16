namespace Umbraco.AI.Core.PersonalContext;

/// <summary>
/// Stores personal contexts, one set per user.
/// </summary>
internal interface IAIPersonalContextRepository
{
    /// <summary>
    /// Gets a user's set, or <c>null</c> when they never saved one.
    /// </summary>
    Task<AIPersonalContext?> GetByUserKeyAsync(Guid userKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks whether any of the resource ids already belongs to another user's set.
    /// </summary>
    Task<bool> ResourceIdsOwnedByOtherUserExistAsync(Guid userKey, IReadOnlyCollection<Guid> resourceIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Replaces a user's whole set, creating it when it doesn't exist.
    /// </summary>
    Task<AIPersonalContext> SaveAsync(AIPersonalContext personalContext, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a user's whole set, resources included. Does nothing when they have none.
    /// </summary>
    Task DeleteByUserKeyAsync(Guid userKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes a context id from every user's picked list. Other users' sets are otherwise untouched.
    /// </summary>
    Task RemoveContextIdAsync(Guid contextId, CancellationToken cancellationToken = default);
}
