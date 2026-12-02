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
}
