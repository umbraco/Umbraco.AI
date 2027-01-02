using System.Text.Json;

using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Tools;
using Umbraco.AI.Core.Contexts.Resolvers;
using Umbraco.AI.Core.EntityAdapter;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.Cms.Core.Security;

using AgentConstants = Umbraco.AI.Agent.Core.Constants;
using CoreConstants = Umbraco.AI.Core.Constants;

namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// Gives an agent run its memory: the block of what the user wants kept, the note of what changed since a chat
/// started, and the <c>remember</c> and <c>forget</c> tools. Does nothing when memory is off for the run, when there
/// is no backoffice user, or when the run is unattended (R2). In a chat other people can write in it doesn't load
/// the "about you" notes saved earlier, though the run can still save new ones.
/// </summary>
/// <remarks>
/// <para>
/// The block goes in as a text resource in <see cref="CoreConstants.ContextKeys.AdditionalResources"/>, so it sits
/// in the stable head after the agent's instructions and AI Contexts. The list it shows is frozen in the session
/// state with a fingerprint, so a chat keeps the same block until something it was built for changes (R16, R16a);
/// what changed since goes in the trailing note. A run with no session state (the sidebar) builds it every turn.
/// </para>
/// <para>
/// One instance serves one agent. It holds no state of a session in its fields.
/// </para>
/// </remarks>
internal sealed class AIMemoryContextProvider : AIContextProvider
{
    private readonly Guid _agentId;
    private readonly AIAgentMemoryMode _agentMode;
    private readonly IAIMemoryService _memoryService;
    private readonly AIMemorySpaceResolverCollection _spaceResolvers;
    private readonly IAIEffectiveMemoryResolver _effectiveMemoryResolver;
    private readonly AIMemorySaveCheckCollection _saveChecks;
    private readonly IAIRuntimeContextAccessor _runtimeContextAccessor;
    private readonly IAIEntityContextHelper _entityContextHelper;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly IReadOnlyList<IAIConversationAudience> _audiences;
    private readonly ProviderSessionState<AIMemorySessionState> _sessionState;

    /// <summary>
    /// Initializes a new instance of the <see cref="AIMemoryContextProvider"/> class.
    /// </summary>
    public AIMemoryContextProvider(
        Guid agentId,
        AIAgentMemoryMode agentMode,
        IAIMemoryService memoryService,
        AIMemorySpaceResolverCollection spaceResolvers,
        IAIEffectiveMemoryResolver effectiveMemoryResolver,
        AIMemorySaveCheckCollection saveChecks,
        IAIRuntimeContextAccessor runtimeContextAccessor,
        IAIEntityContextHelper entityContextHelper,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        IEnumerable<IAIConversationAudience>? audiences = null)
    {
        _audiences = audiences?.ToList() ?? [];
        _agentId = agentId;
        _agentMode = agentMode;
        _memoryService = memoryService;
        _spaceResolvers = spaceResolvers;
        _effectiveMemoryResolver = effectiveMemoryResolver;
        _saveChecks = saveChecks;
        _runtimeContextAccessor = runtimeContextAccessor;
        _entityContextHelper = entityContextHelper;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _sessionState = new ProviderSessionState<AIMemorySessionState>(
            stateInitializer: _ => new AIMemorySessionState(),
            stateKey: typeof(AIMemoryContextProvider).FullName!,
            jsonSerializerOptions: AIJsonUtilities.DefaultOptions);
    }

    /// <inheritdoc />
    public override IReadOnlyList<string> StateKeys => [_sessionState.StateKey];

    /// <inheritdoc />
    protected override async ValueTask<AIContext> ProvideAIContextAsync(
        InvokingContext context,
        CancellationToken cancellationToken = default)
    {
        var runtimeContext = _runtimeContextAccessor.Context;
        var userKey = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser?.Key;

        // R2: no user, or nobody attending the run, means no memory at all.
        if (runtimeContext is null
            || userKey is not { } user
            || runtimeContext.GetValue<bool>(CoreConstants.ContextKeys.UnattendedRun))
        {
            return new AIContext();
        }

        if (_agentMode == AIAgentMemoryMode.Off)
        {
            ClearState(context.Session);
            return new AIContext();
        }

        var effective = await _effectiveMemoryResolver.ResolveAsync(_agentMode, user, cancellationToken).ConfigureAwait(false);
        if (!effective.UsesSpaces)
        {
            ClearState(context.Session);
            return new AIContext();
        }

        var space = await _spaceResolvers.ResolveSpaceAsync(
            new AIMemorySpaceRunContext { AgentId = _agentId, UserKey = user, RuntimeContext = runtimeContext },
            cancellationToken).ConfigureAwait(false);

        // The "you + this agent" space needs no check here: a chat others can write in claims a project or chat space.
        var aboutYouHidden = effective.UsesAboutYou
            && await OthersCanWriteAsync(runtimeContext, user, cancellationToken).ConfigureAwait(false);

        var current = new List<AIMemory>();
        if (effective.UsesAboutYou && !aboutYouHidden)
        {
            current.AddRange(await LoadActiveAsync(new AIMemorySpace(AIMemorySpaceTypes.User, user), user, cancellationToken).ConfigureAwait(false));
        }

        if (space is not null)
        {
            current.AddRange(await LoadActiveAsync(space, user, cancellationToken).ConfigureAwait(false));
        }

        var fingerprintKey = new AIMemoryFingerprint(
            _agentId,
            space?.SpaceType,
            space?.SpaceKey,
            space?.AgentId,
            effective.Mode,
            effective.Inputs.SiteEnabled,
            effective.Inputs.Policy,
            effective.Inputs.PersonalSwitch,
            aboutYouHidden).ToKey();

        var state = GetState(context.Session);
        var currentById = current.ToDictionary(m => m.Id);
        List<AIMemory> injected;
        List<AIMemory> added = [];
        List<AIMemory> updated = [];
        var removedCount = 0;

        if (state.FingerprintKey == fingerprintKey)
        {
            // Keep the frozen list, but never a memory that is no longer active: it leaves the block and the
            // saved state at once.
            var frozen = state.Memories;
            injected = frozen.Where(m => currentById.ContainsKey(m.Id)).Select(m => m.ToMemory()).ToList();
            removedCount = frozen.Count - injected.Count;
            updated = frozen.Where(m => currentById.TryGetValue(m.Id, out var now) && now.Text != m.Text).Select(m => currentById[m.Id]).ToList();
            var frozenIds = frozen.Select(m => m.Id).ToHashSet();
            added = current.Where(m => !frozenIds.Contains(m.Id)).ToList();
        }
        else
        {
            injected = current;
        }

        _sessionState.SaveState(
            context.Session,
            new AIMemorySessionState { FingerprintKey = fingerprintKey, Memories = injected.Select(AIMemorySnapshot.From).ToList() });

        // The tools act on what the model can see: the block, plus what the note shows. One id map serves both.
        var visible = injected.Select(m => currentById.GetValueOrDefault(m.Id) ?? m).Concat(added).ToList();
        var ids = new AIShortIdMap(visible.Select(m => m.Id));
        AddBlock(runtimeContext, AIMemoryPrompt.BuildBlockResource(injected, effective.UsesAboutYou, space, ids, aboutYouHidden));
        AppendChangeNote(runtimeContext, AIMemoryPrompt.BuildChangeNote(added, updated, removedCount, ids));

        var run = new AIMemoryToolsRun
        {
            UserKey = user,
            AgentId = _agentId,
            Space = space,
            AboutYouAllowed = effective.UsesAboutYou,
            AboutYouHidden = aboutYouHidden,
            VisibleMemories = visible,
            MemoryBlockResourceId = AIMemoryPrompt.BlockResourceId
        };

        var tools = new AIMemoryTools(_memoryService, _saveChecks, _runtimeContextAccessor, _entityContextHelper, run);
        return new AIContext { Tools = [.. tools.CreateTools()] };
    }

    // Asked once per run, and only for a run bound to a stored chat. Not being able to tell counts as others can write.
    private async Task<bool> OthersCanWriteAsync(AIRuntimeContext runtimeContext, Guid userKey, CancellationToken cancellationToken)
    {
        if (!runtimeContext.TryGetValue<Guid>(AgentConstants.ContextKeys.ConversationId, out var conversationId)
            || conversationId == Guid.Empty)
        {
            return false;
        }

        try
        {
            foreach (var audience in _audiences)
            {
                if (await audience.OthersCanWriteAsync(conversationId, userKey, cancellationToken).ConfigureAwait(false))
                {
                    return true;
                }
            }

            return false;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return true;
        }
    }

    private async Task<IReadOnlyList<AIMemory>> LoadActiveAsync(AIMemorySpace space, Guid userKey, CancellationToken cancellationToken)
    {
        var listed = await _memoryService.ListMemoriesAsync(space, userKey, cancellationToken).ConfigureAwait(false);
        return listed.Success && listed.Result is { } memories
            ? memories.Where(m => m.Status == AIMemoryStatus.Active).ToList()
            : [];
    }

    // State that can't be read (garbled, or saved in another shape) counts as no state, so the block is built again.
    private AIMemorySessionState GetState(AgentSession? session)
    {
        if (session is null)
        {
            return new AIMemorySessionState();
        }

        try
        {
            return _sessionState.GetOrInitializeState(session);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or NotSupportedException)
        {
            return new AIMemorySessionState();
        }
    }

    // A mode or switch turned off must not leave an old list behind for when it is turned on again.
    private void ClearState(AgentSession? session)
    {
        if (session is not null && GetState(session).FingerprintKey is not null)
        {
            _sessionState.SaveState(session, new AIMemorySessionState());
        }
    }

    private static void AddBlock(AIRuntimeContext runtimeContext, AIContextResolverResource block)
    {
        var existing = runtimeContext.GetValue<IReadOnlyList<AIContextResolverResource>>(CoreConstants.ContextKeys.AdditionalResources) ?? [];
        runtimeContext.SetValue(
            CoreConstants.ContextKeys.AdditionalResources,
            existing.Where(r => r.Id != block.Id).Append(block).ToList());
    }

    private static void AppendChangeNote(AIRuntimeContext runtimeContext, string? note)
    {
        if (note is null)
        {
            return;
        }

        var pending = runtimeContext.GetValue<string>(AgentConstants.ContextKeys.PendingSystemMessage);
        if (pending?.Contains(note, StringComparison.Ordinal) == true)
        {
            return;
        }

        runtimeContext.SetValue(
            AgentConstants.ContextKeys.PendingSystemMessage,
            string.IsNullOrEmpty(pending) ? note : $"{pending}\n\n{note}");
    }
}
