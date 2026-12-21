using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using Umbraco.AI.Core.Analytics.Usage;
using Umbraco.AI.Extensions;
using Umbraco.Cms.Persistence.EFCore.Scoping;

namespace Umbraco.AI.Persistence.Analytics.Usage;

/// <summary>
/// EF Core repository for managing raw AI usage records.
/// </summary>
internal sealed class EFCoreAIUsageRecordRepository : IAIUsageRecordRepository
{
    private readonly IEFCoreScopeProvider<UmbracoAIDbContext> _scopeProvider;
    private readonly ILogger<EFCoreAIUsageRecordRepository> _logger;

    public EFCoreAIUsageRecordRepository(
        IEFCoreScopeProvider<UmbracoAIDbContext> scopeProvider,
        ILogger<EFCoreAIUsageRecordRepository> logger)
    {
        _scopeProvider = scopeProvider;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task SaveAsync(AIUsageRecord record, CancellationToken ct = default)
    {
        using IEFCoreScope<UmbracoAIDbContext> scope = _scopeProvider.CreateScope();

        await scope.ExecuteWithContextAsync(async db =>
        {
            var entity = AIUsageRecordFactory.BuildUsageRecordEntity(record);
            await db.UsageRecords.AddAsync(entity, ct);
            await db.SaveChangesAsync(ct);

            _logger.LogDebug(
                "Saved usage record {RecordId} for profile {ProfileAlias} at {Timestamp}",
                record.Id,
                record.ProfileAlias,
                record.Timestamp);

            return true;
        });

        scope.Complete();
    }

    /// <inheritdoc />
    public async Task<IEnumerable<AIUsageRecord>> GetRecordsByPeriodAsync(
        DateTime from,
        DateTime to,
        CancellationToken ct = default)
    {
        using IEFCoreScope<UmbracoAIDbContext> scope = _scopeProvider.CreateScope();

        var entities = await scope.ExecuteWithContextAsync(async db =>
            await db.UsageRecords
                .AsNoTracking()
                .Where(r => r.Timestamp >= from && r.Timestamp < to)
                .OrderBy(r => r.Timestamp)
                .ToListAsync(ct));

        _logger.LogDebug(
            "Retrieved {Count} usage records for period {From} to {To}",
            entities.Count,
            from,
            to);

        scope.Complete();
        return entities.Select(AIUsageRecordFactory.BuildUsageRecordDomain);
    }

    /// <inheritdoc />
    public async Task DeleteRecordsByPeriodAsync(
        DateTime from,
        DateTime to,
        CancellationToken ct = default)
    {
        using IEFCoreScope<UmbracoAIDbContext> scope = _scopeProvider.CreateScope();

        await scope.ExecuteWithContextAsync(async db =>
        {
            await db.BeginWriteAsync<AIUsageRecordEntity>(ct);

            var recordsToDelete = await db.UsageRecords
                .Where(r => r.Timestamp >= from && r.Timestamp < to)
                .ToListAsync(ct);

            if (recordsToDelete.Count == 0)
            {
                _logger.LogDebug(
                    "No usage records found to delete for period {From} to {To}",
                    from,
                    to);
                return true;
            }

            db.UsageRecords.RemoveRange(recordsToDelete);
            await db.SaveChangesAsync(ct);

            _logger.LogInformation(
                "Deleted {Count} usage records for period {From} to {To}",
                recordsToDelete.Count,
                from,
                to);

            return true;
        });

        scope.Complete();
    }

    /// <inheritdoc />
    public async Task<DateTime?> GetFirstRecordTimestampAsync(CancellationToken ct = default)
    {
        using IEFCoreScope<UmbracoAIDbContext> scope = _scopeProvider.CreateScope();

        var firstTimestamp = await scope.ExecuteWithContextAsync(async db =>
            await db.UsageRecords.MinAsync(r => (DateTime?)r.Timestamp, ct));

        scope.Complete();
        return firstTimestamp;
    }
}
