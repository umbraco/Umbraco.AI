using Umbraco.AI.Agent.Core.Agents;
using Umbraco.Cms.Core;

namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// Reads and changes memories. Every call that takes a user key is checked through the resolver that owns
/// the memory's space type, and answers <see cref="AIMemoryOperationStatus.NotFound"/> when no resolver owns it
/// or the user has no access, so a memory the user can't see looks the same as one that isn't there.
/// </summary>
/// <remarks>
/// Expired memories, and held, replaced and forgotten ones more than 7 days after their last change, are
/// deleted whenever their space is read or written. Only active memories count against a space's cap: 30 for
/// "about you", 50 for any other space.
/// </remarks>
public interface IAIMemoryService
{
    /// <summary>
    /// Lists a space's active and held memories, oldest first. Held memories are for the saver to keep or
    /// discard, so only a user with write access to the space gets them; a read-only user gets active rows only.
    /// </summary>
    /// <param name="space">The space.</param>
    /// <param name="userKey">The user asking.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<Attempt<IReadOnlyList<AIMemory>?, AIMemoryOperationStatus>> ListMemoriesAsync(
        AIMemorySpace space,
        Guid userKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets one memory in whatever state it's in, as long as it is still within its 7 days. A held memory is
    /// not found for a user without write access to its space.
    /// </summary>
    /// <param name="id">The memory id.</param>
    /// <param name="userKey">The user asking.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<Attempt<AIMemory?, AIMemoryOperationStatus>> GetMemoryAsync(
        Guid id,
        Guid userKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves a new memory. Runs no save checks: the caller decides whether it is held.
    /// </summary>
    /// <param name="request">The memory.</param>
    /// <param name="userKey">The user saving it.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<Attempt<AIMemory?, AIMemoryOperationStatus>> SaveMemoryAsync(
        AIMemorySaveRequest request,
        Guid userKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Changes an active or held memory's text and end date.
    /// Runs the save checks first: a secret is refused with <see cref="AIMemoryOperationStatus.SecretRefused"/>, and
    /// another check's refusal with <see cref="AIMemoryOperationStatus.SaveRefused"/>. A check that would hold the
    /// memory doesn't stop a person's own edit.
    /// </summary>
    /// <param name="id">The memory id.</param>
    /// <param name="text">The new text.</param>
    /// <param name="expiresAt">The new end date, or <c>null</c> to clear it.</param>
    /// <param name="userKey">The user editing it.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<Attempt<AIMemory?, AIMemoryOperationStatus>> UpdateMemoryAsync(
        Guid id,
        string text,
        DateTime? expiresAt,
        Guid userKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Moves an active memory to another space, following the rules of a save.
    /// </summary>
    /// <param name="id">The memory id.</param>
    /// <param name="target">The space to move it to.</param>
    /// <param name="agentMode">The mode of the agent the move is for. "About you" needs <see cref="AIAgentMemoryMode.WorkAndPerson"/>.</param>
    /// <param name="userKey">The user moving it.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<Attempt<AIMemory?, AIMemoryOperationStatus>> MoveMemoryAsync(
        Guid id,
        AIMemorySpace target,
        AIAgentMemoryMode agentMode,
        Guid userKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Makes a held memory active, replacing the memories its save said it replaces.
    /// </summary>
    /// <param name="id">The memory id.</param>
    /// <param name="userKey">The user keeping it.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<Attempt<AIMemory?, AIMemoryOperationStatus>> KeepMemoryAsync(
        Guid id,
        Guid userKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Forgets an active memory. It is kept for 7 days as <see cref="AIMemoryStatus.Forgotten"/>.
    /// </summary>
    /// <param name="id">The memory id.</param>
    /// <param name="userKey">The user forgetting it.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<Attempt<AIMemory?, AIMemoryOperationStatus>> ForgetMemoryAsync(
        Guid id,
        Guid userKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Brings a forgotten memory back, if its space has room.
    /// </summary>
    /// <param name="id">The memory id.</param>
    /// <param name="userKey">The user restoring it.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<Attempt<AIMemory?, AIMemoryOperationStatus>> RestoreMemoryAsync(
        Guid id,
        Guid userKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a memory. Memories it replaced within the last 7 days turn active again, if the space has room.
    /// </summary>
    /// <param name="id">The memory id.</param>
    /// <param name="userKey">The user deleting it.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The deleted memory.</returns>
    Task<Attempt<AIMemory?, AIMemoryOperationStatus>> DeleteMemoryAsync(
        Guid id,
        Guid userKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes every memory in a space, whatever its status. For clean-up when what owns the space goes away.
    /// Publishes no notifications and checks no access.
    /// </summary>
    /// <param name="space">The space.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>How many were deleted.</returns>
    Task<int> DeleteMemoriesBySpaceAsync(AIMemorySpace space, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a user's "about you" and "you + this agent" memories, whatever their status. Publishes no
    /// notifications and checks no access.
    /// </summary>
    /// <param name="userKey">The user.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>How many were deleted.</returns>
    Task<int> DeleteMemoriesByUserAsync(Guid userKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes every "you + this agent" memory for an agent, whatever its status. Publishes no notifications
    /// and checks no access.
    /// </summary>
    /// <param name="agentId">The agent.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>How many were deleted.</returns>
    Task<int> DeleteMemoriesByAgentAsync(Guid agentId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a user's "let agents remember things about me" switch after the site policy: off under
    /// <c>NotAllowed</c>, otherwise the user's own choice, otherwise on under <c>Allowed</c> and off under <c>OptIn</c>.
    /// </summary>
    /// <param name="userKey">The user.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<bool> GetPersonalMemorySwitchAsync(Guid userKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stores a user's "let agents remember things about me" switch. Stored "about you" memories are untouched.
    /// </summary>
    /// <param name="userKey">The user.</param>
    /// <param name="enabled">The user's choice.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// Success, or <see cref="AIMemoryOperationStatus.AboutYouNotAllowed"/> when the site doesn't allow personal memory.
    /// </returns>
    Task<Attempt<AIMemoryOperationStatus>> SetPersonalMemorySwitchAsync(Guid userKey, bool enabled, CancellationToken cancellationToken = default);
}
