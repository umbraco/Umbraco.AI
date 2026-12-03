using System.Globalization;

using Microsoft.Extensions.Logging;

using Umbraco.AI.Core.Contexts.KnowledgeSets;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Sync;

namespace Umbraco.AI.Prompt.Core.Prompts;

/// <summary>
/// Assigns every installed knowledge set, once, to the prompts that existed when the site
/// upgraded to opt-in knowledge sets, so they keep the knowledge they had when sets were global.
/// </summary>
/// <remarks>
/// <para>
/// The upgrade migration (<see cref="Migrations.RecordPromptKnowledgeSetSeed"/>) records a cutoff; this
/// handler seeds prompts created before it, then marks the seed done. Prompts created after the upgrade
/// are never touched, and neither are prompts that already have knowledge sets.
/// </para>
/// <para>
/// Saves go through the unrestricted writer, so the saved notification fires (Umbraco Deploy rewrites its
/// artifact) without depending on a signed-in user. A failure is logged and the seed retried on the next
/// start.
/// </para>
/// </remarks>
internal sealed class AIPromptKnowledgeSetSeedNotificationHandler
    : INotificationAsyncHandler<UmbracoApplicationStartedNotification>
{
    /// <summary>
    /// The key-value entry holding the cutoff (round-trip UTC), or <see cref="Done"/> once seeded.
    /// </summary>
    internal const string StateKey = "Umbraco.AI.Prompt.KnowledgeSetSeed";

    internal const string Done = "done";

    private readonly IRuntimeState _runtimeState;
    private readonly IServerRoleAccessor _serverRoleAccessor;
    private readonly IKeyValueService _keyValueService;
    private readonly AIKnowledgeSetCollection _knowledgeSets;
    private readonly IAIPromptUnrestrictedReader _reader;
    private readonly IAIPromptUnrestrictedWriter _writer;
    private readonly ILogger<AIPromptKnowledgeSetSeedNotificationHandler> _logger;

    public AIPromptKnowledgeSetSeedNotificationHandler(
        IRuntimeState runtimeState,
        IServerRoleAccessor serverRoleAccessor,
        IKeyValueService keyValueService,
        AIKnowledgeSetCollection knowledgeSets,
        IAIPromptUnrestrictedReader reader,
        IAIPromptUnrestrictedWriter writer,
        ILogger<AIPromptKnowledgeSetSeedNotificationHandler> logger)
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

            // Done after one pass even if some prompts failed: a retry would pick them out by an empty
            // list, and so also refill any prompt an admin has emptied on purpose since.
            _keyValueService.SetValue(StateKey, Done);
        }
        catch (Exception ex)
        {
            // Never stop the site from starting; the seed runs again on the next start.
            _logger.LogError(ex, "Failed to assign knowledge sets to existing prompts; will retry on the next start");
        }
    }

    /// <summary>
    /// Assigns every installed knowledge set to each prompt created at or before the cutoff that has none,
    /// and returns the IDs of the prompts saved.
    /// </summary>
    internal async Task<IReadOnlyList<Guid>> SeedAsync(DateTime cutoff, CancellationToken cancellationToken)
    {
        var setIds = _knowledgeSets.Select(s => s.Id).ToList();
        if (setIds.Count == 0)
        {
            _logger.LogInformation("No knowledge sets are installed; no prompts were given knowledge sets");
            return [];
        }

        var seeded = new List<Guid>();
        foreach (var prompt in await _reader.GetPromptsUnrestrictedAsync(cancellationToken))
        {
            if (prompt.KnowledgeSetIds.Count > 0 || prompt.DateCreated > cutoff)
            {
                continue;
            }

            prompt.KnowledgeSetIds = setIds;
            try
            {
                await _writer.SavePromptUnrestrictedAsync(prompt, cancellationToken);
                seeded.Add(prompt.Id);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // One prompt that can't be saved must not block the rest. It is logged, not retried
                // (see HandleAsync), so it can be assigned by hand.
                _logger.LogWarning(ex, "Failed to assign knowledge sets to prompt {PromptId}; assign them by hand", prompt.Id);
            }
        }

        _logger.LogInformation(
            "Assigned knowledge sets {KnowledgeSetIds} to {Count} existing prompt(s): {PromptIds}",
            setIds,
            seeded.Count,
            seeded);

        return seeded;
    }

    private static bool TryParseCutoff(string? value, out DateTime cutoff)
        => DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out cutoff);
}
