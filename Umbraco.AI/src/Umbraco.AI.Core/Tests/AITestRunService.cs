using Umbraco.AI.Core.Models;
using Umbraco.Cms.Core.Models;

namespace Umbraco.AI.Core.Tests;

/// <summary>
/// Service implementation for AI test run management and analysis.
/// </summary>
internal sealed class AITestRunService : IAITestRunService
{
    private readonly IAITestRunRepository _runRepository;
    private readonly IAITestTranscriptRepository _transcriptRepository;
    private readonly IAITestRepository _testRepository;

    public AITestRunService(
        IAITestRunRepository runRepository,
        IAITestTranscriptRepository transcriptRepository,
        IAITestRepository testRepository)
    {
        _runRepository = runRepository;
        _transcriptRepository = transcriptRepository;
        _testRepository = testRepository;
    }

    /// <inheritdoc />
    public Task<AITestRun?> GetTestRunAsync(Guid id, CancellationToken cancellationToken = default)
        => _runRepository.GetByIdAsync(id, cancellationToken);

    /// <inheritdoc />
    public Task<IEnumerable<AITestRun>> GetRunsByTestAsync(Guid testId, CancellationToken cancellationToken = default)
    {
        // Repository already returns runs ordered by ExecutedAt descending
        return _runRepository.GetByTestIdAsync(testId, cancellationToken);
    }

    /// <inheritdoc />
    public Task<(IEnumerable<AITestRun> Items, int Total)> GetRunsPagedAsync(
        Guid? testId = null,
        Guid? batchId = null,
        AITestRunStatus? status = null,
        Guid? executionId = null,
        Guid? variationId = null,
        int skip = 0,
        int take = 20,
        CancellationToken cancellationToken = default)
        => _runRepository.GetPagedAsync(testId, batchId, status, executionId, variationId, skip, take, cancellationToken);

    /// <inheritdoc />
    public Task<AITestRun?> GetLatestTestRunAsync(Guid testId, CancellationToken cancellationToken = default)
    {
        // Use efficient repository method that fetches only the latest run at database level
        return _runRepository.GetLatestByTestIdAsync(testId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<(AITestRun? Run, AITestTranscript? Transcript)> GetTestRunWithTranscriptAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var run = await _runRepository.GetByIdAsync(id, cancellationToken);
        if (run is null)
        {
            return (null, null);
        }

        AITestTranscript? transcript = null;
        if (run.TranscriptId.HasValue)
        {
            transcript = await _transcriptRepository.GetByIdAsync(run.TranscriptId.Value, cancellationToken);
        }

        return (run, transcript);
    }

    /// <inheritdoc />
    public async Task<AITestRunComparison> CompareTestRunsAsync(
        Guid baselineTestRunId,
        Guid comparisonTestRunId,
        CancellationToken cancellationToken = default)
    {
        var baselineRun = await _runRepository.GetByIdAsync(baselineTestRunId, cancellationToken)
            ?? throw new InvalidOperationException($"Baseline run {baselineTestRunId} not found");

        var comparisonRun = await _runRepository.GetByIdAsync(comparisonTestRunId, cancellationToken)
            ?? throw new InvalidOperationException($"Comparison run {comparisonTestRunId} not found");

        // Detect regression/improvement
        var isRegression = baselineRun.Status == AITestRunStatus.Passed && comparisonRun.Status != AITestRunStatus.Passed;
        var isImprovement = baselineRun.Status != AITestRunStatus.Passed && comparisonRun.Status == AITestRunStatus.Passed;

        // Calculate duration change
        var durationChange = comparisonRun.DurationMs - baselineRun.DurationMs;

        // Load test to get grader names
        var test = await _testRepository.GetByIdAsync(baselineRun.TestId, cancellationToken);
        // Tests saved before grader IDs were filled in can hold the same ID more than once
        var graderNames = test?.Graders.DistinctBy(g => g.Id).ToDictionary(g => g.Id, g => g.Name)
            ?? new Dictionary<Guid, string>();

        // Compare grader results
        var graderComparisons = new List<AITestGraderComparison>();

        // Get all unique grader IDs from both runs
        var allGraderIds = baselineRun.GraderResults
            .Select(r => r.GraderId)
            .Union(comparisonRun.GraderResults.Select(r => r.GraderId))
            .Distinct();

        foreach (var graderId in allGraderIds)
        {
            var baselineResult = baselineRun.GraderResults.FirstOrDefault(r => r.GraderId == graderId);
            var comparisonResult = comparisonRun.GraderResults.FirstOrDefault(r => r.GraderId == graderId);

            var changed = false;
            var scoreChange = 0.0;

            if (baselineResult != null && comparisonResult != null)
            {
                changed = baselineResult.Passed != comparisonResult.Passed ||
                         Math.Abs(baselineResult.Score - comparisonResult.Score) > 0.001;
                scoreChange = comparisonResult.Score - baselineResult.Score;
            }
            else
            {
                // Grader was added or removed between runs
                changed = true;
            }

            graderComparisons.Add(new AITestGraderComparison
            {
                GraderId = graderId,
                GraderName = graderNames.TryGetValue(graderId, out var name) ? name : graderId.ToString(),
                BaselineResult = baselineResult,
                ComparisonResult = comparisonResult,
                Changed = changed,
                ScoreChange = scoreChange
            });
        }

        return new AITestRunComparison
        {
            BaselineRun = baselineRun,
            ComparisonRun = comparisonRun,
            IsRegression = isRegression,
            IsImprovement = isImprovement,
            DurationChangeMs = durationChange,
            GraderComparisons = graderComparisons,
            UsageComparison = CompareUsage(baselineRun.Outcome?.Usage, comparisonRun.Outcome?.Usage)
        };
    }

    private static AITestUsageComparison? CompareUsage(AITestUsage? baseline, AITestUsage? comparison)
    {
        // Without usage on both sides there is nothing meaningful to subtract
        if (baseline is null || comparison is null)
        {
            return null;
        }

        var baselineEntries = baseline.Breakdown.ToLookup(UsageEntryKey);
        var comparisonEntries = comparison.Breakdown.ToLookup(UsageEntryKey);

        // Keep the baseline's order, then add entries only the comparison run has
        var keys = baseline.Breakdown.Select(UsageEntryKey)
            .Concat(comparison.Breakdown.Select(UsageEntryKey))
            .Distinct()
            .ToList();

        var entries = keys.Select(key =>
        {
            var baselineEntry = baselineEntries[key].FirstOrDefault();
            var comparisonEntry = comparisonEntries[key].FirstOrDefault();

            return new AITestUsageEntryComparison
            {
                Capability = key.Capability,
                ProviderId = key.ProviderId,
                ModelId = key.ModelId,
                ProfileId = key.ProfileId,
                ProfileAlias = (comparisonEntry ?? baselineEntry)?.ProfileAlias,
                FeatureType = key.FeatureType,
                FeatureId = key.FeatureId,
                FeatureAlias = key.FeatureAlias,
                BaselineEntry = baselineEntry,
                ComparisonEntry = comparisonEntry,
                TotalTokensChange = (comparisonEntry?.TotalTokens ?? 0) - (baselineEntry?.TotalTokens ?? 0),
                CallDurationChangeMs = (comparisonEntry?.DurationMs ?? 0) - (baselineEntry?.DurationMs ?? 0),
                FailedCallCountChange = (comparisonEntry?.FailedCallCount ?? 0) - (baselineEntry?.FailedCallCount ?? 0),
            };
        }).ToList();

        return new AITestUsageComparison
        {
            InputTokensChange = comparison.InputTokens - baseline.InputTokens,
            OutputTokensChange = comparison.OutputTokens - baseline.OutputTokens,
            TotalTokensChange = comparison.TotalTokens - baseline.TotalTokens,
            CallCountChange = comparison.CallCount - baseline.CallCount,
            FailedCallCountChange = comparison.FailedCallCount - baseline.FailedCallCount,
            CallDurationChangeMs = comparison.DurationMs - baseline.DurationMs,
            HasUnreportedCalls = baseline.UnreportedCallCount > 0 || comparison.UnreportedCallCount > 0,
            BreakdownChanged = entries.Any(e => e.BaselineEntry is null || e.ComparisonEntry is null),
            Entries = entries,
        };
    }

    // Profile alias is left out of the key: it is a label for ProfileId, and renaming a profile
    // between runs should not make the same calls look like a different entry
    private static (AICapability Capability, string? ProviderId, string? ModelId, Guid? ProfileId,
        string? FeatureType, Guid? FeatureId, string? FeatureAlias) UsageEntryKey(AITestUsageEntry entry)
        => (entry.Capability, entry.ProviderId, entry.ModelId, entry.ProfileId,
            entry.FeatureType, entry.FeatureId, entry.FeatureAlias);

    /// <inheritdoc />
    public async Task<bool> SetBaselineTestRunAsync(Guid testId, Guid testRunId, CancellationToken cancellationToken = default)
    {
        // Verify the run exists and belongs to the test
        var run = await _runRepository.GetByIdAsync(testRunId, cancellationToken);
        if (run is null || run.TestId != testId)
        {
            return false;
        }

        // Verify the test exists
        var test = await _testRepository.GetByIdAsync(testId, cancellationToken);
        if (test is null)
        {
            return false;
        }

        // Update the test's baseline run ID
        test.BaselineRunId = testRunId;
        await _testRepository.SaveAsync(test, userId: null, cancellationToken);

        return true;
    }

    /// <inheritdoc />
    public async Task<bool> DeleteTestRunAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var run = await _runRepository.GetByIdAsync(id, cancellationToken);
        if (run is null)
        {
            return false;
        }

        // Delete associated transcript if exists
        if (run.TranscriptId.HasValue)
        {
            await _transcriptRepository.DeleteAsync(run.TranscriptId.Value, cancellationToken);
        }

        // Delete the run
        return await _runRepository.DeleteAsync(id, cancellationToken);
    }

    /// <inheritdoc />
    public Task<int> DeleteOldTestRunsAsync(Guid testId, int keepCount, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(keepCount);

        // Use efficient repository method that performs bulk deletion with transcript cleanup
        return _runRepository.DeleteOldRunsAsync(testId, keepCount, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<AITestMetrics> CalculateMetricsAsync(
        IEnumerable<Guid> runIds,
        CancellationToken cancellationToken = default)
    {
        var runIdsList = runIds.ToList();
        if (runIdsList.Count == 0)
        {
            throw new ArgumentException("At least one run ID must be provided", nameof(runIds));
        }

        // Fetch all runs
        var runs = new List<AITestRun>();
        foreach (var runId in runIdsList)
        {
            var run = await _runRepository.GetByIdAsync(runId, cancellationToken);
            if (run != null)
            {
                runs.Add(run);
            }
        }

        if (runs.Count == 0)
        {
            throw new InvalidOperationException("No valid runs found for the provided IDs");
        }

        // All runs should be for the same test
        var testId = runs[0].TestId;
        if (runs.Any(r => r.TestId != testId))
        {
            throw new InvalidOperationException("All runs must belong to the same test");
        }

        return CalculateMetricsFromRuns(testId, runs);
    }

    /// <inheritdoc />
    public async Task<AITestExecutionResult?> GetExecutionResultAsync(
        Guid executionId,
        CancellationToken cancellationToken = default)
    {
        var runs = await _runRepository.GetByExecutionIdAsync(executionId, cancellationToken);
        var runsList = runs.ToList();

        if (runsList.Count == 0)
        {
            return null;
        }

        var testId = runsList[0].TestId;
        var batchId = runsList[0].BatchId;

        // Split runs by variation
        var defaultRuns = runsList.Where(r => r.VariationId is null).ToList();
        var variationGroups = runsList
            .Where(r => r.VariationId.HasValue)
            .GroupBy(r => r.VariationId!.Value)
            .ToList();

        var defaultMetrics = CalculateMetricsFromRuns(testId, defaultRuns);

        var variationMetrics = variationGroups.Select(g => new AITestVariationMetrics
        {
            VariationId = g.Key,
            VariationName = g.First().VariationName ?? g.Key.ToString(),
            Metrics = CalculateMetricsFromRuns(testId, g.ToList())
        }).ToList();

        // Aggregate across all runs
        var aggregateMetrics = CalculateMetricsFromRuns(testId, runsList);

        return new AITestExecutionResult
        {
            TestId = testId,
            ExecutionId = executionId,
            BatchId = batchId,
            DefaultMetrics = defaultMetrics,
            VariationMetrics = variationMetrics,
            AggregateMetrics = aggregateMetrics
        };
    }

    /// <inheritdoc />
    public async Task<AITestVariationComparison> CompareVariationsAsync(
        Guid executionId,
        Guid? sourceVariationId,
        Guid comparisonVariationId,
        CancellationToken cancellationToken = default)
    {
        var runs = await _runRepository.GetByExecutionIdAsync(executionId, cancellationToken);
        var runsList = runs.ToList();

        if (runsList.Count == 0)
        {
            throw new InvalidOperationException($"No runs found for execution {executionId}");
        }

        var testId = runsList[0].TestId;

        // Get source runs (null variationId = default config)
        var sourceRuns = runsList.Where(r => r.VariationId == sourceVariationId).ToList();
        var comparisonRuns = runsList.Where(r => r.VariationId == comparisonVariationId).ToList();

        if (sourceRuns.Count == 0)
        {
            throw new InvalidOperationException(
                sourceVariationId is null
                    ? $"No default config runs found for execution {executionId}"
                    : $"No runs found for variation {sourceVariationId} in execution {executionId}");
        }

        if (comparisonRuns.Count == 0)
        {
            throw new InvalidOperationException(
                $"No runs found for variation {comparisonVariationId} in execution {executionId}");
        }

        var sourceMetrics = CalculateMetricsFromRuns(testId, sourceRuns);
        var comparisonMetrics = CalculateMetricsFromRuns(testId, comparisonRuns);

        var sourceName = sourceVariationId is null
            ? "Default"
            : sourceRuns.First().VariationName ?? sourceVariationId.Value.ToString();
        var comparisonName = comparisonRuns.First().VariationName ?? comparisonVariationId.ToString();

        var passRateDelta = comparisonMetrics.PassAtK - sourceMetrics.PassAtK;

        var sourceAvgDuration = sourceRuns.Count > 0 ? sourceRuns.Average(r => r.DurationMs) : 0;
        var comparisonAvgDuration = comparisonRuns.Count > 0 ? comparisonRuns.Average(r => r.DurationMs) : 0;
        var durationDelta = comparisonAvgDuration - sourceAvgDuration;

        return new AITestVariationComparison
        {
            SourceVariationName = sourceName,
            SourceMetrics = sourceMetrics,
            ComparisonVariationName = comparisonName,
            ComparisonMetrics = comparisonMetrics,
            PassRateDelta = passRateDelta,
            AverageDurationDeltaMs = durationDelta,
            IsRegression = passRateDelta < -0.001,
            IsImprovement = passRateDelta > 0.001
        };
    }

    /// <summary>
    /// Calculates pass@k metrics from a set of runs.
    /// </summary>
    private static AITestMetrics CalculateMetricsFromRuns(Guid testId, IReadOnlyList<AITestRun> runs)
    {
        var totalRuns = runs.Count;
        var passedRuns = runs.Count(r => r.Status == AITestRunStatus.Passed);

        var passAtK = totalRuns > 0 ? (double)passedRuns / totalRuns : 0.0;
        var passToTheK = passedRuns == totalRuns && totalRuns > 0 ? 1.0 : 0.0;

        return new AITestMetrics
        {
            TestId = testId,
            TotalRuns = totalRuns,
            PassedRuns = passedRuns,
            PassAtK = passAtK,
            PassToTheK = passToTheK,
            RunIds = runs.Select(r => r.Id).ToList()
        };
    }
}
