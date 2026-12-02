namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// Stores memories. Internal: use the memory service for external access.
/// </summary>
internal interface IAIMemoryRepository
{
    /// <summary>
    /// Gets a memory by id, or <c>null</c> when it isn't stored.
    /// </summary>
    Task<AIMemory?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets every memory in a space, whatever its status, oldest first.
    /// </summary>
    Task<IReadOnlyList<AIMemory>> GetBySpaceAsync(AIMemorySpace space, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds a memory.
    /// </summary>
    Task<AIMemory> AddAsync(AIMemory memory, CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves changes to a stored memory.
    /// </summary>
    Task<AIMemory> UpdateAsync(AIMemory memory, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a memory. Returns <c>false</c> when it wasn't stored.
    /// </summary>
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the memories whose end date has passed, and the replaced and forgotten ones last
    /// changed before <paramref name="staleBefore"/>, in one space. Returns how many were deleted.
    /// </summary>
    Task<int> DeleteStaleAsync(AIMemorySpace space, DateTime now, DateTime staleBefore, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes every memory in a space, whatever its status. Returns how many were deleted.
    /// </summary>
    Task<int> DeleteBySpaceAsync(AIMemorySpace space, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes every memory of one space type that belongs to one owner, across all agents.
    /// Returns how many were deleted.
    /// </summary>
    Task<int> DeleteBySpaceKeyAsync(string spaceType, Guid spaceKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes every memory of one space type that belongs to one agent. Returns how many were deleted.
    /// </summary>
    Task<int> DeleteByAgentAsync(string spaceType, Guid agentId, CancellationToken cancellationToken = default);
}
