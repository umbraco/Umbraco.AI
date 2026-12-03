using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json;

using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using Umbraco.AI.Agent.Core.Agents.Selection;
using Umbraco.AI.Agent.Core.AGUI;
using Umbraco.AI.Agent.Core.Chat;
using Umbraco.AI.Agent.Core.InlineAgents;
using Umbraco.AI.Agent.Core.Security;
using Umbraco.AI.Agent.Core.Templates;
using Umbraco.AI.Agent.Extensions;
using Umbraco.AI.AGUI.Events;
using Umbraco.AI.AGUI.Events.Lifecycle;
using Umbraco.AI.AGUI.Models;
using Umbraco.AI.AGUI.Streaming;
using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Guardrails;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.AI.Core.Security;
using Umbraco.AI.Core.Tools;
using Umbraco.AI.Core.Versioning;
using Umbraco.AI.Extensions;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Security;

using AgentConstants = Umbraco.AI.Agent.Core.Constants;
using CoreConstants = Umbraco.AI.Core.Constants;
using MsAIAgent = Microsoft.Agents.AI.AIAgent;

namespace Umbraco.AI.Agent.Core.Agents;

/// <summary>
/// Service implementation for agent management operations.
/// </summary>
internal sealed class AIAgentService
    : IAIAgentService, IAIAgentUnrestrictedReader, IAIAgentUnrestrictedWriter, IAIAgentVersionRestorer
{
    /// <summary>
    /// Maximum number of starter prompts an agent can carry. Also the chip window, so a single
    /// selected agent fits on one page.
    /// </summary>
    internal const int MaxStarterPrompts = 4;

    /// <summary>
    /// Maximum length, in characters, of a single starter prompt.
    /// </summary>
    internal const int MaxStarterPromptLength = 200;

    private readonly IAIAgentRepository _repository;
    private readonly IAIEntityVersionService _versionService;
    private readonly IAIAgentFactory _agentFactory;
    private readonly IAGUIStreamingService _streamingService;
    private readonly IAGUIContextConverter _contextConverter;
    private readonly IAGUIMessageConverter _messageConverter;
    private readonly IAIPermissionService _permissionService;
    private readonly IBackOfficeSecurityAccessor? _backOfficeSecurityAccessor;
    private readonly AIToolCollection _toolCollection;
    private readonly IAIProfileService _profileService;
    private readonly IAIGuardrailService _guardrailService;
    private readonly IAIContextService _contextService;
    private readonly IEventAggregator _eventAggregator;
    private readonly AIAgentTemplateCollection _templateCollection;
    private readonly ILoggerFactory? _loggerFactory;
    private readonly ILogger _logger;

    public AIAgentService(
        IAIAgentRepository repository,
        IAIEntityVersionService versionService,
        IAIAgentFactory agentFactory,
        IAGUIStreamingService streamingService,
        IAGUIContextConverter contextConverter,
        IAGUIMessageConverter messageConverter,
        AIToolCollection toolCollection,
        IAIProfileService profileService,
        IAIGuardrailService guardrailService,
        IAIContextService contextService,
        IEventAggregator eventAggregator,
        IAIPermissionService permissionService,
        IBackOfficeSecurityAccessor? backOfficeSecurityAccessor = null,
        ILoggerFactory? loggerFactory = null,
        AIAgentTemplateCollection? templateCollection = null)
    {
        _repository = repository;
        _versionService = versionService;
        _agentFactory = agentFactory;
        _streamingService = streamingService;
        _contextConverter = contextConverter;
        _messageConverter = messageConverter;
        _toolCollection = toolCollection;
        _profileService = profileService;
        _guardrailService = guardrailService;
        _contextService = contextService;
        _eventAggregator = eventAggregator;
        _templateCollection = templateCollection ?? new AIAgentTemplateCollection(() => []);
        _permissionService = permissionService;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _loggerFactory = loggerFactory;
        _logger = (ILogger?)loggerFactory?.CreateLogger<AIAgentService>() ?? NullLogger.Instance;
    }

    /// <inheritdoc />
    public Task<AIAgent?> GetAgentAsync(Guid id, CancellationToken cancellationToken = default)
        => GetAgentAsync(id, includeRestricted: false, cancellationToken);

    /// <inheritdoc />
    public async Task<AIAgent?> GetAgentAsync(Guid id, bool includeRestricted, CancellationToken cancellationToken = default)
    {
        var agent = await _repository.GetByIdAsync(id, cancellationToken);
        return agent is not null && IsVisible(agent, includeRestricted) ? agent : null;
    }

    /// <inheritdoc />
    public async Task<AIAgent?> GetAgentAsync(Guid id, IReadOnlyCollection<Guid> userGroupIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(userGroupIds);

        var agent = await _repository.GetByIdAsync(id, cancellationToken);
        return agent is not null && _permissionService.CanUse(agent.AllowedUserGroupIds, userGroupIds) ? agent : null;
    }

    /// <inheritdoc />
    public async Task<AIAgent?> GetAgentForUseAsync(Guid id, CancellationToken cancellationToken = default)
        => EnsureAvailableForCurrentUser(await _repository.GetByIdAsync(id, cancellationToken));

    /// <inheritdoc />
    public Task<AIAgent?> GetAgentByAliasAsync(string alias, CancellationToken cancellationToken = default)
        => GetAgentByAliasAsync(alias, includeRestricted: false, cancellationToken);

    /// <inheritdoc />
    public async Task<AIAgent?> GetAgentByAliasAsync(string alias, bool includeRestricted, CancellationToken cancellationToken = default)
    {
        var agent = await _repository.GetByAliasAsync(alias, cancellationToken);
        return agent is not null && IsVisible(agent, includeRestricted) ? agent : null;
    }

    /// <inheritdoc />
    public async Task<AIAgent?> GetAgentByAliasAsync(string alias, IReadOnlyCollection<Guid> userGroupIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(userGroupIds);

        var agent = await _repository.GetByAliasAsync(alias, cancellationToken);
        return agent is not null && _permissionService.CanUse(agent.AllowedUserGroupIds, userGroupIds) ? agent : null;
    }

    /// <inheritdoc />
    public async Task<AIAgent?> GetAgentForUseByAliasAsync(string alias, CancellationToken cancellationToken = default)
        => EnsureAvailableForCurrentUser(await _repository.GetByAliasAsync(alias, cancellationToken));

    /// <inheritdoc />
    public Task<IEnumerable<AIAgent>> GetAgentsAsync(CancellationToken cancellationToken = default)
        => _repository.GetAllAsync(GetUsableByGroupKeys(includeRestricted: false), cancellationToken);

    /// <inheritdoc />
    public Task<(IEnumerable<AIAgent> Items, int Total)> GetAgentsPagedAsync(
        int skip,
        int take,
        string? filter = null,
        Guid? profileId = null,
        string? surfaceId = null,
        bool? isActive = null,
        AIAgentType? agentType = null,
        CancellationToken cancellationToken = default)
        => GetAgentsPagedAsync(skip, take, filter, profileId, surfaceId, isActive, agentType, includeRestricted: false, cancellationToken);

    /// <inheritdoc />
    public Task<(IEnumerable<AIAgent> Items, int Total)> GetAgentsPagedAsync(
        int skip,
        int take,
        string? filter,
        Guid? profileId,
        string? surfaceId,
        bool? isActive,
        AIAgentType? agentType,
        bool includeRestricted,
        CancellationToken cancellationToken = default)
        => _repository.GetPagedAsync(
            skip, take, filter, profileId, surfaceId, isActive, agentType,
            GetUsableByGroupKeys(includeRestricted),
            isActive == true ? InstalledTemplateIds : null,
            cancellationToken);

    /// <inheritdoc />
    public Task<(IEnumerable<AIAgent> Items, int Total)> GetAgentsPagedAsync(
        int skip,
        int take,
        string? filter,
        Guid? profileId,
        string? surfaceId,
        bool? isActive,
        AIAgentType? agentType,
        IReadOnlyCollection<Guid> userGroupIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(userGroupIds);

        return _repository.GetPagedAsync(
            skip, take, filter, profileId, surfaceId, isActive, agentType, userGroupIds,
            isActive == true ? InstalledTemplateIds : null,
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<IEnumerable<AIAgent>> GetAgentsBySurfaceAsync(string surfaceId, CancellationToken cancellationToken = default)
        => _repository.GetBySurfaceAsync(
            surfaceId, GetUsableByGroupKeys(includeRestricted: false), InstalledTemplateIds, cancellationToken);

    /// <inheritdoc />
    public Task<AIAgent?> GetAgentUnrestrictedAsync(Guid id, CancellationToken cancellationToken = default)
        => _repository.GetByIdAsync(id, cancellationToken);

    /// <inheritdoc />
    public Task<IEnumerable<AIAgent>> GetAgentsUnrestrictedAsync(CancellationToken cancellationToken = default)
        => _repository.GetAllAsync(usableByGroupKeys: null, cancellationToken);

    /// <summary>
    /// The group keys to filter a list by, or null when managed access (the Manage agents right) lifts the limit.
    /// </summary>
    private IReadOnlyCollection<Guid>? GetUsableByGroupKeys(bool includeRestricted)
        => _permissionService.GetListFilter(AIAgentPermissions.Manage, includeRestricted);

    private bool IsVisible(AIAgent agent, bool includeRestricted)
        => _permissionService.IsVisible(agent.AllowedUserGroupIds, AIAgentPermissions.Manage, includeRestricted);

    /// <summary>
    /// Refuses an agent the caller may not use. Groups come from <see cref="AIAgentExecutionOptions.UserGroupIds"/>
    /// when set (headless callers such as Automate), otherwise from the current backoffice user. Managing agents
    /// does not lift the limit when running one.
    /// </summary>
    /// <exception cref="AIAgentNotAvailableException">Thrown if the agent is limited to other user groups.</exception>
    private void EnsureAgentAvailable(AIAgent agent, AIAgentExecutionOptions options)
    {
        var available = options.UserGroupIds switch
        {
            IReadOnlyCollection<Guid> collection => _permissionService.CanUse(agent.AllowedUserGroupIds, collection),
            { } groups => _permissionService.CanUse(agent.AllowedUserGroupIds, groups.ToArray()),
            _ => _permissionService.CanCurrentUserUse(agent.AllowedUserGroupIds),
        };

        if (!available)
        {
            throw new AIAgentNotAvailableException(agent.Id);
        }
    }

    private AIAgent? EnsureAvailableForCurrentUser(AIAgent? agent)
    {
        if (agent is not null)
        {
            EnsureAgentAvailable(agent, new AIAgentExecutionOptions());
            EnsureTemplateInstalled(agent);
        }

        return agent;
    }

    /// <summary>
    /// Refuses an agent linked to a template that isn't installed: it can't run until the template's package is
    /// installed again, or it's detached.
    /// </summary>
    /// <exception cref="AIAgentTemplateNotInstalledException">Thrown if the agent's template isn't installed.</exception>
    private void EnsureTemplateInstalled(AIAgent agent)
    {
        if (agent.GetTemplateStatus(_templateCollection) == AIAgentTemplateStatus.Missing)
        {
            throw new AIAgentTemplateNotInstalledException(agent.TemplateId!);
        }
    }

    /// <summary>
    /// The IDs of the installed templates, for leaving agents whose template is missing out of runnable lists.
    /// </summary>
    private IReadOnlyCollection<string> InstalledTemplateIds => _templateCollection.Select(t => t.Id).ToArray();

    /// <inheritdoc />
    public Task<AIAgent> SaveAgentAsync(AIAgent agent, CancellationToken cancellationToken = default)
        => SaveAgentCoreAsync(agent, enforceUserGroupRule: true, enforceTemplateRules: true, cancellationToken);

    /// <inheritdoc />
    public Task<AIAgent> SaveAgentUnrestrictedAsync(AIAgent agent, CancellationToken cancellationToken = default)
        => SaveAgentCoreAsync(agent, enforceUserGroupRule: false, enforceTemplateRules: false, cancellationToken);

    /// <inheritdoc />
    public Task<AIAgent> RestoreAgentVersionAsync(AIAgent snapshot, CancellationToken cancellationToken = default)
        => SaveAgentCoreAsync(snapshot, enforceUserGroupRule: true, enforceTemplateRules: false, cancellationToken);

    /// <inheritdoc />
    public async Task<AIAgent?> DetachAgentFromTemplateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var agent = await _repository.GetByIdAsync(id, cancellationToken);
        if (agent is null)
        {
            return null;
        }

        if (agent.TemplateId is null)
        {
            throw new InvalidOperationException($"Agent '{agent.Alias}' isn't linked to a template.");
        }

        // Missing template: these are the agent's own values, so only those are kept.
        if (agent.GetEffectiveStandardConfig(_templateCollection) is { } effective)
        {
            agent.Config = effective;
        }

        agent.StarterPrompts = agent.GetEffectiveStarterPrompts(_templateCollection).ToList();
        agent.TemplateId = null;

        // The normal save, so notifications fire and a version is kept; only the link-change rule is skipped.
        return await SaveAgentCoreAsync(agent, enforceUserGroupRule: true, enforceTemplateRules: false, cancellationToken);
    }

    /// <param name="agent">The agent to save.</param>
    /// <param name="enforceUserGroupRule">Whether the current user must be allowed to change the user group lists.</param>
    /// <param name="enforceTemplateRules">
    /// Whether a new agent's template must be installed, and an existing agent's <see cref="AIAgent.TemplateId"/>
    /// must stay as stored. Off for a Deploy import, which carries the template link as exported, whether or
    /// not the template is installed here, and for detach and rollback, which change the link on purpose.
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
    private async Task<AIAgent> SaveAgentCoreAsync(
        AIAgent agent,
        bool enforceUserGroupRule,
        bool enforceTemplateRules,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(agent);
        ArgumentException.ThrowIfNullOrWhiteSpace(agent.Alias);
        ArgumentException.ThrowIfNullOrWhiteSpace(agent.Name);

        // Starter prompts: cap of 4 is a service guard and an editor rule, never a database
        // constraint — the column is a single JSON blob. Deploy import clamps instead of throwing
        // (see UmbracoAIAgentServiceConnector), but authoring in the backoffice must be told no.
        if (agent.StarterPrompts.Count > MaxStarterPrompts)
        {
            throw new InvalidOperationException(
                $"An agent can have at most {MaxStarterPrompts} starter prompts.");
        }

        var overLongStarterPrompt = agent.StarterPrompts.FirstOrDefault(p => p.Prompt.Length > MaxStarterPromptLength);
        if (overLongStarterPrompt is not null)
        {
            throw new InvalidOperationException(
                $"A starter prompt cannot exceed {MaxStarterPromptLength} characters.");
        }

        // Generate new ID if needed
        if (agent.Id == Guid.Empty)
        {
            agent.Id = Guid.NewGuid();
        }

        // Check for alias uniqueness
        var existingByAlias = await _repository.GetByAliasAsync(agent.Alias, cancellationToken);
        if (existingByAlias is not null && existingByAlias.Id != agent.Id)
        {
            throw new InvalidOperationException($"A agent with alias '{agent.Alias}' already exists.");
        }

        var userId = _backOfficeSecurityAccessor?.BackOfficeSecurity?.CurrentUser?.Key;

        var existing = await _repository.GetByIdAsync(agent.Id, cancellationToken);

        ApplyTemplateRules(agent, existing, enforceTemplateRules);

        // Group list rule. Like the CMS, a save with no current user (Deploy import, startup) is not checked,
        // and a Deploy import (unrestricted save) skips it whoever started it.
        if (enforceUserGroupRule && userId is not null)
        {
            AIUserGroupChangeRule.EnsureCanChangeList(
                _permissionService,
                existing?.AllowedUserGroupIds ?? [],
                agent.AllowedUserGroupIds,
                $"agent '{agent.Alias}'");

            // Tool rules follow the same rule per group (R22).
            AIUserGroupChangeRule.EnsureCanChangeGroupEntries(
                _permissionService,
                AIAgentToolRuleChanges.GetChangedGroupKeys(existing?.Config, agent.Config),
                $"agent '{agent.Alias}'");
        }

        // Publish saving notification (before save)
        var messages = new EventMessages();
        var savingNotification = new AIAgentSavingNotification(agent, messages);
        await _eventAggregator.PublishAsync(savingNotification, cancellationToken);

        // Check if cancelled
        if (savingNotification.Cancel)
        {
            var errorMessages = string.Join("; ", messages.GetAll().Select(m => m.Message));
            throw new InvalidOperationException($"Agent save cancelled: {errorMessages}");
        }

        // Save version snapshot of existing entity before update
        // Enforce type immutability
        if (existing is not null && existing.AgentType != agent.AgentType)
        {
            throw new InvalidOperationException($"Agent type cannot be changed after creation. Agent '{agent.Alias}' is a {existing.AgentType} agent.");
        }

        if (existing is not null)
        {
            await _versionService.SaveVersionAsync(existing, userId, null, cancellationToken);
        }

        // Perform save
        var savedAgent = await _repository.SaveAsync(agent, userId, cancellationToken);

        // Publish saved notification (after save)
        var savedNotification = new AIAgentSavedNotification(savedAgent, messages)
            .WithStateFrom(savingNotification);
        await _eventAggregator.PublishAsync(savedNotification, cancellationToken);

        return savedAgent;
    }

    /// <summary>
    /// Checks an agent's template link and keeps its stored values to the site's own.
    /// </summary>
    /// <remarks>
    /// Only standard agents can be linked. With <paramref name="enforce"/>, a new agent's template must be
    /// installed, and an existing agent's link can't change: that's done only by detaching. For a linked
    /// agent whose template is installed, list items the template already supplies are removed, so the
    /// stored row holds only the site's additions even when a client sends the combined values back.
    /// </remarks>
    private void ApplyTemplateRules(AIAgent agent, AIAgent? existing, bool enforce)
    {
        if (string.IsNullOrWhiteSpace(agent.TemplateId))
        {
            agent.TemplateId = null;
        }

        if (enforce && existing is not null
            && !string.Equals(existing.TemplateId, agent.TemplateId, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"An agent's template can't be changed after creation. Agent '{agent.Alias}' is "
                + (existing.TemplateId is null ? "not linked to a template." : $"linked to template '{existing.TemplateId}'."));
        }

        if (agent.TemplateId is null)
        {
            return;
        }

        if (agent.AgentType != AIAgentType.Standard)
        {
            throw new InvalidOperationException(
                $"Only standard agents can be linked to a template. Agent '{agent.Alias}' is a {agent.AgentType} agent.");
        }

        var template = agent.GetTemplate(_templateCollection);
        if (template is null)
        {
            if (enforce && existing is null)
            {
                throw new AIAgentTemplateNotInstalledException(agent.TemplateId);
            }

            return;
        }

        // Store the template's own spelling of its ID, so database filters on installed templates match it.
        agent.TemplateId = template.Id;

        if (agent.Config is AIStandardAgentConfig config)
        {
            config.AllowedToolIds = Without(config.AllowedToolIds, template.ToolIds);
            config.AllowedToolScopeIds = Without(config.AllowedToolScopeIds, template.ToolScopeIds);
            config.KnowledgeSetIds = Without(config.KnowledgeSetIds, template.KnowledgeSetIds);
        }

        static IReadOnlyList<string> Without(IReadOnlyList<string> own, IReadOnlyList<string> fromTemplate)
            => fromTemplate.Count == 0
                ? own
                : own.Where(id => !fromTemplate.Contains(id, StringComparer.OrdinalIgnoreCase)).ToList();
    }

    /// <inheritdoc />
    public async Task<bool> DeleteAgentAsync(Guid id, CancellationToken cancellationToken = default)
    {
        // Publish deleting notification (before delete)
        var messages = new EventMessages();
        var deletingNotification = new AIAgentDeletingNotification(id, messages);
        await _eventAggregator.PublishAsync(deletingNotification, cancellationToken);

        // Check if cancelled
        if (deletingNotification.Cancel)
        {
            var errorMessages = string.Join("; ", messages.GetAll().Select(m => m.Message));
            throw new InvalidOperationException($"Agent delete cancelled: {errorMessages}");
        }

        // Perform delete
        var result = await _repository.DeleteAsync(id, cancellationToken);

        // Publish deleted notification (after delete)
        var deletedNotification = new AIAgentDeletedNotification(id, messages)
            .WithStateFrom(deletingNotification);
        await _eventAggregator.PublishAsync(deletedNotification, cancellationToken);

        return result;
    }

    /// <inheritdoc />
    public Task<bool> AgentAliasExistsAsync(string alias, Guid? excludeId = null, CancellationToken cancellationToken = default)
        => _repository.AliasExistsAsync(alias, excludeId, cancellationToken);

    /// <inheritdoc />
    public Task<bool> AgentsExistWithProfileAsync(Guid profileId, CancellationToken cancellationToken = default)
        => _repository.ExistsWithProfileIdAsync(profileId, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetAllowedToolIdsAsync(
        AIAgent agent,
        IEnumerable<Guid>? userGroupIds = null,
        CancellationToken cancellationToken = default)
    {
        // Resolve user groups if not provided
        var resolvedUserGroupIds = userGroupIds ?? await GetCurrentUserGroupIdsAsync(cancellationToken);

        var result = AIAgentToolHelper.GetAllowedToolIds(agent, _toolCollection, resolvedUserGroupIds, _templateCollection);
        return result;
    }

    /// <inheritdoc />
    public async Task<bool> IsToolAllowedAsync(
        AIAgent agent,
        string toolId,
        IEnumerable<Guid>? userGroupIds = null,
        CancellationToken cancellationToken = default)
    {
        // Resolve user groups if not provided
        var resolvedUserGroupIds = userGroupIds ?? await GetCurrentUserGroupIdsAsync(cancellationToken);

        var result = AIAgentToolHelper.IsToolAllowed(agent, toolId, _toolCollection, resolvedUserGroupIds, _templateCollection);
        return result;
    }

    /// <inheritdoc />
    /// <remarks>
    /// Proxies to <see cref="IAIAgentSelectionService.SelectAgentAsync"/>, resolved from
    /// <see cref="StaticServiceProvider"/> rather than a constructor parameter - that service already
    /// depends on <see cref="IAIAgentService"/> to list a surface's agents, so taking it here would be
    /// a circular dependency.
    /// </remarks>
#pragma warning disable CS0618 // Obsolete member - implementing the deprecated interface method (see IAIAgentService.SelectAgentForPromptAsync).
    public async Task<AIAgent?> SelectAgentForPromptAsync(
        string userPrompt,
        string surfaceId,
        AgentAvailabilityContext context,
        CancellationToken cancellationToken = default)
    {
        var selectionService = StaticServiceProvider.Instance.GetRequiredService<IAIAgentSelectionService>();

        var input = new AIAgentSelectionInput
        {
            SurfaceId = surfaceId,
            AvailabilityContext = context,
            Messages = [new ChatMessage(ChatRole.User, userPrompt)],
            ContextItems = [],
        };

        var result = await selectionService.SelectAgentAsync(input, cancellationToken);
        return result?.Agent;
    }
#pragma warning restore CS0618

    /// <summary>
    /// Gets the current user's user group IDs.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>List of user group IDs for the current user. Empty list if no user or no groups.</returns>
    private Task<IReadOnlyList<Guid>> GetCurrentUserGroupIdsAsync(CancellationToken cancellationToken)
    {
        var user = _backOfficeSecurityAccessor?.BackOfficeSecurity?.CurrentUser;
        if (user is null)
        {
            return Task.FromResult<IReadOnlyList<Guid>>([]);
        }

        var groupIds = user.Groups.Select(g => g.Key).ToList();
        return Task.FromResult<IReadOnlyList<Guid>>(groupIds);
    }

    /// <inheritdoc />
    public Task<AgentResponse> RunAgentAsync(
        Guid agentId,
        IEnumerable<ChatMessage> messages,
        AIAgentExecutionOptions? options = null,
        CancellationToken cancellationToken = default)
        => RunPersistedAgentAsync(agentId, messages, options ?? new AIAgentExecutionOptions(), cancellationToken);

    /// <inheritdoc />
    public async Task<AgentResponse> RunAgentAsync(
        string agentAlias,
        IEnumerable<ChatMessage> messages,
        AIAgentExecutionOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        // Resolved without the user limit so a limited agent is refused as "not available" (by the
        // persisted run below) instead of looking like it doesn't exist.
        var agent = await _repository.GetByAliasAsync(agentAlias, cancellationToken)
            ?? throw new InvalidOperationException($"Agent with alias '{agentAlias}' not found.");

        return await RunPersistedAgentAsync(agent.Id, messages, options ?? new AIAgentExecutionOptions(), cancellationToken);
    }

    /// <inheritdoc />
    public IAsyncEnumerable<AgentResponseUpdate> StreamAgentAsync(
        Guid agentId,
        IEnumerable<ChatMessage> messages,
        AIAgentExecutionOptions? options = null,
        CancellationToken cancellationToken = default)
        => StreamPersistedAgentAsync(agentId, messages, options ?? new AIAgentExecutionOptions(), cancellationToken);

    /// <inheritdoc />
    public async IAsyncEnumerable<AgentResponseUpdate> StreamAgentAsync(
        string agentAlias,
        IEnumerable<ChatMessage> messages,
        AIAgentExecutionOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        // Resolved without the user limit, as in RunAgentAsync by alias.
        var agent = await _repository.GetByAliasAsync(agentAlias, cancellationToken)
            ?? throw new InvalidOperationException($"Agent with alias '{agentAlias}' not found.");

        await foreach (var update in StreamPersistedAgentAsync(agent.Id, messages, options ?? new AIAgentExecutionOptions(), cancellationToken))
        {
            yield return update;
        }
    }

    /// <inheritdoc />
    public IAsyncEnumerable<IAGUIEvent> StreamAgentAGUIAsync(
        Guid agentId,
        AGUIRunRequest request,
        IEnumerable<AIFrontendTool>? frontendTools,
        CancellationToken cancellationToken = default)
        => StreamAgentAGUIAsync(agentId, request, frontendTools, new AIAgentExecutionOptions(), cancellationToken);

    /// <inheritdoc />
    public async IAsyncEnumerable<IAGUIEvent> StreamAgentAGUIAsync(
        Guid agentId,
        AGUIRunRequest request,
        IEnumerable<AIFrontendTool>? frontendTools,
        AIAgentExecutionOptions options,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);

        // 1. Resolve agent (without the user limit, so a limited agent is refused below, not reported as missing)
        var agent = await _repository.GetByIdAsync(agentId, cancellationToken);

        if (agent is null)
        {
            await foreach (var evt in EmitAGUIError(request, "Agent not found", "NOT_FOUND"))
            {
                yield return evt;
            }

            yield break;
        }

        EnsureAgentAvailable(agent, options);

        if (!agent.IsActive)
        {
            await foreach (var evt in EmitAGUIError(request, $"Agent '{agent.Name}' is not active", "AGENT_NOT_ACTIVE"))
            {
                yield return evt;
            }

            yield break;
        }

        // Convert AG-UI messages to M.E.AI before publishing notification
        var chatMessages = _messageConverter.ConvertToChatMessages(request.Messages);

        // Prepare agent execution (profile override, notification, permissions, MAF agent creation).
        // AG-UI is the interactive surface — it can emit a human_approval interrupt and resume,
        // so destructive tools are gated for real approval regardless of the options default.
        // Start from the AG-UI-specific keys, then forward any caller-supplied
        // options.AdditionalProperties (e.g. a Copilot Workspace project's context/resources) so they
        // reach the runtime context — matching the persisted Run/Stream paths, which was previously
        // dropped on this path.
        var runAdditionalProperties = new Dictionary<string, object?>
        {
            { Constants.ContextKeys.RunId, request.RunId },
            { Constants.ContextKeys.ThreadId, request.ThreadId },
        };
        var runLogKeys = new List<string> { Constants.ContextKeys.RunId, Constants.ContextKeys.ThreadId };

        if (options.Selection is not null)
        {
            runAdditionalProperties[Constants.ContextKeys.SelectorId] = options.Selection.SelectorId;
            runLogKeys.Add(Constants.ContextKeys.SelectorId);

            if (options.Selection.Reason is not null)
            {
                runAdditionalProperties[Constants.ContextKeys.SelectionReason] = options.Selection.Reason;
                runLogKeys.Add(Constants.ContextKeys.SelectionReason);
            }
        }

        runAdditionalProperties[CoreConstants.ContextKeys.LogKeys] = runLogKeys.ToArray();

        if (options.AdditionalProperties is not null)
        {
            foreach (var property in options.AdditionalProperties)
            {
                runAdditionalProperties[property.Key] = property.Value;
            }
        }

        // Load the persisted session state before starting PrepareAgentExecutionAsync below. This used to
        // be fired off without awaiting so its DB round trip overlapped with PrepareAgentExecutionAsync's
        // own I/O — but both touch EF Core scopes, and Umbraco's ambient-scope tracking is an AsyncLocal
        // stack built for sequential nesting, not two independently-progressing scoped operations. Letting
        // them overlap could tear down a scope while it was no longer the ambient one, crashing the
        // in-flight SSE stream with "Scope X is not the Ambient Scope Y" (umbraco/Umbraco.AI#375). Await it
        // here instead — the DB round trip is cheap next to correctness.
        var historyBinding = options.ConversationHistory;
        var persistedState = await StartLoadSessionStateAsync(historyBinding, cancellationToken);

        var context = await PrepareAgentExecutionAsync(
            agent, chatMessages, options, frontendTools,
            contextItems: _contextConverter.ConvertToRequestContextItems(request.Context),
            additionalProperties: runAdditionalProperties,
            approvalPolicy: AIApprovalPolicy.Interactive,
            cancellationToken);

        if (context is null)
        {
            // Notification was cancelled
            await foreach (var evt in EmitAGUIError(request, "Agent execution cancelled", "EXECUTION_CANCELLED"))
            {
                yield return evt;
            }

            yield break;
        }

        // Stream via AG-UI streaming service. The streaming service turns failures into a
        // RUN_ERROR event instead of throwing, so a stream that finishes is only a success
        // when it did not end in an error. Session setup lives inside the try so a failure
        // restoring it (e.g. an incompatible persisted state blob) still reaches the finally
        // below and publishes the executed notification, instead of leaving the
        // AIAgentExecutingNotification's counterpart never published.
        AgentSession? session = null;
        bool streamCompleted = false;
        RunErrorEvent? runError = null;
        try
        {
            IReadOnlyDictionary<string, ToolApprovalRequestContent>? pendingApprovalCalls = null;
            IReadOnlyList<ToolApprovalRequestContent>? staleApprovalRequests = null;
            if (historyBinding is not null)
            {
                // When bound to a persisted conversation, create the run's session and bind it (the
                // concrete binding lives with the consumer's provider) so the attached ChatHistoryProvider
                // loads/stores against the right conversation. Non-persisted surfaces stream with a null
                // session as before.
                //
                // A fresh session is created per HTTP request (Copilot Workspace persists conversation
                // history in its own store rather than keeping a MAF session alive between requests — it
                // wouldn't survive a restart anyway). But session-scoped decorators (e.g. the tool-approval-
                // response binder introduced in Microsoft.Agents.AI 1.14) record their own state directly on
                // the session object, not in chat history — so restore the prior run's state here rather than
                // always starting bare, or that state silently never reaches the decorator. Confirmed
                // empirically necessary: disabling that decorator instead (relying solely on our own
                // persisted-history-based approval correlation) breaks a chained multi-approval turn — e.g.
                // create_umbraco_content then publish_umbraco_content approved back-to-back in one
                // conversation — because a prior turn's already-resolved approval request resurfaces as
                // unmatched once a later turn's persisted history is reloaded. Keeping this decorator active
                // (with its state correctly restored) avoids that; our own correlation layer stays in place
                // too, since it's what supplies the correct request object for CreateResponse().
                session = await CreateOrRestoreSessionAsync(context.MafAgent, historyBinding, persistedState, cancellationToken);

                // For an approval resume after a reload, the original tool call may only exist in persisted
                // history — recover it (name + args) so the resume path can correlate instead of skipping (B2).
                pendingApprovalCalls = await ResolvePendingApprovalCallsAsync(historyBinding, request, cancellationToken);

                // A DIFFERENT reload scenario: the browser was refreshed/closed before Approve/Deny was ever
                // clicked, so this request isn't a resume for that call at all — just a new, unrelated turn.
                // The dangling request from that abandoned interrupt still sits in persisted history and would
                // otherwise brick every future turn (see AGUIStreamingService's staleApprovalRequests handling).
                staleApprovalRequests = await ResolveStaleApprovalRequestsAsync(historyBinding, request, cancellationToken);
            }

            await foreach (var evt in _streamingService.StreamAgentAsync(context.MafAgent, request, context.ConvertedFrontendTools, session, pendingApprovalCalls, staleApprovalRequests, historyBinding?.PersistenceSync, cancellationToken))
            {
                if (evt is RunErrorEvent errorEvent)
                {
                    runError = errorEvent;
                }

                yield return evt;
            }
            streamCompleted = true;
        }
        finally
        {
            if (runError is not null)
            {
                // Same user-safe text the client sees; the raw exception is logged by the
                // streaming service and not exposed here.
                context.EventMessages.Add(new EventMessage("Agent run failed", runError.Message, EventMessageType.Error));
            }

            // Persist session state (success or interrupt — both leave streamCompleted true; only a
            // genuine error/cancellation does not) so the next request's fresh session can restore it
            // above — see the restore comment for why this matters.
            if (streamCompleted && historyBinding?.SaveSessionState is { } saveState && session is not null)
            {
                await TrySaveSessionStateAsync(context.MafAgent, session, saveState);
            }

            await PublishExecutedNotificationAsync(context, streamCompleted && runError is null);
        }
    }

    /// <inheritdoc />
    public async Task<MsAIAgent> CreateInlineAgentAsync(
        Action<AIInlineAgentBuilder> configure,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(configure);

        var (agent, builder) = await BuildAgentAsync(configure, cancellationToken);

        var additionalProperties = BuildAgentProperties(builder);

        // Inline agents are created for programmatic callers with no interactive surface to
        // resolve a human_approval interrupt — deny destructive tools so runs don't stall.
        return await _agentFactory.CreateAgentAsync(
            agent,
            builder.ContextItems,
            additionalTools: null,
            additionalProperties,
            approvalPolicy: AIApprovalPolicy.DenyAll,
            cancellationToken);
    }

    /// <inheritdoc />
    public async Task<AgentResponse> RunAgentAsync(
        Action<AIInlineAgentBuilder> configure,
        IEnumerable<ChatMessage> messages,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(configure);
        ArgumentNullException.ThrowIfNull(messages);

        var (agent, builder) = await BuildAgentAsync(configure, cancellationToken);
        var chatMessages = AsReadOnlyList(messages);

        // Publish executing notification
        var eventMessages = new EventMessages();
        var executingNotification = new AIAgentExecutingNotification(agent, chatMessages, eventMessages);
        await _eventAggregator.PublishAsync(executingNotification, cancellationToken);

        if (executingNotification.Cancel)
        {
            var errorMessages = string.Join("; ", eventMessages.GetAll().Select(m => m.Message));
            throw new InvalidOperationException($"Inline agent execution cancelled: {errorMessages}");
        }

        var stopwatch = Stopwatch.StartNew();
        bool isSuccess = false;
        string? responseText = null;
        Exception? capturedException = null;

        try
        {
            var additionalProperties = BuildAgentProperties(builder);
            // Non-interactive programmatic execution — deny destructive tools (no resume surface).
            var mafAgent = await _agentFactory.CreateAgentAsync(
                agent,
                builder.ContextItems,
                additionalTools: null,
                additionalProperties,
                approvalPolicy: AIApprovalPolicy.DenyAll,
                cancellationToken);

            var response = await mafAgent.RunAsync(chatMessages, session: null, options: null, cancellationToken);
            responseText = response.Text;
            isSuccess = true;
            return response;
        }
        catch (Exception ex)
        {
            capturedException = ex;
            throw;
        }
        finally
        {
            var executedNotification = new AIAgentExecutedNotification(
                agent,
                chatMessages,
                stopwatch.Elapsed,
                isSuccess,
                eventMessages)
            {
                ResponseText = responseText,
                Exception = capturedException,
            }
                .WithStateFrom(executingNotification);

            await _eventAggregator.PublishAsync(executedNotification, cancellationToken);
        }
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<AgentResponseUpdate> StreamAgentAsync(
        Action<AIInlineAgentBuilder> configure,
        IEnumerable<ChatMessage> messages,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(configure);
        ArgumentNullException.ThrowIfNull(messages);

        var (agent, builder) = await BuildAgentAsync(configure, cancellationToken);
        var chatMessages = AsReadOnlyList(messages);

        // Publish executing notification
        var eventMessages = new EventMessages();
        var executingNotification = new AIAgentExecutingNotification(agent, chatMessages, eventMessages);
        await _eventAggregator.PublishAsync(executingNotification, cancellationToken);

        if (executingNotification.Cancel)
        {
            var errorMessages = string.Join("; ", eventMessages.GetAll().Select(m => m.Message));
            throw new InvalidOperationException($"Inline agent execution cancelled: {errorMessages}");
        }

        var stopwatch = Stopwatch.StartNew();
        bool isSuccess = false;

        try
        {
            var additionalProperties = BuildAgentProperties(builder);
            // Programmatic streaming (not AG-UI) has no resume surface — deny destructive tools.
            var mafAgent = await _agentFactory.CreateAgentAsync(
                agent,
                builder.ContextItems,
                additionalTools: null,
                additionalProperties,
                approvalPolicy: AIApprovalPolicy.DenyAll,
                cancellationToken);

            await foreach (var update in mafAgent.RunStreamingAsync(chatMessages, session: null, options: null, cancellationToken))
            {
                yield return update;
            }

            isSuccess = true;
        }
        finally
        {
            var executedNotification = new AIAgentExecutedNotification(
                agent,
                chatMessages,
                stopwatch.Elapsed,
                isSuccess,
                eventMessages)
                .WithStateFrom(executingNotification);

            await _eventAggregator.PublishAsync(executedNotification, cancellationToken);
        }
    }

    /// <summary>
    /// Builds a transient agent entity, resolving aliases and the "all tools" flag.
    /// </summary>
    private async Task<(AIAgent Agent, AIInlineAgentBuilder Builder)> BuildAgentAsync(
        Action<AIInlineAgentBuilder> configure,
        CancellationToken cancellationToken)
    {
        var builder = new AIInlineAgentBuilder();
        configure(builder);

        // If WithAllTools() was called, resolve all tool IDs from the collection
        if (builder.UseAllTools)
        {
            var allToolIds = _toolCollection.Select(t => t.Id).ToArray();
            builder.WithTools(allToolIds);
        }

        // Resolve profile alias to ID if needed
        if (builder.ProfileAlias is not null)
        {
            builder.SetResolvedProfileId(
                await _profileService.GetProfileIdByAliasAsync(builder.ProfileAlias, cancellationToken));
        }

        // Resolve guardrail aliases to IDs if needed
        if (builder.GuardrailAliases is { Count: > 0 } aliases)
        {
            builder.SetResolvedGuardrailIds(
                await _guardrailService.GetGuardrailIdsByAliasesAsync(aliases, cancellationToken));
        }

        // Resolve additional guardrail aliases to IDs if needed
        if (builder.AdditionalGuardrailAliases is { Count: > 0 } additionalGuardrailAliases)
        {
            builder.SetResolvedAdditionalGuardrailIds(
                await _guardrailService.GetGuardrailIdsByAliasesAsync(additionalGuardrailAliases, cancellationToken));
        }

        // Resolve context aliases to IDs if needed (replace)
        if (builder.ContextAliases is { Count: > 0 } contextAliases)
        {
            builder.SetResolvedContextIds(
                await _contextService.GetContextIdsByAliasesAsync(contextAliases, cancellationToken));
        }

        // Resolve additional context aliases to IDs if needed (additive)
        if (builder.AdditionalContextAliases is { Count: > 0 } additionalContextAliases)
        {
            builder.SetResolvedAdditionalContextIds(
                await _contextService.GetContextIdsByAliasesAsync(additionalContextAliases, cancellationToken));
        }

        var agent = builder.Build();
        return (agent, builder);
    }

    /// <summary>
    /// Builds the additional properties dictionary for inline agent execution.
    /// Sets the feature type to "inline-agent" for audit/telemetry distinction.
    /// </summary>
    private static Dictionary<string, object?> BuildAgentProperties(AIInlineAgentBuilder builder)
    {
        var properties = new Dictionary<string, object?>
        {
            { CoreConstants.ContextKeys.FeatureType, CoreConstants.FeatureTypes.InlineAgent },
        };

        // Add ChatOptions override if set
        if (builder.ChatOptions is not null)
        {
            properties[CoreConstants.ContextKeys.ChatOptionsOverride] = builder.ChatOptions;
        }

        // SetGuardrails → replace: the override key suppresses both agent and profile guardrail
        // resolvers; only the override list applies. Additive (WithGuardrails) lives on agent.GuardrailIds.
        if (builder.GuardrailIds.Count > 0)
        {
            properties[CoreConstants.ContextKeys.GuardrailIdsOverride] = builder.GuardrailIds;
        }

        // SetContexts → replace: the override key suppresses both agent and profile context resolvers;
        // only the override list applies. Additive (WithContexts) lives on AIStandardAgentConfig.ContextIds.
        if (builder.ContextIds is not null)
        {
            properties[CoreConstants.ContextKeys.ContextIdsOverride] = builder.ContextIds;
        }

        // Knowledge sets are opt-in. WithKnowledgeSets → the inline agent's own list (inline agents don't
        // run through PrepareAgentExecutionAsync, so the key is set here); SetKnowledgeSets → replace.
        properties[CoreConstants.ContextKeys.KnowledgeSetIds] = builder.KnowledgeSetIds;

        if (builder.KnowledgeSetIdsOverride is not null)
        {
            properties[CoreConstants.ContextKeys.KnowledgeSetIdsOverride] = builder.KnowledgeSetIdsOverride;
        }

        // Merge any additional properties from the builder
        if (builder.AdditionalProperties is not null)
        {
            foreach (var kvp in builder.AdditionalProperties)
            {
                properties[kvp.Key] = kvp.Value;
            }
        }

        return properties;
    }

    /// <summary>
    /// Builds the additional-properties dictionary forwarded to <see cref="PrepareAgentExecutionAsync"/>
    /// from execution options: <see cref="AIAgentExecutionOptions.OutputSchema"/> becomes a
    /// <see cref="CoreConstants.ContextKeys.ChatOptionsOverride"/> entry, and any caller-supplied
    /// <see cref="AIAgentExecutionOptions.AdditionalProperties"/> entries are copied through.
    /// Returns null when both inputs are null so the existing "no extra props" path is preserved.
    /// </summary>
    private static Dictionary<string, object?>? BuildAdditionalPropertiesFromOptions(AIAgentExecutionOptions options)
    {
        if (options.OutputSchema is null && options.AdditionalProperties is null)
        {
            return null;
        }

        var properties = new Dictionary<string, object?>();

        if (options.OutputSchema is not null)
        {
            properties[CoreConstants.ContextKeys.ChatOptionsOverride] = new ChatOptions
            {
                ResponseFormat = options.OutputSchema.ResponseFormat,
            };
        }

        if (options.AdditionalProperties is not null)
        {
            foreach (var kvp in options.AdditionalProperties)
            {
                properties[kvp.Key] = kvp.Value;
            }
        }

        return properties;
    }

    /// <summary>
    /// Returns a <c>LogKeys</c> string array containing the existing keys (if any) plus
    /// <paramref name="keyToAppend"/>, de-duplicated. Used to ensure a newly-added context key is
    /// persisted to the audit log without dropping keys the caller already requested.
    /// </summary>
    private static string[] AppendLogKey(object? existingLogKeys, string keyToAppend)
    {
        var keys = existingLogKeys as IEnumerable<string> ?? [];
        return keys.Append(keyToAppend).Distinct(StringComparer.Ordinal).ToArray();
    }

    /// <summary>
    /// For an approval-resume request, resolves the original tool calls for the resume entries' approval
    /// callIds from persisted history (via the binding), so the streaming resume path can correlate a
    /// reloaded approval instead of skipping it. Returns null when there is nothing to resolve (B2).
    /// </summary>
    private static async ValueTask<IReadOnlyDictionary<string, ToolApprovalRequestContent>?> ResolvePendingApprovalCallsAsync(
        AIConversationHistoryBinding binding,
        AGUIRunRequest request,
        CancellationToken cancellationToken)
    {
        if (binding.ResolveApprovalToolCalls is null || request.Resume is not { Count: > 0 })
        {
            return null;
        }

        var callIds = request.Resume
            .Where(e => AGUI.AGUIInterruptKind.IsApproval(e.InterruptId))
            .Select(e => AGUI.AGUIInterruptKind.GetCallId(e.InterruptId))
            .Where(id => !string.IsNullOrEmpty(id))
            .Select(id => id!)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return callIds.Count == 0
            ? null
            : await binding.ResolveApprovalToolCalls(callIds, cancellationToken);
    }

    /// <summary>
    /// Finds any approval request left dangling in persisted history by an earlier reload that abandoned
    /// it before Approve/Deny was clicked, excluding whatever this request's own resume entries already
    /// cover. Returns an empty list when there is nothing to resolve.
    /// </summary>
    private static async ValueTask<IReadOnlyList<ToolApprovalRequestContent>> ResolveStaleApprovalRequestsAsync(
        AIConversationHistoryBinding binding,
        AGUIRunRequest request,
        CancellationToken cancellationToken)
    {
        if (binding.ResolveDanglingApprovalRequests is null)
        {
            return [];
        }

        var dangling = await binding.ResolveDanglingApprovalRequests(cancellationToken);
        if (dangling.Count == 0 || request.Resume is not { Count: > 0 })
        {
            return dangling;
        }

        var resumedCallIds = request.Resume
            .Where(e => AGUI.AGUIInterruptKind.IsApproval(e.InterruptId))
            .Select(e => AGUI.AGUIInterruptKind.GetCallId(e.InterruptId))
            .Where(id => !string.IsNullOrEmpty(id))
            .ToHashSet(StringComparer.Ordinal);

        return resumedCallIds.Count == 0
            ? dangling
            : dangling.Where(r => !resumedCallIds.Contains(r.ToolCall.CallId)).ToList();
    }

    /// <summary>
    /// Loads the conversation's persisted session-state blob (if a loader is configured). Must be awaited
    /// before any other EF Core-scoped work starts (e.g. <see cref="PrepareAgentExecutionAsync"/>'s
    /// agent-factory/profile resolution) rather than fired off in the background — see
    /// umbraco/Umbraco.AI#375: this loader and that other work each open their own EF Core scope, and
    /// Umbraco's ambient-scope tracking is an AsyncLocal stack that assumes strictly sequential nesting.
    /// Two independently-progressing scoped operations can tear one down while it's no longer the ambient
    /// scope, throwing "Scope X is not the Ambient Scope Y" mid-request.
    /// </summary>
    private static Task<JsonElement?> StartLoadSessionStateAsync(
        AIConversationHistoryBinding? historyBinding,
        CancellationToken cancellationToken)
        => historyBinding?.LoadSessionState is { } loadState
            ? loadState(cancellationToken).AsTask()
            : Task.FromResult<JsonElement?>(null);

    /// <summary>
    /// Creates or restores the run's session from <paramref name="persistedState"/> (loaded earlier via
    /// <see cref="StartLoadSessionStateAsync"/>) and binds it via <paramref name="historyBinding"/>, so the
    /// attached ChatHistoryProvider has a conversation id to load/store against.
    /// </summary>
    private static async Task<AgentSession> CreateOrRestoreSessionAsync(
        MsAIAgent mafAgent,
        AIConversationHistoryBinding historyBinding,
        JsonElement? persistedState,
        CancellationToken cancellationToken)
    {
        var session = persistedState is { } state
            ? await mafAgent.DeserializeSessionAsync(state, cancellationToken: cancellationToken)
            : await mafAgent.CreateSessionAsync(cancellationToken);
        historyBinding.BindSession(session);
        return session;
    }

    /// <summary>
    /// Resolves any approval request left dangling in persisted history by an earlier run of this
    /// conversation that never resolved it, and appends a synthesized denial for each one so the model
    /// sees a resolved turn instead of an orphaned request. Returns <paramref name="chatMessages"/>
    /// unchanged when there is nothing to resolve.
    /// </summary>
    private async ValueTask<IReadOnlyList<ChatMessage>> AppendDanglingApprovalDenialsAsync(
        IReadOnlyList<ChatMessage> chatMessages,
        AIConversationHistoryBinding historyBinding,
        CancellationToken cancellationToken)
    {
        if (historyBinding.ResolveDanglingApprovalRequests is null)
        {
            return chatMessages;
        }

        var dangling = await historyBinding.ResolveDanglingApprovalRequests(cancellationToken);
        if (dangling.Count == 0)
        {
            return chatMessages;
        }

        var withDenials = new List<ChatMessage>(chatMessages);
        AIApprovalDenialHelper.AppendDenials(
            withDenials,
            dangling,
            "Auto-denied: an earlier run left this tool approval unresolved.",
            _logger);

        return withDenials;
    }

    /// <summary>
    /// Serializes and persists the run's session state, logging (rather than throwing) on failure so a
    /// save error can never mask an already-successful response or replace the run's real exception when
    /// called from a <c>finally</c> block. Deliberately uses <see cref="CancellationToken.None"/> instead
    /// of the run's own token: this save is meant to be best-effort even when the caller's request was
    /// itself just cancelled, and reusing that token would make the save fail immediately every time.
    /// </summary>
    private async Task TrySaveSessionStateAsync(
        MsAIAgent mafAgent,
        AgentSession session,
        Func<JsonElement, CancellationToken, ValueTask> saveState)
    {
        try
        {
            var serialized = await mafAgent.SerializeSessionAsync(session, cancellationToken: CancellationToken.None);
            await saveState(serialized, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to persist agent session state; the next run will start from the last successfully saved state.");
        }
    }

    /// <summary>
    /// Runs a persisted agent by ID with full orchestration.
    /// </summary>
    private async Task<AgentResponse> RunPersistedAgentAsync(
        Guid agentId,
        IEnumerable<ChatMessage> messages,
        AIAgentExecutionOptions options,
        CancellationToken cancellationToken)
    {
        var agent = await ResolveActiveAgentAsync(agentId, options, cancellationToken);
        var chatMessages = AsReadOnlyList(messages);

        // Load the persisted session state before PrepareAgentExecutionAsync below — see the comment in
        // StreamAgentAGUIAsync on why this is sequential rather than fired off in parallel (umbraco/Umbraco.AI#375).
        var historyBinding = options.ConversationHistory;
        var persistedState = await StartLoadSessionStateAsync(historyBinding, cancellationToken);

        var context = await PrepareAgentExecutionAsync(
            agent, chatMessages, options, frontendTools: null,
            contextItems: options.ContextItems,
            additionalProperties: BuildAdditionalPropertiesFromOptions(options),
            approvalPolicy: options.ApprovalPolicy,
            cancellationToken);

        if (context is null)
        {
            throw new InvalidOperationException("Agent execution cancelled by notification handler.");
        }

        AgentSession? session = null;
        bool isSuccess = false;
        string? responseText = null;
        Exception? capturedException = null;
        try
        {
            var runMessages = chatMessages;
            if (historyBinding is not null)
            {
                // Create the run's session and bind it — mirrors the AG-UI streaming path so the attached
                // ChatHistoryProvider actually has a conversation id to load/store against. Without this,
                // session stays null, the provider's per-session ConversationId is never set, and
                // StoreChatHistoryAsync silently no-ops: the run succeeds and returns a real response, but
                // nothing is ever persisted to the conversation. Session setup lives inside this try so a
                // failure restoring it (e.g. an incompatible persisted state blob) still reaches the
                // finally below and publishes the executed notification.
                session = await CreateOrRestoreSessionAsync(context.MafAgent, historyBinding, persistedState, cancellationToken);

                // Auto-deny any approval request left dangling by an earlier run of this conversation that
                // never resolved it (e.g. the caller never resumed it). Left in place, MAF's bound
                // ChatHistoryProvider would concatenate the unresolved request into every future turn and
                // FunctionInvokingChatClient would throw on it every time — see
                // AIConversationHistoryBinding.ResolveDanglingApprovalRequests.
                runMessages = await AppendDanglingApprovalDenialsAsync(chatMessages, historyBinding, cancellationToken);
            }

            var response = await context.MafAgent.RunAsync(runMessages, session, options: null, cancellationToken);
            responseText = response.Text;
            isSuccess = true;
            return response;
        }
        catch (Exception ex)
        {
            capturedException = ex;
            throw;
        }
        finally
        {
            // Only save on success — a run that never got as far as mutating the session has nothing new
            // to persist, and this path has no "interrupt" concept to preserve (headless callers default
            // to AIApprovalPolicy.DenyAll, so there's no pending human-approval state to keep around).
            if (isSuccess && historyBinding?.SaveSessionState is { } saveState && session is not null)
            {
                await TrySaveSessionStateAsync(context.MafAgent, session, saveState);
            }

            await PublishExecutedNotificationAsync(context, isSuccess, responseText, capturedException);
        }
    }

    /// <summary>
    /// Streams a persisted agent by ID with full orchestration.
    /// </summary>
    private async IAsyncEnumerable<AgentResponseUpdate> StreamPersistedAgentAsync(
        Guid agentId,
        IEnumerable<ChatMessage> messages,
        AIAgentExecutionOptions options,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var agent = await ResolveActiveAgentAsync(agentId, options, cancellationToken);
        var chatMessages = AsReadOnlyList(messages);

        // Load the persisted session state before PrepareAgentExecutionAsync below — see the comment in
        // StreamAgentAGUIAsync on why this is sequential rather than fired off in parallel (umbraco/Umbraco.AI#375).
        var historyBinding = options.ConversationHistory;
        var persistedState = await StartLoadSessionStateAsync(historyBinding, cancellationToken);

        var context = await PrepareAgentExecutionAsync(
            agent, chatMessages, options, frontendTools: null,
            contextItems: options.ContextItems,
            additionalProperties: BuildAdditionalPropertiesFromOptions(options),
            approvalPolicy: options.ApprovalPolicy,
            cancellationToken);

        if (context is null)
        {
            throw new InvalidOperationException("Agent execution cancelled by notification handler.");
        }

        // See RunPersistedAgentAsync above for why session setup and the dangling-approval auto-deny are
        // required, and why both live inside this try.
        AgentSession? session = null;
        bool isSuccess = false;
        try
        {
            var runMessages = chatMessages;
            if (historyBinding is not null)
            {
                session = await CreateOrRestoreSessionAsync(context.MafAgent, historyBinding, persistedState, cancellationToken);
                runMessages = await AppendDanglingApprovalDenialsAsync(chatMessages, historyBinding, cancellationToken);
            }

            await foreach (var update in context.MafAgent.RunStreamingAsync(runMessages, session, options: null, cancellationToken))
            {
                yield return update;
            }
            isSuccess = true;
        }
        finally
        {
            // See RunPersistedAgentAsync above for why the save is gated on isSuccess.
            if (isSuccess && historyBinding?.SaveSessionState is { } saveState && session is not null)
            {
                await TrySaveSessionStateAsync(context.MafAgent, session, saveState);
            }

            await PublishExecutedNotificationAsync(context, isSuccess);
        }
    }

    /// <summary>
    /// Resolves a persisted agent by ID and validates it is active.
    /// </summary>
    /// <exception cref="AIAgentNotAvailableException">Thrown if the agent is limited to user groups the caller is not in.</exception>
    /// <exception cref="InvalidOperationException">Thrown if agent not found or inactive.</exception>
    /// <exception cref="AIAgentTemplateNotInstalledException">Thrown if the agent's template isn't installed.</exception>
    private async Task<AIAgent> ResolveActiveAgentAsync(Guid agentId, AIAgentExecutionOptions options, CancellationToken cancellationToken)
    {
        var agent = await _repository.GetByIdAsync(agentId, cancellationToken)
            ?? throw new InvalidOperationException($"Agent with ID '{agentId}' not found.");

        EnsureAgentAvailable(agent, options);

        if (!agent.IsActive)
        {
            throw new InvalidOperationException($"Agent '{agent.Name}' is not active.");
        }

        EnsureTemplateInstalled(agent);

        return agent;
    }

    /// <summary>
    /// Shared orchestration for persisted agent execution: applies overrides, publishes
    /// executing notification, resolves permissions, filters frontend tools, and creates the MAF agent.
    /// Returns null if the notification was cancelled.
    /// </summary>
    private async Task<AgentExecutionContext?> PrepareAgentExecutionAsync(
        AIAgent agent,
        IReadOnlyList<ChatMessage> chatMessages,
        AIAgentExecutionOptions options,
        IEnumerable<AIFrontendTool>? frontendTools,
        IEnumerable<AIRequestContextItem>? contextItems,
        Dictionary<string, object?>? additionalProperties,
        AIApprovalPolicy approvalPolicy,
        CancellationToken cancellationToken)
    {
        // Apply profile override if specified
        if (options.ProfileIdOverride.HasValue)
        {
            agent.ProfileId = options.ProfileIdOverride.Value;
        }

        // Publish executing notification (before execution)
        var eventMessages = new EventMessages();
        var executingNotification = new AIAgentExecutingNotification(agent, chatMessages, eventMessages)
        {
            ConversationId = options.ConversationHistory?.ConversationId,
        };
        await _eventAggregator.PublishAsync(executingNotification, cancellationToken);

        if (executingNotification.Cancel)
        {
            return null;
        }

        var stopwatch = Stopwatch.StartNew();

        // Resolve allowed tool IDs for permission checking
        var userGroupIds = options.UserGroupIds ?? await GetCurrentUserGroupIdsAsync(cancellationToken);
        var allowedToolIds = await GetAllowedToolIdsAsync(agent, userGroupIds, cancellationToken);
        var allowedToolIdSet = new HashSet<string>(allowedToolIds, StringComparer.OrdinalIgnoreCase);
        var allowedScopeIds = agent.GetEffectiveStandardConfig(_templateCollection)?.AllowedToolScopeIds;

        // Convert and filter frontend tools by permissions
        IList<AITool>? convertedFrontendTools = null;
        if (frontendTools is not null)
        {
            var tools = new List<AITool>();

            foreach (var frontendTool in frontendTools)
            {
                var toolFunction = new Chat.AIFrontendToolFunction(
                    frontendTool.Tool,
                    frontendTool.Scope,
                    frontendTool.IsDestructive,
                    _loggerFactory);

                // Granted by name or by the agent's default scopes, unless one of the user's groups denies it.
                bool isPermitted = (allowedToolIdSet.Contains(frontendTool.Tool.Name)
                        || (frontendTool.Scope is not null
                            && (allowedScopeIds?.Contains(frontendTool.Scope, StringComparer.OrdinalIgnoreCase) ?? false)))
                    && !AIAgentToolHelper.IsFrontendToolDenied(agent, frontendTool.Tool.Name, frontendTool.Scope, userGroupIds);

                if (isPermitted)
                {
                    tools.Add(toolFunction);
                }
            }

            convertedFrontendTools = tools.Count > 0 ? tools : null;
        }

        // Build additional properties
        additionalProperties ??= new Dictionary<string, object?>();

        // Hand the factory the permission decision we just made, so the server-side tool list is
        // built from the same allowed set as the frontend tools above. The factory cannot resolve
        // this itself without losing options.UserGroupIds, and recomputing from the agent's own
        // defaults would drop every per-user-group allow and deny.
        additionalProperties[AgentConstants.ContextKeys.AllowedToolIds] = allowedToolIds;

        if (options.ContextIdsOverride is not null)
        {
            additionalProperties[CoreConstants.ContextKeys.ContextIdsOverride] = options.ContextIdsOverride;
        }

        // Knowledge sets are opt-in: only the agent's assigned sets (or the caller's override) reach the
        // KnowledgeSetContextResolver. Orchestrated agents have no standard config and get none.
        // A linked agent's template knowledge sets are included.
        if (agent.GetEffectiveStandardConfig(_templateCollection) is { } standardConfig)
        {
            additionalProperties[CoreConstants.ContextKeys.KnowledgeSetIds] = standardConfig.KnowledgeSetIds;
        }

        if (options.KnowledgeSetIdsOverride is not null)
        {
            additionalProperties[CoreConstants.ContextKeys.KnowledgeSetIdsOverride] = options.KnowledgeSetIdsOverride;
        }

        if (options.GuardrailIdsOverride is not null)
        {
            additionalProperties[AI.Core.Constants.ContextKeys.GuardrailIdsOverride] = options.GuardrailIdsOverride;
        }

        // Surface the bound conversation id into the runtime context (visible to chat middleware /
        // telemetry) and persist it onto the audit log alongside any keys the caller already flagged.
        if (options.ConversationHistory is { } historyBinding)
        {
            additionalProperties[Constants.ContextKeys.ConversationId] = historyBinding.ConversationId;
            additionalProperties[CoreConstants.ContextKeys.LogKeys] = AppendLogKey(
                additionalProperties.GetValueOrDefault(CoreConstants.ContextKeys.LogKeys),
                Constants.ContextKeys.ConversationId);

            // We manage history via the attached provider, so providers must not also persist it
            // server-side (that conflict otherwise detaches our provider — see the OpenAI provider).
            additionalProperties[CoreConstants.ContextKeys.ClientManagedChatHistory] = true;
        }

        // Create MAF agent. The AG-UI streaming caller passes Interactive (it can resume), while
        // headless callers pass options.ApprovalPolicy (default DenyAll) so destructive tools
        // never stall a run that has no way to approve them. Only the persisted path uses the
        // history-provider overload; every other caller takes the original overload unchanged.
        var mafAgent = options.ConversationHistory is { } binding
            ? await _agentFactory.CreateAgentAsync(
                agent, binding.Provider, contextItems, convertedFrontendTools, additionalProperties, approvalPolicy, cancellationToken)
            : await _agentFactory.CreateAgentAsync(
                agent, contextItems, convertedFrontendTools, additionalProperties, approvalPolicy, cancellationToken);

        return new AgentExecutionContext(
            agent,
            mafAgent,
            chatMessages,
            eventMessages,
            executingNotification,
            convertedFrontendTools,
            stopwatch);
    }

    /// <summary>
    /// Publishes the executed notification with duration, success status, and optional
    /// response text / captured exception for non-streaming callers.
    /// </summary>
    private async Task PublishExecutedNotificationAsync(
        AgentExecutionContext context,
        bool isSuccess,
        string? responseText = null,
        Exception? exception = null)
    {
        var executedNotification = new AIAgentExecutedNotification(
            context.Agent,
            context.ChatMessages,
            context.Stopwatch.Elapsed,
            isSuccess,
            context.EventMessages)
        {
            ResponseText = responseText,
            Exception = exception,
            ConversationId = context.ExecutingNotification.ConversationId,
        }
            .WithStateFrom(context.ExecutingNotification);

        await _eventAggregator.PublishAsync(executedNotification);
    }

    /// <summary>
    /// Emits an AG-UI error sequence: run started, then run error.
    /// Per spec a run terminates with either RUN_FINISHED or RUN_ERROR — never both.
    /// </summary>
    private static async IAsyncEnumerable<IAGUIEvent> EmitAGUIError(
        AGUIRunRequest request,
        string message,
        string code)
    {
        var emitter = new AGUIEventEmitter(request.ThreadId, request.RunId);
        yield return emitter.EmitRunStarted();
        yield return emitter.EmitError(message, code);
        await Task.CompletedTask; // Satisfy async enumerable contract
    }

    /// <summary>
    /// Returns the messages as an <see cref="IReadOnlyList{T}"/>, avoiding a copy when possible.
    /// </summary>
    private static IReadOnlyList<ChatMessage> AsReadOnlyList(IEnumerable<ChatMessage> messages)
        => messages as IReadOnlyList<ChatMessage> ?? messages.ToList();

    private record AgentExecutionContext(
        AIAgent Agent,
        MsAIAgent MafAgent,
        IReadOnlyList<ChatMessage> ChatMessages,
        EventMessages EventMessages,
        AIAgentExecutingNotification ExecutingNotification,
        IList<AITool>? ConvertedFrontendTools,
        Stopwatch Stopwatch);
}
