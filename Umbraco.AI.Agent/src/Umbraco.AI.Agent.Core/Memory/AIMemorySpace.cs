namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// A place memories are kept and loaded from, such as one user's "about you" list.
/// </summary>
/// <param name="SpaceType">The kind of space, for example <see cref="AIMemorySpaceTypes.User"/>.</param>
/// <param name="SpaceKey">The key of what owns the space: a user key, project id or conversation id.</param>
/// <param name="AgentId">The agent, set only for <see cref="AIMemorySpaceTypes.UserAgent"/>.</param>
/// <param name="DisplayName">A name to show for the space. Not stored.</param>
public sealed record AIMemorySpace(string SpaceType, Guid SpaceKey, Guid? AgentId = null, string? DisplayName = null);
