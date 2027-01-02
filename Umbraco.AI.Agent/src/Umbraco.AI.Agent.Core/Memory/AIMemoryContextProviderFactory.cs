using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Core.EntityAdapter;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.Cms.Core.Security;

namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// Creates the memory context provider for an agent, so the agent factory needs none of the provider's dependencies.
/// </summary>
internal sealed class AIMemoryContextProviderFactory
{
    private readonly IAIMemoryService _memoryService;
    private readonly AIMemorySpaceResolverCollection _spaceResolvers;
    private readonly IAIEffectiveMemoryResolver _effectiveMemoryResolver;
    private readonly AIMemorySaveCheckCollection _saveChecks;
    private readonly IAIRuntimeContextAccessor _runtimeContextAccessor;
    private readonly IAIEntityContextHelper _entityContextHelper;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    private readonly IEnumerable<IAIConversationAudience> _audiences;

    public AIMemoryContextProviderFactory(
        IAIMemoryService memoryService,
        AIMemorySpaceResolverCollection spaceResolvers,
        IAIEffectiveMemoryResolver effectiveMemoryResolver,
        AIMemorySaveCheckCollection saveChecks,
        IAIRuntimeContextAccessor runtimeContextAccessor,
        IAIEntityContextHelper entityContextHelper,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        IEnumerable<IAIConversationAudience>? audiences = null)
    {
        _audiences = audiences ?? [];
        _memoryService = memoryService;
        _spaceResolvers = spaceResolvers;
        _effectiveMemoryResolver = effectiveMemoryResolver;
        _saveChecks = saveChecks;
        _runtimeContextAccessor = runtimeContextAccessor;
        _entityContextHelper = entityContextHelper;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    /// <summary>
    /// Creates the provider for an agent.
    /// </summary>
    /// <param name="agentId">The agent.</param>
    /// <param name="memoryMode">The agent's configured memory mode.</param>
    public AIMemoryContextProvider Create(Guid agentId, AIAgentMemoryMode memoryMode)
        => new(
            agentId,
            memoryMode,
            _memoryService,
            _spaceResolvers,
            _effectiveMemoryResolver,
            _saveChecks,
            _runtimeContextAccessor,
            _entityContextHelper,
            _backOfficeSecurityAccessor,
            _audiences);
}
