using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

using Umbraco.AI.Agent.Core.InlineAgents;
using Umbraco.AI.AGUI.Events;
using Umbraco.AI.AGUI.Models;
using Umbraco.Cms.Core.Models;

using MsAIAgent = Microsoft.Agents.AI.AIAgent;

namespace Umbraco.AI.Agent.Core.Agents;

/// <summary>
/// Service interface for agent management operations.
/// </summary>
public interface IAIAgentService
{
    private const string ExplicitUserGroupsNotSupported =
        "This IAIAgentService implementation doesn't support checking agents against explicit user groups. Override the overload that takes userGroupIds.";

    /// <summary>
    /// Gets a agent by its unique identifier.
    /// </summary>
    /// <param name="id">The agent ID.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The agent if found and the current user may use it, null otherwise.</returns>
    /// <remarks>
    /// An agent limited to user groups the current user is not in is treated as not found.
    /// Use <see cref="GetAgentAsync(Guid, bool, CancellationToken)"/> to manage agents the user can't use.
    /// </remarks>
    Task<AIAgent?> GetAgentAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a agent by its unique identifier, optionally including agents the current user may not use.
    /// </summary>
    /// <param name="id">The agent ID.</param>
    /// <param name="includeRestricted">
    /// Ask for managed access: return the agent even when it is limited to other user groups. Only honoured
    /// when the current user has the Manage agents right; otherwise it is ignored.
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The agent if found and visible to the caller, null otherwise.</returns>
    /// <remarks>
    /// The default implementation exists so that third-party implementations of this interface keep compiling;
    /// it ignores <paramref name="includeRestricted"/> and returns what <see cref="GetAgentAsync(Guid, CancellationToken)"/> does.
    /// </remarks>
    Task<AIAgent?> GetAgentAsync(Guid id, bool includeRestricted, CancellationToken cancellationToken = default)
        => GetAgentAsync(id, cancellationToken);

    /// <summary>
    /// Gets a agent by its unique identifier as seen by the given user groups, not the current user's.
    /// </summary>
    /// <param name="id">The agent ID.</param>
    /// <param name="userGroupIds">The keys of the user groups to check the agent's limit against.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The agent if found and usable by those groups, null otherwise.</returns>
    /// <remarks>
    /// For acting on behalf of someone else, such as an Automate workspace's service account. Managing
    /// agents never lifts the limit here. The default implementation exists so that third-party implementations
    /// of this interface keep compiling; it throws <see cref="NotSupportedException"/>, because it can't check
    /// a limit it doesn't know about.
    /// </remarks>
    Task<AIAgent?> GetAgentAsync(Guid id, IReadOnlyCollection<Guid> userGroupIds, CancellationToken cancellationToken = default)
        => throw new NotSupportedException(ExplicitUserGroupsNotSupported);

    /// <summary>
    /// Gets a agent by its unique identifier so it can be used (run, streamed, suggested for).
    /// </summary>
    /// <param name="id">The agent ID.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The agent when the current user may use it, null when there is no such agent.</returns>
    /// <exception cref="AIAgentNotAvailableException">Thrown if the agent exists but is limited to user groups the current user is not in.</exception>
    /// <remarks>
    /// Unlike <see cref="GetAgentAsync(Guid, CancellationToken)"/>, a limited agent is reported as refused, not as
    /// missing, so a caller can tell the two apart. Managing agents does not lift the limit. The default
    /// implementation exists so that third-party implementations of this interface keep compiling; it fails
    /// closed by returning what <see cref="GetAgentAsync(Guid, CancellationToken)"/> does, so a limited agent
    /// reads as missing.
    /// </remarks>
    Task<AIAgent?> GetAgentForUseAsync(Guid id, CancellationToken cancellationToken = default)
        => GetAgentAsync(id, cancellationToken);

    /// <summary>
    /// Gets a agent by its alias.
    /// </summary>
    /// <param name="alias">The agent alias.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The agent if found and the current user may use it, null otherwise.</returns>
    /// <remarks>
    /// An agent limited to user groups the current user is not in is treated as not found.
    /// </remarks>
    Task<AIAgent?> GetAgentByAliasAsync(string alias, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a agent by its alias, optionally including agents the current user may not use.
    /// </summary>
    /// <param name="alias">The agent alias.</param>
    /// <param name="includeRestricted">
    /// Ask for managed access: return the agent even when it is limited to other user groups. Only honoured
    /// when the current user has the Manage agents right; otherwise it is ignored.
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The agent if found and visible to the caller, null otherwise.</returns>
    /// <remarks>
    /// The default implementation exists so that third-party implementations of this interface keep compiling;
    /// it ignores <paramref name="includeRestricted"/> and returns what <see cref="GetAgentByAliasAsync(string, CancellationToken)"/> does.
    /// </remarks>
    Task<AIAgent?> GetAgentByAliasAsync(string alias, bool includeRestricted, CancellationToken cancellationToken = default)
        => GetAgentByAliasAsync(alias, cancellationToken);

    /// <summary>
    /// Gets a agent by its alias as seen by the given user groups, not the current user's.
    /// </summary>
    /// <param name="alias">The agent alias.</param>
    /// <param name="userGroupIds">The keys of the user groups to check the agent's limit against.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The agent if found and usable by those groups, null otherwise.</returns>
    /// <remarks>
    /// The default implementation exists so that third-party implementations of this interface keep compiling;
    /// it throws <see cref="NotSupportedException"/>, because it can't check a limit it doesn't know about.
    /// </remarks>
    Task<AIAgent?> GetAgentByAliasAsync(string alias, IReadOnlyCollection<Guid> userGroupIds, CancellationToken cancellationToken = default)
        => throw new NotSupportedException(ExplicitUserGroupsNotSupported);

    /// <summary>
    /// Gets a agent by its alias so it can be used (run, streamed, suggested for).
    /// </summary>
    /// <param name="alias">The agent alias.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The agent when the current user may use it, null when there is no such agent.</returns>
    /// <exception cref="AIAgentNotAvailableException">Thrown if the agent exists but is limited to user groups the current user is not in.</exception>
    /// <remarks>
    /// The default implementation exists so that third-party implementations of this interface keep compiling;
    /// it fails closed by returning what <see cref="GetAgentByAliasAsync(string, CancellationToken)"/> does, so a
    /// limited agent reads as missing.
    /// </remarks>
    Task<AIAgent?> GetAgentForUseByAliasAsync(string alias, CancellationToken cancellationToken = default)
        => GetAgentByAliasAsync(alias, cancellationToken);

    /// <summary>
    /// Gets all Agents the current user may use.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The agents that are not limited, or are limited to a group the current user is in.</returns>
    Task<IEnumerable<AIAgent>> GetAgentsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a paged list of Agents with optional filtering.
    /// </summary>
    /// <param name="skip">Number of items to skip.</param>
    /// <param name="take">Number of items to take.</param>
    /// <param name="filter">Optional filter string for name/alias.</param>
    /// <param name="profileId">Optional profile ID filter.</param>
    /// <param name="surfaceId">Optional surface ID filter.</param>
    /// <param name="isActive">Optional active status filter.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A tuple containing the filtered/paginated agents and the total count.</returns>
    /// <remarks>Only agents the current user may use are returned.</remarks>
    Task<(IEnumerable<AIAgent> Items, int Total)> GetAgentsPagedAsync(
        int skip,
        int take,
        string? filter = null,
        Guid? profileId = null,
        string? surfaceId = null,
        bool? isActive = null,
        AIAgentType? agentType = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a paged list of Agents with optional filtering, optionally including agents the current user may not use.
    /// </summary>
    /// <param name="skip">Number of items to skip.</param>
    /// <param name="take">Number of items to take.</param>
    /// <param name="filter">Optional filter string for name/alias.</param>
    /// <param name="profileId">Optional profile ID filter.</param>
    /// <param name="surfaceId">Optional surface ID filter.</param>
    /// <param name="isActive">Optional active status filter.</param>
    /// <param name="agentType">Optional agent type filter.</param>
    /// <param name="includeRestricted">
    /// Ask for managed access: return every agent, limited or not. Only honoured when the current user has
    /// the Manage agents right; otherwise it is ignored.
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A tuple containing the filtered/paginated agents and the total count.</returns>
    /// <remarks>
    /// The default implementation exists so that third-party implementations of this interface keep compiling;
    /// it ignores <paramref name="includeRestricted"/> and returns what the overload without it does.
    /// </remarks>
    Task<(IEnumerable<AIAgent> Items, int Total)> GetAgentsPagedAsync(
        int skip,
        int take,
        string? filter,
        Guid? profileId,
        string? surfaceId,
        bool? isActive,
        AIAgentType? agentType,
        bool includeRestricted,
        CancellationToken cancellationToken = default)
        => GetAgentsPagedAsync(skip, take, filter, profileId, surfaceId, isActive, agentType, cancellationToken);

    /// <summary>
    /// Gets a paged list of Agents with optional filtering, as seen by the given user groups, not the current user's.
    /// </summary>
    /// <param name="skip">Number of items to skip.</param>
    /// <param name="take">Number of items to take.</param>
    /// <param name="filter">Optional filter string for name/alias.</param>
    /// <param name="profileId">Optional profile ID filter.</param>
    /// <param name="surfaceId">Optional surface ID filter.</param>
    /// <param name="isActive">Optional active status filter.</param>
    /// <param name="agentType">Optional agent type filter.</param>
    /// <param name="userGroupIds">The keys of the user groups to check each agent's limit against.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A tuple containing the filtered/paginated agents and the total count.</returns>
    /// <remarks>
    /// For acting on behalf of someone else, such as an Automate workspace's service account. Managing
    /// agents never lifts the limit here. The default implementation exists so that third-party implementations
    /// of this interface keep compiling; it throws <see cref="NotSupportedException"/>, because it can't check
    /// a limit it doesn't know about.
    /// </remarks>
    Task<(IEnumerable<AIAgent> Items, int Total)> GetAgentsPagedAsync(
        int skip,
        int take,
        string? filter,
        Guid? profileId,
        string? surfaceId,
        bool? isActive,
        AIAgentType? agentType,
        IReadOnlyCollection<Guid> userGroupIds,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException(ExplicitUserGroupsNotSupported);

    /// <summary>
    /// Gets all agents that belong to a specific surface.
    /// </summary>
    /// <param name="surfaceId">The surface ID to filter by.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Agents the current user may use that have the specified surface ID in their SurfaceIds.</returns>
    Task<IEnumerable<AIAgent>> GetAgentsBySurfaceAsync(string surfaceId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Save a agent (insert if new, update if exists) with validation.
    /// If agent.Id is Guid.Empty, a new Guid will be generated.
    /// </summary>
    /// <param name="agent">The agent to save.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The saved agent.</returns>
    Task<AIAgent> SaveAgentAsync(AIAgent agent, CancellationToken cancellationToken = default);

    /// <summary>
    /// Detaches an agent from its template, for good.
    /// </summary>
    /// <param name="id">The agent ID.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The detached agent, or null if there is no such agent.</returns>
    /// <exception cref="InvalidOperationException">Thrown if the agent isn't linked to a template.</exception>
    /// <remarks>
    /// <para>
    /// The agent keeps behaving as it did: the values it ran with, its template's combined with its own, are
    /// written into its own fields, and its <see cref="AIAgent.TemplateId"/> is cleared. When the template
    /// isn't installed, only the agent's own values are kept. The change is saved like any other edit, with
    /// notifications and a new version, so a rollback can restore the link.
    /// </para>
    /// <para>
    /// The default implementation exists so that third-party implementations of this interface keep
    /// compiling; it throws <see cref="NotSupportedException"/>.
    /// </para>
    /// </remarks>
    Task<AIAgent?> DetachAgentFromTemplateAsync(Guid id, CancellationToken cancellationToken = default)
        => throw new NotSupportedException("This agent service doesn't support detaching agents from templates.");

    /// <summary>
    /// Deletes a agent.
    /// </summary>
    /// <param name="id">The agent ID.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>True if deleted, false if not found.</returns>
    Task<bool> DeleteAgentAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks if a agent with the given alias exists.
    /// </summary>
    /// <param name="alias">The agent alias.</param>
    /// <param name="excludeId">Optional ID to exclude from the check.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>True if alias exists.</returns>
    Task<bool> AgentAliasExistsAsync(string alias, Guid? excludeId = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks whether any agents reference the specified profile.
    /// </summary>
    /// <param name="profileId">The profile ID to check.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>True if one or more agents reference the profile, otherwise false.</returns>
    Task<bool> AgentsExistWithProfileAsync(Guid profileId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the tools that are allowed for the specified agent.
    /// Includes system tools (always) + user tools matching agent configuration.
    /// If user group IDs are provided, applies user group permission overrides.
    /// </summary>
    /// <param name="agent">The agent.</param>
    /// <param name="userGroupIds">Optional user group IDs to resolve permission overrides. If null, uses current user's groups.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Collection of allowed tool IDs.</returns>
    Task<IReadOnlyList<string>> GetAllowedToolIdsAsync(
        AIAgent agent,
        IEnumerable<Guid>? userGroupIds = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Validates that a specific tool call is permitted for the agent.
    /// If user group IDs are provided, applies user group permission overrides.
    /// </summary>
    /// <param name="agent">The agent.</param>
    /// <param name="toolId">The tool ID being called.</param>
    /// <param name="userGroupIds">Optional user group IDs to resolve permission overrides. If null, uses current user's groups.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>True if tool is allowed, false otherwise.</returns>
    Task<bool> IsToolAllowedAsync(
        AIAgent agent,
        string toolId,
        IEnumerable<Guid>? userGroupIds = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Selects the most appropriate agent for a user prompt from agents available in the given context.
    /// </summary>
    /// <param name="userPrompt">The user's message to classify.</param>
    /// <param name="surfaceId">The surface ID to filter agents (e.g., "copilot").</param>
    /// <param name="context">The current availability context (section, entity type, etc.).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The selected agent, or null if no agents available in this context.</returns>
    /// <remarks>
    /// Builds a single-message <c>IAIAgentSelectionService.SelectAgentAsync</c> input (no context
    /// items, no previous-turn agent) and returns its result's agent. The pluggable selector chain -
    /// including any custom <c>IAIAgentSelector</c> registrations - runs exactly as it does for an
    /// <c>auto</c> request.
    /// </remarks>
    [Obsolete("Use IAIAgentSelectionService.SelectAgentAsync. Will be removed in v20")]
    Task<AIAgent?> SelectAgentForPromptAsync(
        string userPrompt,
        string surfaceId,
        AgentAvailabilityContext context,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Runs a persisted agent with a one-shot execution, including notification publishing.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Orchestrates the complete agent lifecycle: resolves the agent by ID, validates it is active,
    /// applies execution options (profile/context/permission overrides), publishes notifications,
    /// and returns the agent response.
    /// </para>
    /// </remarks>
    /// <param name="agentId">The agent ID.</param>
    /// <param name="messages">The chat messages to send to the agent.</param>
    /// <param name="options">Optional execution options for overrides.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The agent response.</returns>
    /// <exception cref="AIAgentNotAvailableException">Thrown if the agent is limited to user groups the caller is not in.</exception>
    /// <exception cref="InvalidOperationException">Thrown if agent not found, inactive, or execution cancelled.</exception>
    Task<AgentResponse> RunAgentAsync(
        Guid agentId,
        IEnumerable<ChatMessage> messages,
        AIAgentExecutionOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Runs a persisted agent by alias with a one-shot execution, including notification publishing.
    /// </summary>
    /// <param name="agentAlias">The agent alias.</param>
    /// <param name="messages">The chat messages to send to the agent.</param>
    /// <param name="options">Optional execution options for overrides.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The agent response.</returns>
    /// <exception cref="AIAgentNotAvailableException">Thrown if the agent is limited to user groups the caller is not in.</exception>
    /// <exception cref="InvalidOperationException">Thrown if agent not found, inactive, or execution cancelled.</exception>
    Task<AgentResponse> RunAgentAsync(
        string agentAlias,
        IEnumerable<ChatMessage> messages,
        AIAgentExecutionOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Streams a persisted agent execution with M.E.AI types, including notification publishing.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Orchestrates the complete agent lifecycle: resolves the agent by ID, validates it is active,
    /// applies execution options, publishes notifications, and streams agent response updates.
    /// </para>
    /// </remarks>
    /// <param name="agentId">The agent ID.</param>
    /// <param name="messages">The chat messages to send to the agent.</param>
    /// <param name="options">Optional execution options for overrides.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>An async enumerable of agent response updates.</returns>
    /// <exception cref="AIAgentNotAvailableException">Thrown if the agent is limited to user groups the caller is not in.</exception>
    /// <exception cref="InvalidOperationException">Thrown if agent not found, inactive, or execution cancelled.</exception>
    IAsyncEnumerable<AgentResponseUpdate> StreamAgentAsync(
        Guid agentId,
        IEnumerable<ChatMessage> messages,
        AIAgentExecutionOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Streams a persisted agent by alias with M.E.AI types, including notification publishing.
    /// </summary>
    /// <param name="agentAlias">The agent alias.</param>
    /// <param name="messages">The chat messages to send to the agent.</param>
    /// <param name="options">Optional execution options for overrides.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>An async enumerable of agent response updates.</returns>
    /// <exception cref="AIAgentNotAvailableException">Thrown if the agent is limited to user groups the caller is not in.</exception>
    /// <exception cref="InvalidOperationException">Thrown if agent not found, inactive, or execution cancelled.</exception>
    IAsyncEnumerable<AgentResponseUpdate> StreamAgentAsync(
        string agentAlias,
        IEnumerable<ChatMessage> messages,
        AIAgentExecutionOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Streams an agent execution with AG-UI events.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This method orchestrates the complete agent lifecycle:
    /// <list type="bullet">
    ///   <item>Resolves the agent by ID or alias</item>
    ///   <item>Creates a runtime context scope</item>
    ///   <item>Populates context with contributors</item>
    ///   <item>Creates the MAF agent (inside the scope so context is available)</item>
    ///   <item>Streams AG-UI events from the agent execution</item>
    /// </list>
    /// </para>
    /// </remarks>
    /// <param name="agentId">The agent ID.</param>
    /// <param name="request">The AG-UI run request containing messages, tools, and context.</param>
    /// <param name="frontendTools">Frontend tools with metadata for permission filtering.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Async enumerable of AG-UI events.</returns>
    /// <exception cref="AIAgentNotAvailableException">
    /// Thrown when the stream is first enumerated, if the agent is limited to user groups the caller is not in.
    /// </exception>
    IAsyncEnumerable<IAGUIEvent> StreamAgentAGUIAsync(
        Guid agentId,
        AGUIRunRequest request,
        IEnumerable<AIFrontendTool>? frontendTools,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Streams an agent execution with AG-UI events and execution options controlling overrides.
    /// </summary>
    /// <param name="agentId">The agent ID.</param>
    /// <param name="request">The AG-UI run request containing messages, tools, and context.</param>
    /// <param name="frontendTools">Frontend tools with metadata for permission filtering.</param>
    /// <param name="options">Options controlling profile and context overrides.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Async enumerable of AG-UI events.</returns>
    /// <exception cref="AIAgentNotAvailableException">
    /// Thrown when the stream is first enumerated, if the agent is limited to user groups the caller is not in.
    /// </exception>
    IAsyncEnumerable<IAGUIEvent> StreamAgentAGUIAsync(
        Guid agentId,
        AGUIRunRequest request,
        IEnumerable<AIFrontendTool>? frontendTools,
        AIAgentExecutionOptions options,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a reusable inline agent — an agent that runs purely in code without
    /// being managed through the backoffice UI.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The returned agent participates in the full middleware pipeline (auditing, tracking,
    /// guardrails, telemetry) and can use profiles and registered tools. It is not persisted
    /// and does not appear in the backoffice.
    /// </para>
    /// <para>
    /// The agent can be reused for multiple executions — each <c>RunAsync</c> or
    /// <c>RunStreamingAsync</c> call creates a fresh runtime context scope automatically.
    /// </para>
    /// <para>
    /// <strong>Note:</strong> Calling <c>RunAsync</c>/<c>RunStreamingAsync</c> directly on
    /// the returned agent does not publish <see cref="AIAgentExecutingNotification"/> or
    /// <see cref="AIAgentExecutedNotification"/>. Use <see cref="RunAgentAsync"/> or
    /// <see cref="StreamAgentAsync"/> for notification support.
    /// </para>
    /// </remarks>
    /// <param name="configure">Action to configure the inline agent via the builder.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A MAF <see cref="MsAIAgent"/> ready for use with RunAsync/RunStreamingAsync.</returns>
    Task<MsAIAgent> CreateInlineAgentAsync(
        Action<AIInlineAgentBuilder> configure,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Runs an inline agent with a one-shot execution, including notification publishing.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This is a convenience method that creates the inline agent, publishes
    /// <see cref="AIAgentExecutingNotification"/>, executes the agent, and publishes
    /// <see cref="AIAgentExecutedNotification"/>.
    /// </para>
    /// </remarks>
    /// <param name="configure">Action to configure the inline agent via the builder.</param>
    /// <param name="messages">The chat messages to send to the agent.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The agent response.</returns>
    Task<AgentResponse> RunAgentAsync(
        Action<AIInlineAgentBuilder> configure,
        IEnumerable<ChatMessage> messages,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Streams an inline agent execution, including notification publishing.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This is a convenience method that creates the inline agent, publishes
    /// <see cref="AIAgentExecutingNotification"/>, streams the agent execution, and publishes
    /// <see cref="AIAgentExecutedNotification"/> when complete.
    /// </para>
    /// </remarks>
    /// <param name="configure">Action to configure the inline agent via the builder.</param>
    /// <param name="messages">The chat messages to send to the agent.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>An async enumerable of agent response updates.</returns>
    IAsyncEnumerable<AgentResponseUpdate> StreamAgentAsync(
        Action<AIInlineAgentBuilder> configure,
        IEnumerable<ChatMessage> messages,
        CancellationToken cancellationToken = default);
}
