using Microsoft.Extensions.Logging;
using Umbraco.AI.Core.Contexts.Resolvers;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.AI.Core.Utilities;

namespace Umbraco.AI.Core.Contexts.KnowledgeSets;

/// <summary>
/// Resolves context from the <see cref="IAIKnowledgeSet"/>s assigned to the agent or prompt being run.
/// </summary>
/// <remarks>
/// <para>
/// Knowledge sets are opt-in: this resolver reads the assigned set IDs from the runtime context
/// (<see cref="Constants.ContextKeys.KnowledgeSetIdsOverride"/> when set, otherwise
/// <see cref="Constants.ContextKeys.KnowledgeSetIds"/>) and emits only those sets. When neither key is
/// set, nothing is emitted. IDs that match no installed set (e.g. the package was removed) are skipped.
/// </para>
/// <para>
/// For each assigned set it asks for the items and maps each item into a sealed <see cref="AIContextResource"/> shape carrying the
/// Core-internal <see cref="KnowledgeContentResourceType"/> and
/// <see cref="AIContextResourceInjectionMode.OnDemand"/>. It emits a <see cref="KnowledgeContentRef"/>
/// (a reference to the item, never its content), so content stays lazy — it is materialised only at
/// format time by the resource type. It is the sole constructor of the real resource shape, so
/// everything downstream — the resolution service, <see cref="AIContextProcessor"/>, and the context
/// tools — works unchanged.
/// </para>
/// <para>
/// Each item is given a deterministic, namespaced GUID derived from its knowledge set id and item key,
/// so dedup, caching, and <c>get_context_resource</c> keep working and identifiers stay stable across
/// restarts (and across item renames) while never colliding with user-authored context resource GUIDs.
/// </para>
/// </remarks>
internal sealed class KnowledgeSetContextResolver : IAIContextResolver
{
    // Fixed namespace for knowledge-set resource identifiers. Combined with "{setId}\0{itemKey}" via
    // DeterministicGuid (UUIDv5), this guarantees stable, collision-free GUIDs distinct from user context
    // resources.
    private static readonly Guid KnowledgeSetNamespace = new("7d4f2c6e-9b1a-4c8e-8f3d-2a5b6c7d8e9f");

    private readonly AIKnowledgeSetCollection _knowledgeSets;
    private readonly IAIRuntimeContextAccessor _runtimeContextAccessor;
    private readonly ILogger<KnowledgeSetContextResolver> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="KnowledgeSetContextResolver"/> class.
    /// </summary>
    /// <param name="knowledgeSets">The collection of discovered knowledge sets.</param>
    /// <param name="runtimeContextAccessor">The runtime context accessor.</param>
    /// <param name="logger">The logger.</param>
    public KnowledgeSetContextResolver(
        AIKnowledgeSetCollection knowledgeSets,
        IAIRuntimeContextAccessor runtimeContextAccessor,
        ILogger<KnowledgeSetContextResolver> logger)
    {
        _knowledgeSets = knowledgeSets;
        _runtimeContextAccessor = runtimeContextAccessor;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<AIContextResolverResult> ResolveAsync(CancellationToken cancellationToken = default)
    {
        var runtimeContext = _runtimeContextAccessor.Context;
        var knowledgeSetIds =
            runtimeContext?.GetValue<IReadOnlyList<string>>(Constants.ContextKeys.KnowledgeSetIdsOverride)
            ?? runtimeContext?.GetValue<IReadOnlyList<string>>(Constants.ContextKeys.KnowledgeSetIds);

        if (knowledgeSetIds is null || knowledgeSetIds.Count == 0)
        {
            return AIContextResolverResult.Empty;
        }

        var resources = new List<AIContextResolverResource>();
        var sources = new List<AIContextResolverSource>();

        foreach (var knowledgeSetId in knowledgeSetIds.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var knowledgeSet = _knowledgeSets.GetById(knowledgeSetId);
            if (knowledgeSet is null)
            {
                _logger.LogDebug(
                    "Knowledge set '{KnowledgeSetId}' is assigned but not installed; skipping it.",
                    knowledgeSetId);
                continue;
            }

            var items = await knowledgeSet.GetItemsAsync(cancellationToken);
            if (items.Count == 0)
            {
                continue;
            }

            sources.Add(new AIContextResolverSource(null, knowledgeSet.Name));

            foreach (var item in items)
            {
                resources.Add(new AIContextResolverResource
                {
                    Id = CreateResourceId(knowledgeSet.Id, item.Key),
                    ResourceTypeId = KnowledgeContentResourceType.TypeId,
                    Name = item.Name,
                    Description = item.Description,
                    // Carry only a reference to the item — never its content. The internal
                    // knowledge-content resource type materialises the markdown lazily at format time.
                    Settings = new KnowledgeContentRef
                    {
                        KnowledgeSetId = knowledgeSet.Id,
                        ItemKey = item.Key
                    },
                    InjectionMode = AIContextResourceInjectionMode.OnDemand,
                    ContextName = knowledgeSet.Name,
                    ContextDescription = knowledgeSet.Description
                });
            }
        }

        if (resources.Count == 0)
        {
            return AIContextResolverResult.Empty;
        }

        return new AIContextResolverResult
        {
            Resources = resources,
            Sources = sources
        };
    }

    // Deterministic, namespaced resource id for a knowledge-set item. Keyed on "{setId}\0{itemKey}"
    // so ids stay stable across restarts and item renames, differ per set + item, and never collide with
    // user-authored context resources. internal so the resolver tests can pin their expectations to this
    // derivation.
    internal static Guid CreateResourceId(string knowledgeSetId, string itemKey)
        => DeterministicGuid.Create(KnowledgeSetNamespace, $"{knowledgeSetId}\0{itemKey}");
}
