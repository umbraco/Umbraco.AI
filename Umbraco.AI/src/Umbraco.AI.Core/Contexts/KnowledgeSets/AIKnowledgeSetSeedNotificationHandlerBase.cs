using System.Globalization;

using Microsoft.Extensions.Logging;

using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Sync;

namespace Umbraco.AI.Core.Contexts.KnowledgeSets;

/// <summary>
/// Assigns every installed knowledge set, once, to the items (agents, prompts) that existed when the site
/// upgraded to opt-in knowledge sets, so they keep the knowledge they had when sets were global.
/// </summary>
/// <remarks>
/// <para>
/// A package migration calls <see cref="RecordCutoff"/> to store when the upgrade ran. Once the site has
/// started, this handler seeds the items created at or before that cutoff that have no knowledge sets,
/// then marks the seed done. Items created after the upgrade are never touched. It runs at startup, not
/// in the migration, because the services that save items (and raise their saved notifications) aren't
/// safe to call inside a migration.
/// </para>
/// <para>
/// If the pass can't run (e.g. reading the items fails) it is logged and retried on the next start. An
/// item that fails to save is logged and skipped, and the seed is still marked done: a retry would pick
/// items out by an empty list again, and so also refill any item an admin has emptied on purpose since.
/// </para>
/// </remarks>
/// <typeparam name="TItem">The type of item seeded.</typeparam>
public abstract class AIKnowledgeSetSeedNotificationHandlerBase<TItem>
    : INotificationAsyncHandler<UmbracoApplicationStartedNotification>
{
    /// <summary>
    /// The value stored under the state key once the seed has run.
    /// </summary>
    public const string Done = "done";

    private readonly IRuntimeState _runtimeState;
    private readonly IServerRoleAccessor _serverRoleAccessor;
    private readonly IKeyValueService _keyValueService;
    private readonly AIKnowledgeSetCollection _knowledgeSets;
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="AIKnowledgeSetSeedNotificationHandlerBase{TItem}"/> class.
    /// </summary>
    protected AIKnowledgeSetSeedNotificationHandlerBase(
        IRuntimeState runtimeState,
        IServerRoleAccessor serverRoleAccessor,
        IKeyValueService keyValueService,
        AIKnowledgeSetCollection knowledgeSets,
        ILogger logger)
    {
        _runtimeState = runtimeState;
        _serverRoleAccessor = serverRoleAccessor;
        _keyValueService = keyValueService;
        _knowledgeSets = knowledgeSets;
        _logger = logger;
    }

    /// <summary>
    /// The key-value entry holding the cutoff (round-trip UTC), or <see cref="Done"/> once seeded.
    /// </summary>
    protected abstract string StateKey { get; }

    /// <summary>
    /// The plural name of the items, for log messages (e.g. "agents").
    /// </summary>
    protected abstract string ItemsName { get; }

    /// <summary>
    /// Stores the cutoff under <paramref name="stateKey"/> unless a seed is already pending or done, and
    /// returns the stored value.
    /// </summary>
    public static DateTime RecordCutoff(IKeyValueService keyValueService, string stateKey, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(keyValueService);

        var existing = keyValueService.GetValue(stateKey);
        if (TryParseCutoff(existing, out var pending))
        {
            return pending;
        }

        if (existing != Done)
        {
            keyValueService.SetValue(stateKey, utcNow.ToString("O", CultureInfo.InvariantCulture));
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
            _keyValueService.SetValue(StateKey, Done);
        }
        catch (Exception ex)
        {
            // Never stop the site from starting; the seed runs again on the next start.
            _logger.LogError(ex, "Failed to assign knowledge sets to existing {Items}; will retry on the next start", ItemsName);
        }
    }

    /// <summary>
    /// Gets every item, whatever its access restrictions.
    /// </summary>
    protected abstract Task<IEnumerable<TItem>> GetItemsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Gets the ID of an item, for log messages.
    /// </summary>
    protected abstract Guid GetItemId(TItem item);

    /// <summary>
    /// Gets the item's knowledge sets, or <c>null</c> when the item can't hold any (it is then skipped).
    /// </summary>
    protected abstract IReadOnlyList<string>? GetKnowledgeSetIds(TItem item);

    /// <summary>
    /// Gets when the item was created.
    /// </summary>
    protected abstract DateTime GetDateCreated(TItem item);

    /// <summary>
    /// Sets the item's knowledge sets.
    /// </summary>
    protected abstract void SetKnowledgeSetIds(TItem item, IReadOnlyList<string> knowledgeSetIds);

    /// <summary>
    /// Saves the item, whatever its access restrictions, raising its saved notification.
    /// </summary>
    protected abstract Task SaveItemAsync(TItem item, CancellationToken cancellationToken);

    /// <summary>
    /// Assigns every installed knowledge set to each item created at or before the cutoff that has none,
    /// and returns the IDs of the items saved.
    /// </summary>
    protected async Task<IReadOnlyList<Guid>> SeedAsync(DateTime cutoff, CancellationToken cancellationToken)
    {
        var setIds = _knowledgeSets.Select(s => s.Id).ToList();
        if (setIds.Count == 0)
        {
            _logger.LogInformation("No knowledge sets are installed; no existing {Items} were given knowledge sets", ItemsName);
            return [];
        }

        var seeded = new List<Guid>();
        foreach (var item in await GetItemsAsync(cancellationToken))
        {
            if (GetKnowledgeSetIds(item) is not { Count: 0 } || GetDateCreated(item) > cutoff)
            {
                continue;
            }

            SetKnowledgeSetIds(item, setIds);
            try
            {
                await SaveItemAsync(item, cancellationToken);
                seeded.Add(GetItemId(item));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // One item that can't be saved must not block the rest. It is logged, not retried (see
                // the remarks), so it can be assigned by hand.
                _logger.LogWarning(ex, "Failed to assign knowledge sets to {ItemId}; assign them by hand", GetItemId(item));
            }
        }

        _logger.LogInformation(
            "Assigned knowledge sets {KnowledgeSetIds} to {Count} existing {Items}: {ItemIds}",
            setIds,
            seeded.Count,
            ItemsName,
            seeded);

        return seeded;
    }

    private static bool TryParseCutoff(string? value, out DateTime cutoff)
        => DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out cutoff);
}
