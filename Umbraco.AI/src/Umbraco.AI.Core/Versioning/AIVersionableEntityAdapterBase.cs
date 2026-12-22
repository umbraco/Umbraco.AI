namespace Umbraco.AI.Core.Versioning;

/// <summary>
/// Base class for versionable entity type handlers that provides strongly-typed methods.
/// </summary>
/// <typeparam name="TEntity">The entity type this handler manages.</typeparam>
/// <remarks>
/// <para>
/// This base class simplifies implementing <see cref="IAIVersionableEntityAdapter"/> by:
/// </para>
/// <list type="bullet">
///   <item>Automatically deriving <see cref="EntityTypeName"/> from the generic type parameter</item>
///   <item>Providing strongly-typed abstract methods for implementations</item>
///   <item>Handling the object-to-typed casting in the interface implementation</item>
/// </list>
/// </remarks>
public abstract class AIVersionableEntityAdapterBase<TEntity> : IAIVersionableEntityAdapter
    where TEntity : class, IAIVersionableEntity
{
    /// <inheritdoc />
    /// <remarks>
    /// Derived from the generic type parameter by removing the "AI" prefix.
    /// For example: <c>AIConnection</c> becomes <c>Connection</c>.
    /// </remarks>
    public virtual string EntityTypeName
    {
        get
        {
            var name = typeof(TEntity).Name;
            return name.StartsWith("AI", StringComparison.Ordinal)
                ? name.Substring(2)
                : name;
        }
    }

    /// <inheritdoc />
    public Type EntityType => typeof(TEntity);

    /// <inheritdoc />
    /// <remarks>
    /// Defaults to <c>null</c> (rollback refused). Override it with the manage right of the area that
    /// owns the entity.
    /// </remarks>
    public virtual string? RollbackPermission => null;

    /// <inheritdoc />
    string IAIVersionableEntityAdapter.CreateSnapshot(object entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        if (entity is not TEntity typed)
        {
            throw new ArgumentException($"Expected entity of type {typeof(TEntity).Name} but got {entity.GetType().Name}", nameof(entity));
        }

        return CreateSnapshot(typed);
    }

    /// <inheritdoc />
    object? IAIVersionableEntityAdapter.RestoreFromSnapshot(string json)
        => RestoreFromSnapshot(json);

    /// <inheritdoc />
    public IReadOnlyList<AIValueChange> CompareVersions(object from, object to)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);

        if (from is not TEntity typedFrom)
        {
            throw new ArgumentException($"Expected entity of type {typeof(TEntity).Name} but got {from.GetType().Name}", nameof(from));
        }

        if (to is not TEntity typedTo)
        {
            throw new ArgumentException($"Expected entity of type {typeof(TEntity).Name} but got {to.GetType().Name}", nameof(to));
        }

        return CompareVersions(typedFrom, typedTo);
    }

    /// <summary>
    /// Creates a JSON snapshot of the entity for version storage.
    /// </summary>
    /// <param name="entity">The entity to snapshot.</param>
    /// <returns>JSON string representing the entity state.</returns>
    protected abstract string CreateSnapshot(TEntity entity);

    /// <summary>
    /// Restores an entity from a JSON snapshot.
    /// </summary>
    /// <param name="json">The JSON snapshot.</param>
    /// <returns>The restored entity, or null if restoration fails.</returns>
    protected abstract TEntity? RestoreFromSnapshot(string json);

    /// <summary>
    /// Compares two entity versions and returns the list of value changes.
    /// </summary>
    /// <param name="from">The older entity version.</param>
    /// <param name="to">The newer entity version.</param>
    /// <returns>A list of value changes between the versions.</returns>
    protected abstract IReadOnlyList<AIValueChange> CompareVersions(TEntity from, TEntity to);

    /// <inheritdoc />
    public abstract Task RollbackAsync(Guid entityId, int version, CancellationToken cancellationToken = default);

    /// <inheritdoc />
    async Task<object?> IAIVersionableEntityAdapter.GetEntityAsync(Guid entityId, CancellationToken cancellationToken)
    {
        return await GetEntityAsync(entityId, cancellationToken);
    }

    /// <summary>
    /// Gets the current state of an entity from the main entity table.
    /// </summary>
    /// <param name="entityId">The unique identifier of the entity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The entity if found; otherwise, null.</returns>
    /// <remarks>
    /// Returning <c>null</c> for an entity the current user may not see also hides its version history, snapshots
    /// and comparisons, the same as <see cref="IAIVersionableEntityAdapter.GetEntityAsync"/>. It also makes
    /// rollback answer 404 "entity not found" before <c>RollbackAsync</c> is called. Whether a rollback is
    /// allowed is governed by <c>RollbackPermission</c> and the service's save rules.
    /// </remarks>
    protected abstract Task<TEntity?> GetEntityAsync(Guid entityId, CancellationToken cancellationToken);
}
