using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using Umbraco.AI.Core.Analytics.Usage;
using Umbraco.AI.Extensions;
using Umbraco.Cms.Persistence.EFCore.Scoping;

namespace Umbraco.AI.Persistence.Analytics.Usage;

/// <summary>
/// EF Core repository for managing aggregated AI usage statistics.
/// </summary>
internal sealed class EFCoreAIUsageStatisticsRepository : IAIUsageStatisticsRepository
{
    private readonly IEFCoreScopeProvider<UmbracoAIDbContext> _scopeProvider;
    private readonly ILogger<EFCoreAIUsageStatisticsRepository> _logger;

    public EFCoreAIUsageStatisticsRepository(
        IEFCoreScopeProvider<UmbracoAIDbContext> scopeProvider,
        ILogger<EFCoreAIUsageStatisticsRepository> logger)
    {
        _scopeProvider = scopeProvider;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<IEnumerable<AIUsageStatistics>> GetHourlyByPeriodAsync(
        DateTime from,
        DateTime to,
        AIUsageFilter? filter = null,
        CancellationToken ct = default)
    {
        using IEFCoreScope<UmbracoAIDbContext> scope = _scopeProvider.CreateScope();

        var entities = await scope.ExecuteWithContextAsync(async db =>
        {
            var query = db.UsageStatisticsHourly
                .AsNoTracking()
                .Where(s => s.Period >= from && s.Period < to);

            query = ApplyFilter(query, filter);

            return await query
                .OrderBy(s => s.Period)
                .ToListAsync(ct);
        });

        _logger.LogDebug(
            "Retrieved {Count} hourly statistics for period {From} to {To}",
            entities.Count,
            from,
            to);

        scope.Complete();
        return entities.Select(AIUsageRecordFactory.BuildStatisticsDomain);
    }

    /// <inheritdoc />
    public async Task<IEnumerable<AIUsageStatistics>> GetDailyByPeriodAsync(
        DateTime from,
        DateTime to,
        AIUsageFilter? filter = null,
        CancellationToken ct = default)
    {
        using IEFCoreScope<UmbracoAIDbContext> scope = _scopeProvider.CreateScope();

        var entities = await scope.ExecuteWithContextAsync(async db =>
        {
            var query = db.UsageStatisticsDaily
                .AsNoTracking()
                .Where(s => s.Period >= from && s.Period < to);

            query = ApplyFilter(query, filter);

            return await query
                .OrderBy(s => s.Period)
                .ToListAsync(ct);
        });

        _logger.LogDebug(
            "Retrieved {Count} daily statistics for period {From} to {To}",
            entities.Count,
            from,
            to);

        scope.Complete();
        return entities.Select(AIUsageRecordFactory.BuildStatisticsDomain);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AIUsageStatisticsTotal>> GetHourlyTotalsAsync(
        DateTime from,
        DateTime to,
        AIUsageBreakdownDimension? dimension,
        CancellationToken ct = default)
    {
        using IEFCoreScope<UmbracoAIDbContext> scope = _scopeProvider.CreateScope();

        var totals = await scope.ExecuteWithContextAsync(async db =>
            await AIUsageStatisticsSummer.SumAsync(
                db.UsageStatisticsHourly.Where(s => s.Period >= from && s.Period < to),
                dimension,
                ct));

        scope.Complete();
        return totals;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AIUsageStatisticsTotal>> GetDailyTotalsAsync(
        DateTime from,
        DateTime to,
        AIUsageBreakdownDimension? dimension,
        CancellationToken ct = default)
    {
        using IEFCoreScope<UmbracoAIDbContext> scope = _scopeProvider.CreateScope();

        var totals = await scope.ExecuteWithContextAsync(async db =>
            await AIUsageStatisticsSummer.SumAsync(
                db.UsageStatisticsDaily.Where(s => s.Period >= from && s.Period < to),
                dimension,
                ct));

        scope.Complete();
        return totals;
    }

    /// <inheritdoc />
    public async Task SaveHourlyBatchAsync(
        IEnumerable<AIUsageStatistics> statistics,
        CancellationToken ct = default)
    {
        var entities = statistics
            .Select(AIUsageRecordFactory.BuildHourlyStatisticsEntity)
            .ToList();

        if (entities.Count == 0)
        {
            _logger.LogDebug("No hourly statistics to save");
            return;
        }

        using IEFCoreScope<UmbracoAIDbContext> scope = _scopeProvider.CreateScope();

        await scope.ExecuteWithContextAsync(async db =>
        {
            await db.UsageStatisticsHourly.AddRangeAsync(entities, ct);
            await db.SaveChangesAsync(ct);
            return true;
        });

        _logger.LogInformation(
            "Saved {Count} hourly statistics records",
            entities.Count);

        scope.Complete();
    }

    /// <inheritdoc />
    public async Task SaveDailyBatchAsync(
        IEnumerable<AIUsageStatistics> statistics,
        CancellationToken ct = default)
    {
        var entities = statistics
            .Select(AIUsageRecordFactory.BuildDailyStatisticsEntity)
            .ToList();

        if (entities.Count == 0)
        {
            _logger.LogDebug("No daily statistics to save");
            return;
        }

        using IEFCoreScope<UmbracoAIDbContext> scope = _scopeProvider.CreateScope();

        await scope.ExecuteWithContextAsync(async db =>
        {
            await db.UsageStatisticsDaily.AddRangeAsync(entities, ct);
            await db.SaveChangesAsync(ct);
            return true;
        });

        _logger.LogInformation(
            "Saved {Count} daily statistics records",
            entities.Count);

        scope.Complete();
    }

    /// <inheritdoc />
    public async Task<DateTime?> GetLastAggregatedHourlyPeriodAsync(CancellationToken ct = default)
    {
        using IEFCoreScope<UmbracoAIDbContext> scope = _scopeProvider.CreateScope();

        var lastPeriod = await scope.ExecuteWithContextAsync(async db =>
            await db.UsageStatisticsHourly.MaxAsync(s => (DateTime?)s.Period, ct));

        _logger.LogDebug("Last aggregated hourly period: {Period}", lastPeriod);

        scope.Complete();
        return lastPeriod;
    }

    /// <inheritdoc />
    public async Task<DateTime?> GetFirstAggregatedHourlyPeriodAsync(CancellationToken ct = default)
    {
        using IEFCoreScope<UmbracoAIDbContext> scope = _scopeProvider.CreateScope();

        var firstPeriod = await scope.ExecuteWithContextAsync(async db =>
            await db.UsageStatisticsHourly.MinAsync(s => (DateTime?)s.Period, ct));

        scope.Complete();
        return firstPeriod;
    }

    /// <inheritdoc />
    public async Task<DateTime?> GetFirstAggregatedDailyPeriodAsync(CancellationToken ct = default)
    {
        using IEFCoreScope<UmbracoAIDbContext> scope = _scopeProvider.CreateScope();

        var firstPeriod = await scope.ExecuteWithContextAsync(async db =>
            await db.UsageStatisticsDaily.MinAsync(s => (DateTime?)s.Period, ct));

        scope.Complete();
        return firstPeriod;
    }

    /// <inheritdoc />
    public async Task<DateTime?> GetLastAggregatedDailyPeriodAsync(CancellationToken ct = default)
    {
        using IEFCoreScope<UmbracoAIDbContext> scope = _scopeProvider.CreateScope();

        var lastPeriod = await scope.ExecuteWithContextAsync(async db =>
            await db.UsageStatisticsDaily.MaxAsync(s => (DateTime?)s.Period, ct));

        _logger.LogDebug("Last aggregated daily period: {Period}", lastPeriod);

        scope.Complete();
        return lastPeriod;
    }

    /// <inheritdoc />
    public async Task DeleteHourlyForPeriodAsync(DateTime period, CancellationToken ct = default)
    {
        using IEFCoreScope<UmbracoAIDbContext> scope = _scopeProvider.CreateScope();

        await scope.ExecuteWithContextAsync(async db =>
        {
            await db.BeginWriteAsync<AIUsageStatisticsHourlyEntity>(ct);

            var statsToDelete = await db.UsageStatisticsHourly
                .Where(s => s.Period == period)
                .ToListAsync(ct);

            if (statsToDelete.Count == 0)
            {
                _logger.LogDebug("No hourly statistics found to delete for period {Period}", period);
                return true;
            }

            db.UsageStatisticsHourly.RemoveRange(statsToDelete);
            await db.SaveChangesAsync(ct);

            _logger.LogInformation(
                "Deleted {Count} hourly statistics records for period {Period}",
                statsToDelete.Count,
                period);

            return true;
        });

        scope.Complete();
    }

    /// <inheritdoc />
    public async Task DeleteDailyForPeriodAsync(DateTime period, CancellationToken ct = default)
    {
        using IEFCoreScope<UmbracoAIDbContext> scope = _scopeProvider.CreateScope();

        await scope.ExecuteWithContextAsync(async db =>
        {
            await db.BeginWriteAsync<AIUsageStatisticsDailyEntity>(ct);

            var statsToDelete = await db.UsageStatisticsDaily
                .Where(s => s.Period == period)
                .ToListAsync(ct);

            if (statsToDelete.Count == 0)
            {
                _logger.LogDebug("No daily statistics found to delete for period {Period}", period);
                return true;
            }

            db.UsageStatisticsDaily.RemoveRange(statsToDelete);
            await db.SaveChangesAsync(ct);

            _logger.LogInformation(
                "Deleted {Count} daily statistics records for period {Period}",
                statsToDelete.Count,
                period);

            return true;
        });

        scope.Complete();
    }

    /// <inheritdoc />
    public async Task DeleteHourlyOlderThanAsync(DateTime olderThan, CancellationToken ct = default)
    {
        using IEFCoreScope<UmbracoAIDbContext> scope = _scopeProvider.CreateScope();

        await scope.ExecuteWithContextAsync(async db =>
        {
            await db.BeginWriteAsync<AIUsageStatisticsHourlyEntity>(ct);

            var statsToDelete = await db.UsageStatisticsHourly
                .Where(s => s.Period < olderThan)
                .ToListAsync(ct);

            if (statsToDelete.Count == 0)
            {
                _logger.LogDebug("No hourly statistics found to delete older than {Date}", olderThan);
                return true;
            }

            db.UsageStatisticsHourly.RemoveRange(statsToDelete);
            await db.SaveChangesAsync(ct);

            _logger.LogInformation(
                "Deleted {Count} hourly statistics records older than {Date}",
                statsToDelete.Count,
                olderThan);

            return true;
        });

        scope.Complete();
    }

    /// <inheritdoc />
    public async Task DeleteDailyOlderThanAsync(DateTime olderThan, CancellationToken ct = default)
    {
        using IEFCoreScope<UmbracoAIDbContext> scope = _scopeProvider.CreateScope();

        await scope.ExecuteWithContextAsync(async db =>
        {
            await db.BeginWriteAsync<AIUsageStatisticsDailyEntity>(ct);

            var statsToDelete = await db.UsageStatisticsDaily
                .Where(s => s.Period < olderThan)
                .ToListAsync(ct);

            if (statsToDelete.Count == 0)
            {
                _logger.LogDebug("No daily statistics found to delete older than {Date}", olderThan);
                return true;
            }

            db.UsageStatisticsDaily.RemoveRange(statsToDelete);
            await db.SaveChangesAsync(ct);

            _logger.LogInformation(
                "Deleted {Count} daily statistics records older than {Date}",
                statsToDelete.Count,
                olderThan);

            return true;
        });

        scope.Complete();
    }

    /// <summary>
    /// Applies filter criteria to hourly statistics query.
    /// </summary>
    private static IQueryable<AIUsageStatisticsHourlyEntity> ApplyFilter(
        IQueryable<AIUsageStatisticsHourlyEntity> query,
        AIUsageFilter? filter)
    {
        if (filter == null)
            return query;

        if (filter.ProviderId != null)
            query = query.Where(s => s.ProviderId == filter.ProviderId);

        if (filter.ModelId != null)
            query = query.Where(s => s.ModelId == filter.ModelId);

        if (filter.ProfileId != null)
            query = query.Where(s => s.ProfileId == filter.ProfileId.Value);

        if (filter.Capability != null)
            query = query.Where(s => s.Capability == (int)filter.Capability.Value);

        if (filter.UserId != null)
            query = query.Where(s => s.UserId == filter.UserId);

        if (filter.EntityType != null)
            query = query.Where(s => s.EntityType == filter.EntityType);

        if (filter.FeatureType != null)
            query = query.Where(s => s.FeatureType == filter.FeatureType);

        return query;
    }

    /// <summary>
    /// Applies filter criteria to daily statistics query.
    /// </summary>
    private static IQueryable<AIUsageStatisticsDailyEntity> ApplyFilter(
        IQueryable<AIUsageStatisticsDailyEntity> query,
        AIUsageFilter? filter)
    {
        if (filter == null)
            return query;

        if (filter.ProviderId != null)
            query = query.Where(s => s.ProviderId == filter.ProviderId);

        if (filter.ModelId != null)
            query = query.Where(s => s.ModelId == filter.ModelId);

        if (filter.ProfileId != null)
            query = query.Where(s => s.ProfileId == filter.ProfileId.Value);

        if (filter.Capability != null)
            query = query.Where(s => s.Capability == (int)filter.Capability.Value);

        if (filter.UserId != null)
            query = query.Where(s => s.UserId == filter.UserId);

        if (filter.EntityType != null)
            query = query.Where(s => s.EntityType == filter.EntityType);

        if (filter.FeatureType != null)
            query = query.Where(s => s.FeatureType == filter.FeatureType);

        return query;
    }
}
