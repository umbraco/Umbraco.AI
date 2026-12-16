using System.Text.Json;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Agent.Core.Surfaces;
using Umbraco.AI.Agent.Core.Workflows;
using Umbraco.AI.Core.Chat;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.AI.Core.Tools;
using Umbraco.AI.Core.Tools.Scopes;
using Umbraco.AI.Agent.Extensions;
using Umbraco.AI.Extensions;
using Umbraco.Cms.Core.Security;
using AgentConstants = Umbraco.AI.Agent.Core.Constants;
using CoreConstants = Umbraco.AI.Core.Constants;
using UmbracoAIAgent = Umbraco.AI.Agent.Core.Agents.AIAgent;
using MsAIAgent = Microsoft.Agents.AI.AIAgent;

namespace Umbraco.AI.Agent.Core.Chat;

/// <summary>
/// Factory for creating MAF AIAgent instances from agent definitions.
/// </summary>
internal sealed class AIAgentFactory : IAIAgentFactory
{
    private readonly IAIRuntimeContextScopeProvider _runtimeContextScopeProvider;
    private readonly AIRuntimeContextContributorCollection _contextContributors;
    private readonly IAIProfileService _profileService;
    private readonly IAIChatClientFactory _chatClientFactory;
    private readonly AIToolCollection _toolCollection;
    private readonly AIToolScopeCollection _toolScopeCollection;
    private readonly IAIFunctionFactory _functionFactory;
    private readonly AIAgentWorkflowCollection _workflowCollection;
    private readonly AIAgentSurfaceCollection _surfaceCollection;
    private readonly AIMemoryContextProviderFactory _memoryProviderFactory;
    private readonly IBackOfficeSecurityAccessor? _backOfficeSecurityAccessor;

    /// <summary>
    /// Initializes a new instance of the <see cref="AIAgentFactory"/> class.
    /// </summary>
    public AIAgentFactory(
        IAIRuntimeContextScopeProvider runtimeContextScopeProvider,
        AIRuntimeContextContributorCollection contextContributors,
        IAIProfileService profileService,
        IAIChatClientFactory chatClientFactory,
        AIToolCollection toolCollection,
        AIToolScopeCollection toolScopeCollection,
        IAIFunctionFactory functionFactory,
        AIAgentWorkflowCollection workflowCollection,
        AIAgentSurfaceCollection surfaceCollection,
        AIMemoryContextProviderFactory memoryProviderFactory,
        IBackOfficeSecurityAccessor? backOfficeSecurityAccessor = null)
    {
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _runtimeContextScopeProvider = runtimeContextScopeProvider ?? throw new ArgumentNullException(nameof(runtimeContextScopeProvider));
        _contextContributors = contextContributors ?? throw new ArgumentNullException(nameof(contextContributors));
        _profileService = profileService ?? throw new ArgumentNullException(nameof(profileService));
        _chatClientFactory = chatClientFactory ?? throw new ArgumentNullException(nameof(chatClientFactory));
        _toolCollection = toolCollection ?? throw new ArgumentNullException(nameof(toolCollection));
        _toolScopeCollection = toolScopeCollection ?? throw new ArgumentNullException(nameof(toolScopeCollection));
        _functionFactory = functionFactory ?? throw new ArgumentNullException(nameof(functionFactory));
        _workflowCollection = workflowCollection ?? throw new ArgumentNullException(nameof(workflowCollection));
        _surfaceCollection = surfaceCollection ?? throw new ArgumentNullException(nameof(surfaceCollection));
        _memoryProviderFactory = memoryProviderFactory ?? throw new ArgumentNullException(nameof(memoryProviderFactory));
    }

    /// <inheritdoc />
    public Task<MsAIAgent> CreateAgentAsync(
        UmbracoAIAgent agent,
        IEnumerable<AIRequestContextItem>? contextItems = null,
        IEnumerable<AITool>? additionalTools = null,
        IReadOnlyDictionary<string, object?>? additionalProperties = null,
        AIApprovalPolicy approvalPolicy = AIApprovalPolicy.Interactive,
        CancellationToken cancellationToken = default)
        => CreateAgentAsync(agent, chatHistoryProvider: null, contextItems, additionalTools, additionalProperties, approvalPolicy, cancellationToken);

    /// <inheritdoc />
    public async Task<MsAIAgent> CreateAgentAsync(
        UmbracoAIAgent agent,
        ChatHistoryProvider? chatHistoryProvider,
        IEnumerable<AIRequestContextItem>? contextItems = null,
        IEnumerable<AITool>? additionalTools = null,
        IReadOnlyDictionary<string, object?>? additionalProperties = null,
        AIApprovalPolicy approvalPolicy = AIApprovalPolicy.Interactive,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(agent);

        additionalProperties = WithAssignedKnowledgeSets(agent, additionalProperties);

        MsAIAgent innerAgent = agent.AgentType switch
        {
            AIAgentType.Standard => await CreateStandardAgentAsync(agent, chatHistoryProvider, contextItems, additionalTools, additionalProperties, approvalPolicy, cancellationToken),
            AIAgentType.Orchestrated => await CreateOrchestratedAgentAsync(
                agent,
                agent.GetOrchestratedConfig()
                    ?? throw new InvalidOperationException(
                        $"Agent '{agent.Name}' (ID: {agent.Id}) has type '{AIAgentType.Orchestrated}' but no orchestrated config."),
                cancellationToken),
            _ => throw new InvalidOperationException(
                $"Unsupported agent type '{agent.AgentType}' for agent '{agent.Name}' (ID: {agent.Id})."),
        };

        // Wrap in scoped decorator (passes scope provider, contributors, and metadata)
        return new ScopedAIAgent(
            innerAgent,
            agent,
            contextItems ?? [],
            additionalTools,
            additionalProperties,
            _runtimeContextScopeProvider,
            _contextContributors);
    }

    private async Task<MsAIAgent> CreateStandardAgentAsync(
        UmbracoAIAgent agent,
        ChatHistoryProvider? chatHistoryProvider,
        IEnumerable<AIRequestContextItem>? contextItems,
        IEnumerable<AITool>? additionalTools,
        IReadOnlyDictionary<string, object?>? additionalProperties,
        AIApprovalPolicy approvalPolicy,
        CancellationToken cancellationToken)
    {
        // STEP 1: Get allowed tool IDs (permission check)
        //         Prefer the caller's already-resolved set: AIAgentService computes it with the
        //         acting user's group permissions (and any explicit UserGroupIds override) and is
        //         the only place that knows them. Recomputing here from the agent's own defaults
        //         would silently drop every per-user-group allow and deny.
        //         For direct callers that supply nothing, fall back to resolving the current
        //         backoffice user's groups rather than ignoring group permissions altogether.
        var allowedToolIds = GetSuppliedAllowedToolIds(additionalProperties)
            ?? AIAgentToolHelper.GetAllowedToolIds(agent, _toolCollection, GetCurrentUserGroupIds());

        // STEP 2: Create runtime context and run contributors
        //         This provides context to the LLM via system messages (section, entity, user)
        AIRuntimeContext? runtimeContext = null;
        if (contextItems?.Any() == true)
        {
            runtimeContext = new AIRuntimeContext(contextItems);
            foreach (var contributor in _contextContributors)
            {
                contributor.Contribute(runtimeContext);
            }
        }

        // STEP 3: Build tool list with ALL allowed backend tools (no context filtering)
        //         Backend tools are NOT filtered by context - they're cross-context
        //         The LLM uses:
        //         - Runtime context (section, entity) from system messages
        //         - Tool metadata (ForEntityTypes) from enriched descriptions
        //         - User's question
        //         to make informed decisions about which tools to use
        //
        //         Destructive non-system tools are gated for approval per the resolved
        //         AIApprovalPolicy:
        //           - Interactive → wrap in ApprovalRequiredAIFunction (MEAI emits
        //                           ToolApprovalRequestContent instead of executing inline)
        //           - DenyAll     → wrap in ApprovalDeniedAIFunction (skip + tell the model),
        //                           so non-interactive runs complete without stalling
        //           - AllowAll    → leave unwrapped (executes; captured by audit middleware)
        //           - DenyApprovalRequired → leave tools that don't require approval unwrapped,
        //                           wrap the rest in ApprovalDeniedAIFunction
        var destructiveToolIds = allowedToolIds
            .Select(id => _toolCollection.GetById(id))
            .Where(t => t is not null && t.IsDestructive && t is not IAISystemTool)
            .Select(t => t!.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var approvalRequiredToolIds = destructiveToolIds
            .Where(id => _toolCollection.GetById(id)?.RequiresApproval == true)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Contextual surfaces (e.g. copilot) act only on the item the user has open, via their
        // context-bound frontend tools. A destructive backend tool can mutate arbitrary content by
        // id, which would let such a surface reach outside that context. So for a surface that
        // declares RestrictsDestructiveBackendTools, we drop every destructive backend tool here —
        // automatically and regardless of the agent's granted tool ids/scopes. This is a hard lock
        // so a newly-added backend write tool can't leak into the copilot by default. Non-destructive
        // backend tools (reads, search) are unaffected.
        var restrictDestructiveBackendTools = ShouldRestrictDestructiveBackendTools(runtimeContext);

        var tools = new List<AITool>();
        foreach (var fn in _toolCollection.ToAIFunctions(allowedToolIds, _functionFactory))
        {
            if (!destructiveToolIds.Contains(fn.Name))
            {
                tools.Add(fn);
                continue;
            }

            if (restrictDestructiveBackendTools)
                continue;

            // Destructive tools whose effect the editor can undo themselves (e.g. saving a draft)
            // opt out of the interactive approval prompt via RequiresApproval. They still honour
            // DenyAll, so a non-interactive run can't write through them unattended.
            tools.Add(approvalPolicy switch
            {
                AIApprovalPolicy.Interactive when !approvalRequiredToolIds.Contains(fn.Name) => fn,
                AIApprovalPolicy.Interactive => new ApprovalRequiredAIFunction(fn),
                AIApprovalPolicy.DenyAll => new ApprovalDeniedAIFunction(fn),
                AIApprovalPolicy.AllowAll => fn,
                AIApprovalPolicy.DenyApprovalRequired when !approvalRequiredToolIds.Contains(fn.Name) => fn,
                AIApprovalPolicy.DenyApprovalRequired => new ApprovalDeniedAIFunction(fn),
                _ => new ApprovalDeniedAIFunction(fn),
            });
        }

        // STEP 4: Filter frontend tools by runtime context
        //         Frontend tools ARE context-bound (operate on currently open entity)
        //         Only send tools relevant to the current entity type
        if (additionalTools is not null)
        {
            var contextFilteredFrontendTools = FilterFrontendToolsByContext(
                additionalTools,
                runtimeContext,
                _toolScopeCollection);
            tools.AddRange(contextFilteredFrontendTools);
        }

        // Get profile - use default Chat profile if not specified
        var profile = await ResolveProfileAsync(agent, cancellationToken);
        var chatClient = await _chatClientFactory.CreateClientAsync(profile, cancellationToken);

        var config = agent.GetStandardConfig();

        // Only the Interactive policy produces ToolApprovalRequestContent; the multi-call
        // disable (which scopes approval to exactly the destructive tool the model chose) is
        // therefore only meaningful when destructive tools are actually wrapped for approval
        // (destructive tools that opt out via RequiresApproval run unwrapped, so don't count).
        var requiresApproval = approvalRequiredToolIds.Count > 0 && approvalPolicy == AIApprovalPolicy.Interactive;

        // Build ChatOptions — always needed for instructions and tools,
        // plus output schema response format if configured.
        // Inference settings (Temperature, MaxOutputTokens) are copied from the
        // resolved profile so the agent runtime honors the same profile settings as
        // the core chat path (AIChatService.MergeOptions); otherwise MaxOutputTokens
        // reaches the provider as null and responses truncate at the SDK default.
        // When approval is required, disable multi-call turns so each destructive
        // tool call is presented individually for approval (MEAI limitation).
        var chatSettings = profile.Settings as AIChatProfileSettings;
        var chatOptions = new ChatOptions
        {
            Instructions = config?.Instructions,
            Tools = tools,
            AllowMultipleToolCalls = requiresApproval ? false : null,
            Temperature = chatSettings?.Temperature,
            MaxOutputTokens = chatSettings?.MaxTokens,
        };

        if (config?.OutputSchema is JsonElement schema)
        {
            chatOptions.ResponseFormat = AIOutputSchema.FromJsonSchema(schema).ResponseFormat;
        }

        return new ChatClientAgent(chatClient, new ChatClientAgentOptions
        {
            Name = agent.Name,
            Description = agent.Description,
            ChatOptions = chatOptions,

            // Attach the custom history provider (durable Conversations store) when supplied. Null for
            // non-persisted surfaces (e.g. contextual Copilot) → MAF defaults, byte-for-byte unchanged.
            // Providers that can store history server-side must run statelessly when this is set (so the
            // service returns no conversation id) — see ContextKeys.ClientManagedChatHistory and the
            // OpenAI and Microsoft Foundry providers. If one doesn't, MAF's default conflict guard
            // surfaces a clear error.
            ChatHistoryProvider = chatHistoryProvider,

            // The memory block and tools. Off adds no provider at all, so an agent without memory is
            // unchanged. The block is an additional resource, which resolves after the agent's AI Context
            // (see AddAgentContextResolver).
            AIContextProviders = CreateContextProviders(agent, config),
        });
    }

    private IEnumerable<AIContextProvider>? CreateContextProviders(UmbracoAIAgent agent, AIStandardAgentConfig? config)
        => config is null || config.MemoryMode == AIAgentMemoryMode.Off
            ? null
            : [_memoryProviderFactory.Create(agent.Id, config.MemoryMode)];

    private async Task<MsAIAgent> CreateOrchestratedAgentAsync(
        UmbracoAIAgent agent,
        AIOrchestratedAgentConfig config,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(config.WorkflowId))
        {
            throw new InvalidOperationException(
                $"Orchestrated agent '{agent.Name}' (ID: {agent.Id}) has no workflow configured.");
        }

        var workflow = _workflowCollection.GetById(config.WorkflowId)
            ?? throw new InvalidOperationException(
                $"Workflow '{config.WorkflowId}' not found for agent '{agent.Name}' (ID: {agent.Id}).");

        var mafWorkflow = await workflow.BuildWorkflowAsync(agent, config.Settings, cancellationToken);

        return mafWorkflow.AsAIAgent(config.WorkflowId);
    }

    private async Task<AIProfile> ResolveProfileAsync(
        UmbracoAIAgent agent,
        CancellationToken cancellationToken)
    {
        if (agent.ProfileId.HasValue)
        {
            return await _profileService.GetProfileAsync(agent.ProfileId.Value, cancellationToken)
                ?? throw new InvalidOperationException($"Profile with ID '{agent.ProfileId}' not found.");
        }

        return await _profileService.GetDefaultProfileAsync(AICapability.Chat, cancellationToken);
    }

    /// <summary>
    /// Determines whether the current request's surface withholds destructive backend tools.
    /// Resolves the surface from the runtime context and reads its
    /// <see cref="IAIAgentSurface.RestrictsDestructiveBackendTools"/> policy. Defaults to
    /// <c>false</c> when there is no surface context or the surface is unknown.
    /// </summary>
    private bool ShouldRestrictDestructiveBackendTools(AIRuntimeContext? runtimeContext)
    {
        var surfaceId = runtimeContext?.GetValue<string>(Constants.ContextKeys.Surface);
        if (string.IsNullOrEmpty(surfaceId))
            return false;

        return _surfaceCollection.GetById(surfaceId)?.RestrictsDestructiveBackendTools ?? false;
    }

    /// <summary>
    /// Adds a standard agent's assigned knowledge sets to the properties when the caller did not supply
    /// them, so agents created straight from the factory (e.g. inside a workflow) still get their own
    /// knowledge. Each scoped run starts a fresh runtime context, so nothing else would set the key.
    /// </summary>
    private static IReadOnlyDictionary<string, object?>? WithAssignedKnowledgeSets(
        UmbracoAIAgent agent,
        IReadOnlyDictionary<string, object?>? additionalProperties)
    {
        if (agent.GetStandardConfig() is not { } config
            || additionalProperties?.ContainsKey(CoreConstants.ContextKeys.KnowledgeSetIds) == true)
        {
            return additionalProperties;
        }

        var properties = additionalProperties is null
            ? new Dictionary<string, object?>()
            : new Dictionary<string, object?>(additionalProperties);
        properties[CoreConstants.ContextKeys.KnowledgeSetIds] = config.KnowledgeSetIds;
        return properties;
    }

    /// <summary>
    /// Reads the caller's already-resolved allowed tool IDs out of the additional properties, if present.
    /// </summary>
    /// <returns>The supplied tool IDs, or <c>null</c> when the caller did not supply any.</returns>
    private static IReadOnlyList<string>? GetSuppliedAllowedToolIds(
        IReadOnlyDictionary<string, object?>? additionalProperties)
    {
        if (additionalProperties is null
            || !additionalProperties.TryGetValue(AgentConstants.ContextKeys.AllowedToolIds, out var value))
        {
            return null;
        }

        return value as IReadOnlyList<string>;
    }

    /// <summary>
    /// Resolves the current backoffice user's group IDs, used as a fallback when the caller did not
    /// supply an already-resolved allowed tool set. Returns an empty list outside a backoffice
    /// request (background jobs, programmatic runs), which leaves the agent's own defaults in force.
    /// </summary>
    private IReadOnlyList<Guid> GetCurrentUserGroupIds()
    {
        var user = _backOfficeSecurityAccessor?.BackOfficeSecurity?.CurrentUser;
        return user is null
            ? []
            : user.Groups.Select(g => g.Key).ToList();
    }

    /// <summary>
    /// Filters frontend tools based on runtime context.
    /// Only filters context-bound tools (those with scopes that declare ForEntityTypes).
    /// </summary>
    private static IEnumerable<AITool> FilterFrontendToolsByContext(
        IEnumerable<AITool> frontendTools,
        AIRuntimeContext? runtimeContext,
        AIToolScopeCollection scopeCollection)
    {
        // No runtime context = no filtering (return all)
        if (runtimeContext == null)
            return frontendTools;

        // Extract current entity type
        var currentEntityType = runtimeContext.GetValue<string>(CoreConstants.ContextKeys.EntityType);

        // No entity type context = no filtering (return all)
        if (string.IsNullOrEmpty(currentEntityType))
            return frontendTools;

        // Filter tools by entity type context
        return frontendTools.Where(tool =>
        {
            // Check if tool is AIFrontendToolFunction with scope information
            if (tool is not AIFrontendToolFunction frontendToolFunction)
                return true; // Unknown tool type = include (backwards compatible)

            // No scope = cross-context tool = include
            if (string.IsNullOrEmpty(frontendToolFunction.Scope))
                return true;

            // Get scope and check if it's context-bound
            var scope = scopeCollection.GetById(frontendToolFunction.Scope);
            if (scope == null)
                return true; // Unknown scope = include (backwards compatible)

            // Check if scope is context-bound (declares entity types)
            var relevantEntityTypes = scope.ForEntityTypes;
            if (relevantEntityTypes.Count == 0)
                return true; // No entity types declared = cross-context tool = include

            // Context-bound tool: check if current entity type matches
            return relevantEntityTypes.Contains(currentEntityType, StringComparer.OrdinalIgnoreCase);
        });
    }
}
