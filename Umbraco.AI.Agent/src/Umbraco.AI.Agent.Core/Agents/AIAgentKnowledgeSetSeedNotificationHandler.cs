using System.Globalization;

using Microsoft.Extensions.Logging;

using Umbraco.AI.Core.Contexts.KnowledgeSets;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Sync;

namespace Umbraco.AI.Agent.Core.Agents;

/// <summary>
/// Assigns every installed knowledge set, once, to the standard agents that existed when the site
/// upgraded to opt-in knowledge sets, so they keep the knowledge they had when sets were global.
/// </summary>
/// <remarks>
/// <para>
/// The upgrade migration (<see cref="Migrations.RecordAgentKnowledgeSetSeed"/>) records a cutoff; this
/// handler seeds agents created before it, then marks the seed done. Agents created after the upgrade are
/// never touched, and neither are orchestrated agents or agents that already have knowledge sets.
/// </para>
/// <para>
/// Saves go through the unrestricted writer, so the saved notification fires (Umbraco Deploy rewrites its
/// artifact) without depending on a signed-in user. A failure is logged and the seed retried on the next
/// start.
/// </para>
/// </remarks>
internal sealed class AIAgentKnowledgeSetSeedNotificationHandler
    : INotificationAsyncHandler<UmbracoApplicationStartedNotification>
{
    /// <summary>
    /// The key-value entry holding the cutoff (round-trip UTC), or <see cref="Done"/> once seeded.
    /// </summary>
    internal const string StateKey = "Umbraco.AI.Agent.KnowledgeSetSeed";

    internal const string Done = "done";

    private readonly IRuntimeState _runtimeState;
    private readonly IServerRoleAccessor _serverRoleAccessor;
    private readonly IKeyValueService _keyValueService;
    private readonly AIKnowledgeSetCollection _knowledgeSets;
    private readonly IAIAgentUnrestrictedReader _reader;
    private readonly IAIAgentUnrestrictedWriter _writer;
    private readonly ILogger<AIAgentKnowledgeSetSeedNotificationHandler> _logger;

    public AIAgentKnowledgeSetSeedNotificationHandler(
        IRuntimeState runtimeState,
        IServerRoleAccessor serverRoleAccessor,
        IKeyValueService keyValueService,
        AIKnowledgeSetCollection knowledgeSets,
        IAIAgentUnrestrictedReader reader,
        IAIAgentUnrestrictedWriter writer,
        ILogger<AIAgentKnowledgeSetSeedNotificationHandler> logger)
    {
        _runtimeState = runtimeState;
        _serverRoleAccessor = serverRoleAccessor;
        _keyValueService = keyValueService;
        _knowledgeSets = knowledgeSets;
        _reader = reader;
        _writer = writer;
        _logger = logger;
    }

    /// <summary>
    /// Stores the cutoff unless a seed is already pending or done, and returns the stored value.
    /// </summary>
    internal static DateTime RecordCutoff(IKeyValueService keyValueService, DateTime utcNow)
    {
        var existing = keyValueService.GetValue(StateKey);
        if (TryParseCutoff(existing, out var pending))
        {
            return pending;
        }

        if (existing != Done)
        {
            keyValueService.SetValue(StateKey, utcNow.ToString("O", CultureInfo.InvariantCulture));
        }

        return utcNow;
    }

    /// <inheritdoc />
    public async Task HandleAsync(UmbracoApplicationStartedNotification notification, CancellationToken cancellationToken)
    {
        if (_runtimeState.Level != RuntimeLevel.Run || _serverRoleAccessor.CurrentServerRole == ServerRole.Subscriber)
        {
            return;
        }

        try
        {
            if (!TryParseCutoff(_keyValueService.GetValue(StateKey), out var cutoff))
            {
                return;
            }

            await SeedAsync(cutoff, cancellationToken);

            // Done after one pass even if some agents failed: a retry would pick them out by an empty
            // list, and so also refill any agent an admin has emptied on purpose since.
            _keyValueService.SetValue(StateKey, Done);
        }
        catch (Exception ex)
        {
            // Never stop the site from starting; the seed runs again on the next start.
            _logger.LogError(ex, "Failed to assign knowledge sets to existing agents; will retry on the next start");
        }
    }

    /// <summary>
    /// Assigns every installed knowledge set to each standard agent created at or before the cutoff that
    /// has none, and returns the IDs of the agents saved.
    /// </summary>
    internal async Task<IReadOnlyList<Guid>> SeedAsync(DateTime cutoff, CancellationToken cancellationToken)
    {
        var setIds = _knowledgeSets.Select(s => s.Id).ToList();
        if (setIds.Count == 0)
        {
            _logger.LogInformation("No knowledge sets are installed; no agents were given knowledge sets");
            return [];
        }

        var seeded = new List<Guid>();
        foreach (var agent in await _reader.GetAgentsUnrestrictedAsync(cancellationToken))
        {
            if (agent.Config is not AIStandardAgentConfig config
                || config.KnowledgeSetIds.Count > 0
                || agent.DateCreated > cutoff)
            {
                continue;
            }

            config.KnowledgeSetIds = setIds;
            try
            {
                await _writer.SaveAgentUnrestrictedAsync(agent, cancellationToken);
                seeded.Add(agent.Id);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // One agent that can't be saved must not block the rest. It is logged, not retried
                // (see HandleAsync), so it can be assigned by hand.
                _logger.LogWarning(ex, "Failed to assign knowledge sets to agent {AgentId}; assign them by hand", agent.Id);
            }
        }

        _logger.LogInformation(
            "Assigned knowledge sets {KnowledgeSetIds} to {Count} existing agent(s): {AgentIds}",
            setIds,
            seeded.Count,
            seeded);

        return seeded;
    }

    private static bool TryParseCutoff(string? value, out DateTime cutoff)
        => DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out cutoff);
}
