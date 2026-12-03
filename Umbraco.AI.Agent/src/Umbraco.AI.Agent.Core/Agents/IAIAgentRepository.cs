using Umbraco.Cms.Core.Models;

namespace Umbraco.AI.Agent.Core.Agents;

/// <summary>
/// Repository interface for agent persistence operations.
/// Internal implementation detail - use <see cref="IAIAgentService"/> for external access.
/// </summary>
internal interface IAIAgentRepository
{
    /// <summary>
    /// Gets a agent by its unique identifier.
    /// </summary>
    /// <param name="id">The agent ID.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The agent if found, null otherwise.</returns>
    Task<AIAgent?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a agent by its alias.
    /// </summary>
    /// <param name="alias">The agent alias.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The agent if found, null otherwise.</returns>
    Task<AIAgent?> GetByAliasAsync(string alias, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all Agents.
    /// </summary>
    /// <param name="usableByGroupKeys">
    /// When set, only agents with no group limit, or limited to at least one of these user groups. Null means no limit is applied.
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>All matching Agents.</returns>
    Task<IEnumerable<AIAgent>> GetAllAsync(
        IReadOnlyCollection<Guid>? usableByGroupKeys = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a paged list of Agents with optional filtering.
    /// </summary>
    /// <param name="skip">Number of items to skip.</param>
    /// <param name="take">Number of items to take.</param>
    /// <param name="filter">Optional filter string for name/alias.</param>
    /// <param name="profileId">Optional profile ID filter.</param>
    /// <param name="surfaceId">Optional surface ID filter.</param>
    /// <param name="isActive">Optional active status filter.</param>
    /// <param name="agentType">Optional agent type filter.</param>
    /// <param name="usableByGroupKeys">
    /// When set, only agents with no group limit, or limited to at least one of these user groups, in the same query. Null means no limit is applied.
    /// </param>
    /// <param name="installedTemplateIds">
    /// When set, agents linked to a template not in this list are left out, in the same query. Null means no filter.
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A tuple containing the filtered/paginated agents and the total count.</returns>
    Task<(IEnumerable<AIAgent> Items, int Total)> GetPagedAsync(
        int skip,
        int take,
        string? filter = null,
        Guid? profileId = null,
        string? surfaceId = null,
        bool? isActive = null,
        AIAgentType? agentType = null,
        IReadOnlyCollection<Guid>? usableByGroupKeys = null,
        IReadOnlyCollection<string>? installedTemplateIds = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all agents that belong to a specific surface.
    /// </summary>
    /// <param name="surfaceId">The surface ID to filter by.</param>
    /// <param name="usableByGroupKeys">
    /// When set, only agents with no group limit, or limited to at least one of these user groups. Null means no limit is applied.
    /// </param>
    /// <param name="installedTemplateIds">
    /// When set, agents linked to a template not in this list are left out. Null means no filter.
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Agents that have the specified surface ID in their SurfaceIds.</returns>
    Task<IEnumerable<AIAgent>> GetBySurfaceAsync(
        string surfaceId,
        IReadOnlyCollection<Guid>? usableByGroupKeys = null,
        IReadOnlyCollection<string>? installedTemplateIds = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves an agent (creates or updates).
    /// </summary>
    /// <param name="agent">The agent to save.</param>
    /// <param name="userId">Optional user key (GUID) for version tracking.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The saved agent.</returns>
    Task<AIAgent> SaveAsync(AIAgent agent, Guid? userId = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a agent by its ID.
    /// </summary>
    /// <param name="id">The agent ID.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>True if deleted, false if not found.</returns>
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks if a agent with the given ID exists.
    /// </summary>
    /// <param name="id">The agent ID.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>True if exists.</returns>
    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks if any agents reference the specified profile.
    /// </summary>
    /// <param name="profileId">The profile ID to check.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>True if one or more agents reference the profile.</returns>
    Task<bool> ExistsWithProfileIdAsync(Guid profileId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks if a agent with the given alias exists.
    /// </summary>
    /// <param name="alias">The agent alias.</param>
    /// <param name="excludeId">Optional ID to exclude from the check (for updates).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>True if alias exists.</returns>
    Task<bool> AliasExistsAsync(string alias, Guid? excludeId = null, CancellationToken cancellationToken = default);
}
