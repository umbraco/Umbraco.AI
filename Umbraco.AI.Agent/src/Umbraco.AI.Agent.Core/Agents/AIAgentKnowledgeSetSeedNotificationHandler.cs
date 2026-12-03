using Microsoft.Extensions.Logging;

using Umbraco.AI.Core.Contexts.KnowledgeSets;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Sync;

namespace Umbraco.AI.Agent.Core.Agents;

/// <summary>
/// Assigns every installed knowledge set, once, to the standard agents that existed when the site
/// upgraded to opt-in knowledge sets. See <see cref="AIKnowledgeSetSeedNotificationHandlerBase{TItem}"/>.
/// </summary>
/// <remarks>
/// The cutoff is recorded by <see cref="Migrations.RecordAgentKnowledgeSetSeed"/>. Orchestrated agents
/// hold no knowledge sets and are skipped. Saves go through the unrestricted writer, so the saved
/// notification fires (Umbraco Deploy rewrites its artifact) without depending on a signed-in user.
/// </remarks>
internal sealed class AIAgentKnowledgeSetSeedNotificationHandler
    : AIKnowledgeSetSeedNotificationHandlerBase<AIAgent>
{
    /// <summary>
    /// The key-value entry holding the cutoff (round-trip UTC), or <c>done</c> once seeded.
    /// </summary>
    internal const string AgentStateKey = "Umbraco.AI.Agent.KnowledgeSetSeed";

    private readonly IAIAgentUnrestrictedReader _reader;
    private readonly IAIAgentUnrestrictedWriter _writer;

    public AIAgentKnowledgeSetSeedNotificationHandler(
        IRuntimeState runtimeState,
        IServerRoleAccessor serverRoleAccessor,
        IKeyValueService keyValueService,
        AIKnowledgeSetCollection knowledgeSets,
        IAIAgentUnrestrictedReader reader,
        IAIAgentUnrestrictedWriter writer,
        ILogger<AIAgentKnowledgeSetSeedNotificationHandler> logger)
        : base(runtimeState, serverRoleAccessor, keyValueService, knowledgeSets, logger)
    {
        _reader = reader;
        _writer = writer;
    }

    /// <inheritdoc />
    protected override string StateKey => AgentStateKey;

    /// <inheritdoc />
    protected override string ItemsName => "agents";

    /// <summary>
    /// Stores the agent seed's cutoff unless a seed is already pending or done, and returns the stored value.
    /// </summary>
    internal static DateTime RecordCutoff(IKeyValueService keyValueService, DateTime utcNow)
        => RecordCutoff(keyValueService, AgentStateKey, utcNow);

    /// <inheritdoc />
    protected override Task<IEnumerable<AIAgent>> GetItemsAsync(CancellationToken cancellationToken)
        => _reader.GetAgentsUnrestrictedAsync(cancellationToken);

    /// <inheritdoc />
    protected override Guid GetItemId(AIAgent item) => item.Id;

    /// <inheritdoc />
    protected override IReadOnlyList<string>? GetKnowledgeSetIds(AIAgent item)
        => (item.Config as AIStandardAgentConfig)?.KnowledgeSetIds;

    /// <inheritdoc />
    protected override DateTime GetDateCreated(AIAgent item) => item.DateCreated;

    /// <inheritdoc />
    protected override void SetKnowledgeSetIds(AIAgent item, IReadOnlyList<string> knowledgeSetIds)
        => ((AIStandardAgentConfig)item.Config!).KnowledgeSetIds = knowledgeSetIds;

    /// <inheritdoc />
    protected override Task SaveItemAsync(AIAgent item, CancellationToken cancellationToken)
        => _writer.SaveAgentUnrestrictedAsync(item, cancellationToken);
}
