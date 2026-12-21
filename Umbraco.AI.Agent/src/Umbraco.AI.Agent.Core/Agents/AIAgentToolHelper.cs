using Umbraco.AI.Agent.Extensions;
using Umbraco.AI.Core.Tools;

namespace Umbraco.AI.Agent.Core.Agents;

/// <summary>
/// Helper for resolving tool permissions for agents.
/// </summary>
internal static class AIAgentToolHelper
{
    /// <summary>
    /// Computes the list of allowed tool IDs for the specified agent.
    /// Applies user group permission overrides if provided.
    /// </summary>
    /// <param name="agent">The agent.</param>
    /// <param name="toolCollection">The tool collection.</param>
    /// <param name="userGroupIds">Optional user group IDs to apply permission overrides.</param>
    /// <returns>List of allowed tool IDs (deduplicated, case-insensitive).</returns>
    public static IReadOnlyList<string> GetAllowedToolIds(
        AIAgent agent,
        AIToolCollection toolCollection,
        IEnumerable<Guid>? userGroupIds = null)
    {
        ArgumentNullException.ThrowIfNull(agent);
        ArgumentNullException.ThrowIfNull(toolCollection);

        var allowedTools = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var deniedTools = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // 1. Always include system tools (cannot be denied)
        var systemToolIds = toolCollection
            .Where(t => t is IAISystemTool)
            .Select(t => t.Id);
        foreach (var toolId in systemToolIds)
        {
            allowedTools.Add(toolId);
        }

        // 2. Get standard config; if not a standard agent, return system tools only
        AIStandardAgentConfig? config = agent.GetStandardConfig();
        if (config is null)
        {
            return allowedTools.ToList();
        }

        // 3. Add agent default tool IDs
        foreach (var toolId in config.AllowedToolIds)
        {
            allowedTools.Add(toolId);
        }

        var userGroupIdList = userGroupIds?.ToList();

        // 4. Add tools from the allowed scopes: the agent's default scopes plus every scope the user's
        //    groups allow. Front-end tools resolve their scopes the same way, in IsFrontendToolAllowed.
        foreach (var scope in GetAllowedToolScopeIds(config, userGroupIdList))
        {
            var scopeToolIds = toolCollection.GetByScope(scope)
                .Where(t => t is not IAISystemTool) // Don't duplicate system tools
                .Select(t => t.Id);
            foreach (var toolId in scopeToolIds)
            {
                allowedTools.Add(toolId);
            }
        }

        // 5. Apply user group overrides if provided
        if (userGroupIdList is not null)
        {
            foreach (var userGroupId in userGroupIdList)
            {
                if (config.UserGroupPermissions.TryGetValue(userGroupId, out var permissions))
                {
                    // 5a. Add allowed tool IDs from user group
                    foreach (var toolId in permissions.AllowedToolIds)
                    {
                        allowedTools.Add(toolId);
                    }

                    // 5b. Track denied tool IDs from user group
                    foreach (var toolId in permissions.DeniedToolIds)
                    {
                        deniedTools.Add(toolId);
                    }

                    // 5c. Track denied tools from denied scopes from user group
                    foreach (var scope in permissions.DeniedToolScopeIds)
                    {
                        var scopeToolIds = toolCollection.GetByScope(scope)
                            .Select(t => t.Id);
                        foreach (var toolId in scopeToolIds)
                        {
                            deniedTools.Add(toolId);
                        }
                    }
                }
            }
        }

        // 6. Remove denied tools (except system tools)
        var systemToolIdSet = new HashSet<string>(systemToolIds, StringComparer.OrdinalIgnoreCase);
        allowedTools.ExceptWith(deniedTools.Where(id => !systemToolIdSet.Contains(id)));

        // 7. Return as list
        return allowedTools.ToList();
    }

    /// <summary>
    /// Checks whether a front-end tool is allowed on the agent for the given user groups: granted by name,
    /// by the agent's default scopes or by a scope one of the user groups allows, and not denied by any of
    /// them. This resolves scopes the same way <see cref="GetAllowedToolIds"/> does for backend tools.
    /// </summary>
    /// <remarks>
    /// Front-end tools aren't in the <see cref="AIToolCollection"/>, so they're matched on the scope they
    /// declare instead of by expanding allowed scopes to tool IDs.
    /// </remarks>
    /// <param name="agent">The agent.</param>
    /// <param name="toolName">The front-end tool's name.</param>
    /// <param name="scopeId">The front-end tool's scope, if any.</param>
    /// <param name="allowedToolIds">The tool IDs allowed for the agent and user groups, from <see cref="GetAllowedToolIds"/>.</param>
    /// <param name="userGroupIds">The acting user's user group IDs.</param>
    /// <returns>True if the tool is allowed, false otherwise.</returns>
    public static bool IsFrontendToolAllowed(
        AIAgent agent,
        string toolName,
        string? scopeId,
        IReadOnlyCollection<string> allowedToolIds,
        IEnumerable<Guid>? userGroupIds)
    {
        ArgumentNullException.ThrowIfNull(agent);
        ArgumentNullException.ThrowIfNull(allowedToolIds);

        AIStandardAgentConfig? config = agent.GetStandardConfig();
        if (config is null)
        {
            return false;
        }

        var userGroupIdList = userGroupIds?.ToList();

        var isGranted = allowedToolIds.Contains(toolName, StringComparer.OrdinalIgnoreCase)
            || (scopeId is not null && GetAllowedToolScopeIds(config, userGroupIdList).Contains(scopeId));

        return isGranted && !IsFrontendToolDenied(agent, toolName, scopeId, userGroupIdList);
    }

    /// <summary>
    /// Gets the tool scope IDs the agent allows for the given user groups: its default scopes plus every
    /// scope one of the user groups allows. Denies aren't applied here.
    /// </summary>
    private static HashSet<string> GetAllowedToolScopeIds(AIStandardAgentConfig config, IEnumerable<Guid>? userGroupIds)
    {
        var scopeIds = new HashSet<string>(config.AllowedToolScopeIds, StringComparer.OrdinalIgnoreCase);

        if (userGroupIds is not null)
        {
            foreach (var userGroupId in userGroupIds)
            {
                if (config.UserGroupPermissions.TryGetValue(userGroupId, out var permissions))
                {
                    scopeIds.UnionWith(permissions.AllowedToolScopeIds);
                }
            }
        }

        return scopeIds;
    }

    /// <summary>
    /// Checks whether any of the given user groups deny a front-end tool on the agent, by tool name or by
    /// scope. A deny wins over every grant, the same as for backend tools in <see cref="GetAllowedToolIds"/>.
    /// </summary>
    /// <remarks>
    /// Front-end tools aren't in the <see cref="AIToolCollection"/>, so a denied scope can't be expanded to
    /// them there; they are matched on the scope they declare instead.
    /// </remarks>
    /// <param name="agent">The agent.</param>
    /// <param name="toolName">The front-end tool's name.</param>
    /// <param name="scopeId">The front-end tool's scope, if any.</param>
    /// <param name="userGroupIds">The acting user's user group IDs.</param>
    /// <returns>True if any of the user groups deny the tool, false otherwise.</returns>
    public static bool IsFrontendToolDenied(
        AIAgent agent,
        string toolName,
        string? scopeId,
        IEnumerable<Guid>? userGroupIds)
    {
        ArgumentNullException.ThrowIfNull(agent);

        AIStandardAgentConfig? config = agent.GetStandardConfig();
        if (config is null || userGroupIds is null)
        {
            return false;
        }

        foreach (var userGroupId in userGroupIds)
        {
            if (!config.UserGroupPermissions.TryGetValue(userGroupId, out var permissions))
            {
                continue;
            }

            if (permissions.DeniedToolIds.Contains(toolName, StringComparer.OrdinalIgnoreCase)
                || (scopeId is not null && permissions.DeniedToolScopeIds.Contains(scopeId, StringComparer.OrdinalIgnoreCase)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Checks if a specific tool is allowed for the agent.
    /// Applies user group permission overrides if provided.
    /// </summary>
    /// <param name="agent">The agent.</param>
    /// <param name="toolId">The tool ID to check.</param>
    /// <param name="toolCollection">The tool collection.</param>
    /// <param name="userGroupIds">Optional user group IDs to apply permission overrides.</param>
    /// <returns>True if the tool is allowed, false otherwise.</returns>
    public static bool IsToolAllowed(
        AIAgent agent,
        string toolId,
        AIToolCollection toolCollection,
        IEnumerable<Guid>? userGroupIds = null)
    {
        ArgumentNullException.ThrowIfNull(agent);
        ArgumentException.ThrowIfNullOrWhiteSpace(toolId);
        ArgumentNullException.ThrowIfNull(toolCollection);

        // Non-standard agents have no tool permissions beyond system tools
        if (agent.GetStandardConfig() is null)
        {
            return toolCollection.Any(t => t is IAISystemTool && string.Equals(t.Id, toolId, StringComparison.OrdinalIgnoreCase));
        }

        // Get all allowed tool IDs (includes user group overrides if provided)
        var allowedToolIds = GetAllowedToolIds(agent, toolCollection, userGroupIds);

        // Check if the tool ID is in the allowed list
        return allowedToolIds.Contains(toolId, StringComparer.OrdinalIgnoreCase);
    }
}
