using Umbraco.AI.Core.Tests;
using Umbraco.AI.Web.Api.Management.Common.Models;
using Umbraco.AI.Web.Api.Management.Provider.Models;
using Umbraco.AI.Web.Api.Management.Test.Models;
using Umbraco.AI.Web.Api.Management.TestRun.Models;
using Umbraco.Cms.Core.Mapping;

namespace Umbraco.AI.Web.Api.Management.Test.Mapping;

/// <summary>
/// Defines mappings between test domain models and API models.
/// </summary>
public class TestMapDefinition : IMapDefinition
{
    public void DefineMaps(IUmbracoMapper mapper)
    {
        // IAITestFeature -> TestFeatureResponseModel
        mapper.Define<IAITestFeature, TestFeatureResponseModel>((_, _) => new TestFeatureResponseModel(), MapTestFeature);

        // IAITestGrader -> TestGraderResponseModel
        mapper.Define<IAITestGrader, TestGraderResponseModel>((_, _) => new TestGraderResponseModel(), MapTestGrader);

        // AITest -> TestResponseModel
        mapper.Define<AITest, TestResponseModel>((source, context) => new TestResponseModel
        {
            Id = source.Id,
            Alias = source.Alias,
            Name = source.Name,
            Description = source.Description,
            TestFeatureId = source.TestFeatureId,
            TestTargetId = source.TestTargetId,
            ProfileId = source.ProfileId,
            ContextIds = source.ContextIds,
            KnowledgeSetIds = source.KnowledgeSetIds,
            TestFeatureConfig = source.TestFeatureConfig,
            Graders = source.Graders.Select(g => new TestGraderModel
            {
                Id = g.Id,
                GraderTypeId = g.GraderTypeId,
                Name = g.Name,
                Description = g.Description,
                Config = g.Config,
                Negate = g.Negate,
                Severity = g.Severity.ToString(),
                Weight = g.Weight
            }).ToList(),
            Variations = source.Variations.Select(v => new TestVariationModel
            {
                Id = v.Id,
                Name = v.Name,
                Description = v.Description,
                ProfileId = v.ProfileId,
                RunCount = v.RunCount,
                ContextIds = v.ContextIds,
                KnowledgeSetIds = v.KnowledgeSetIds,
                TestFeatureConfig = v.TestFeatureConfig
            }).ToList(),
            RunCount = source.RunCount,
            Tags = source.Tags,
            BaselineRunId = source.BaselineRunId,
            DateCreated = source.DateCreated,
            DateModified = source.DateModified,
            Version = source.Version
        });

        // AITest -> TestItemResponseModel
        mapper.Define<AITest, TestItemResponseModel>((source, context) => new TestItemResponseModel
        {
            Id = source.Id,
            Alias = source.Alias,
            Name = source.Name,
            Description = source.Description,
            TestFeatureId = source.TestFeatureId,
            Tags = source.Tags,
            RunCount = source.RunCount,
            DateCreated = source.DateCreated,
            DateModified = source.DateModified,
            Version = source.Version
        });

        // CreateTestRequestModel -> AITest
        mapper.Define<CreateTestRequestModel, AITest>((source, context) => new AITest
        {
            Alias = source.Alias,
            Name = source.Name,
            Description = source.Description,
            TestFeatureId = source.TestFeatureId,
            TestTargetId = source.TestTargetId,
            ProfileId = source.ProfileId,
            ContextIds = source.ContextIds?.ToList() ?? [],
            KnowledgeSetIds = source.KnowledgeSetIds?.ToList() ?? [],
            TestFeatureConfig = source.TestFeatureConfig,
            Graders = source.Graders.Select(g => new AITestGraderConfig
            {
                Id = g.Id,
                GraderTypeId = g.GraderTypeId,
                Name = g.Name,
                Description = g.Description,
                Config = g.Config,
                Negate = g.Negate,
                Severity = Enum.Parse<AITestGraderSeverity>(g.Severity, ignoreCase: true),
                Weight = g.Weight
            }).ToList(),
            Variations = source.Variations?.Select(v => new AITestVariation
            {
                Id = v.Id,
                Name = v.Name,
                Description = v.Description,
                ProfileId = v.ProfileId,
                RunCount = v.RunCount,
                ContextIds = v.ContextIds,
                KnowledgeSetIds = v.KnowledgeSetIds,
                TestFeatureConfig = v.TestFeatureConfig
            }).ToList() ?? [],
            RunCount = source.RunCount,
            Tags = source.Tags.ToList()
        });

        // UpdateTestRequestModel -> AITest (updates existing entity)
        // Note: Factory provides dummy values for required properties; MapFromUpdateRequest sets actual values
        mapper.Define<UpdateTestRequestModel, AITest>((_, _) => new AITest
        {
            Alias = string.Empty,
            Name = string.Empty,
            TestFeatureId = string.Empty,
            TestTargetId = Guid.Empty
        }, MapFromUpdateRequest);

        // AITestRun -> TestRunResponseModel
        mapper.Define<AITestRun, TestRunResponseModel>((source, context) =>
        {
            var test = context.HasItems
                && context.Items.TryGetValue("test", out var t)
                ? t as AITest : null;
            // Tests saved before grader IDs were filled in can hold the same ID more than once
            var graderConfigs = test?.Graders.DistinctBy(g => g.Id).ToDictionary(g => g.Id)
                ?? (context.HasItems && context.Items.TryGetValue("graderConfigs", out var cfgs)
                    ? cfgs as Dictionary<Guid, AITestGraderConfig> : null);
            var graderCollection = context.HasItems
                && context.Items.TryGetValue("graderCollection", out var coll)
                ? coll as AITestGraderCollection : null;

            return new TestRunResponseModel
            {
                Id = source.Id,
                TestId = source.TestId,
                TestName = test?.Name,
                TestVersion = source.TestVersion,
                RunNumber = source.RunNumber,
                ProfileId = source.ProfileId,
                ContextIds = source.ContextIds,
                KnowledgeSetIds = source.KnowledgeSetIds,
                ExecutedAt = source.ExecutedAt,
                ExecutedByUserId = source.ExecutedByUserId,
                Status = source.Status.ToString(),
                DurationMs = source.DurationMs,
                TranscriptId = source.TranscriptId,
                IsBaseline = test?.BaselineRunId == source.Id,
                BaselineRunId = test?.BaselineRunId,
                Outcome = source.Outcome != null ? new TestOutcomeResponseModel
                {
                    OutputType = source.Outcome.OutputType.ToString(),
                    OutputValue = source.Outcome.OutputValue,
                    FinishReason = source.Outcome.FinishReason,
                    Usage = source.Outcome.Usage != null ? new TestUsageResponseModel
                    {
                        InputTokens = source.Outcome.Usage.InputTokens,
                        OutputTokens = source.Outcome.Usage.OutputTokens,
                        TotalTokens = source.Outcome.Usage.TotalTokens,
                        CallCount = source.Outcome.Usage.CallCount,
                        UnreportedCallCount = source.Outcome.Usage.UnreportedCallCount,
                        DurationMs = source.Outcome.Usage.DurationMs,
                        FailedCallCount = source.Outcome.Usage.FailedCallCount,
                        Breakdown = source.Outcome.Usage.Breakdown.Select(MapUsageEntry).ToList()
                    } : null
                } : null,
                GraderResults = source.GraderResults.Select(r =>
                {
                    AITestGraderConfig? config = null;
                    graderConfigs?.TryGetValue(r.GraderId, out config);
                    var graderDef = config != null
                        ? graderCollection?.GetById(config.GraderTypeId) : null;

                    return new TestGraderResultResponseModel
                    {
                        GraderId = r.GraderId,
                        GraderName = config?.Name,
                        GraderTypeId = config?.GraderTypeId,
                        GraderType = graderDef?.Type.ToString(),
                        Weight = config?.Weight ?? 1.0,
                        Negate = config?.Negate ?? false,
                        Passed = r.Passed,
                        Score = r.Score,
                        ActualValue = r.ActualValue,
                        ExpectedValue = r.ExpectedValue,
                        FailureMessage = r.FailureMessage,
                        Metadata = r.Metadata,
                        Severity = r.Severity.ToString()
                    };
                }).ToList(),
                Error = source.Error != null ? new TestRunErrorResponseModel
                {
                    Message = source.Error.Message,
                    StackTrace = source.Error.StackTrace
                } : null,
                BatchId = source.BatchId,
                ExecutionId = source.ExecutionId,
                VariationId = source.VariationId,
                VariationName = source.VariationName
            };
        });

        // AITestTranscript -> TestTranscriptResponseModel
        mapper.Define<AITestTranscript, TestTranscriptResponseModel>((source, context) => new TestTranscriptResponseModel
        {
            Id = source.Id,
            Messages = source.Messages,
            ToolCalls = source.ToolCalls,
            Reasoning = source.Reasoning,
            Timing = source.Timing,
            FinalOutput = source.FinalOutput,
        });

        // AITestMetrics -> TestMetricsResponseModel
        mapper.Define<AITestMetrics, TestMetricsResponseModel>((source, context) => new TestMetricsResponseModel
        {
            TestId = source.TestId,
            TotalRuns = source.TotalRuns,
            PassedRuns = source.PassedRuns,
            PassAtK = source.PassAtK,
            PassToTheK = source.PassToTheK,
            RunIds = source.RunIds
        });

        // AITestExecutionResult -> TestExecutionResultResponseModel
        mapper.Define<AITestExecutionResult, TestExecutionResultResponseModel>((source, context) => new TestExecutionResultResponseModel
        {
            TestId = source.TestId,
            ExecutionId = source.ExecutionId,
            BatchId = source.BatchId,
            DefaultMetrics = context.Map<TestMetricsResponseModel>(source.DefaultMetrics)!,
            VariationMetrics = source.VariationMetrics.Select(vm => new TestVariationMetricsResponseModel
            {
                VariationId = vm.VariationId,
                VariationName = vm.VariationName,
                Metrics = context.Map<TestMetricsResponseModel>(vm.Metrics)!
            }).ToList(),
            AggregateMetrics = context.Map<TestMetricsResponseModel>(source.AggregateMetrics)!
        });

        // AITestVariationComparison -> TestVariationComparisonResponseModel
        mapper.Define<AITestVariationComparison, TestVariationComparisonResponseModel>((source, context) => new TestVariationComparisonResponseModel
        {
            SourceVariationName = source.SourceVariationName,
            SourceMetrics = context.Map<TestMetricsResponseModel>(source.SourceMetrics)!,
            ComparisonVariationName = source.ComparisonVariationName,
            ComparisonMetrics = context.Map<TestMetricsResponseModel>(source.ComparisonMetrics)!,
            PassRateDelta = source.PassRateDelta,
            AverageDurationDeltaMs = source.AverageDurationDeltaMs,
            IsRegression = source.IsRegression,
            IsImprovement = source.IsImprovement
        });

        // AITestRunComparison -> TestRunComparisonResponseModel
        mapper.Define<AITestRunComparison, TestRunComparisonResponseModel>((source, context) =>
        {
            var test = context.HasItems
                && context.Items.TryGetValue("test", out var t)
                ? t as AITest : null;
            // Tests saved before grader IDs were filled in can hold the same ID more than once
            var graderConfigs = test?.Graders.DistinctBy(g => g.Id).ToDictionary(g => g.Id)
                ?? (context.HasItems && context.Items.TryGetValue("graderConfigs", out var cfgs)
                    ? cfgs as Dictionary<Guid, AITestGraderConfig> : null);
            var graderCollection = context.HasItems
                && context.Items.TryGetValue("graderCollection", out var coll)
                ? coll as AITestGraderCollection : null;

            TestGraderResultResponseModel? MapGraderResult(AITestGraderResult? r)
            {
                if (r is null) return null;

                AITestGraderConfig? config = null;
                graderConfigs?.TryGetValue(r.GraderId, out config);
                var graderDef = config != null
                    ? graderCollection?.GetById(config.GraderTypeId) : null;

                return new TestGraderResultResponseModel
                {
                    GraderId = r.GraderId,
                    GraderName = config?.Name,
                    GraderTypeId = config?.GraderTypeId,
                    GraderType = graderDef?.Type.ToString(),
                    Weight = config?.Weight ?? 1.0,
                    Negate = config?.Negate ?? false,
                    Passed = r.Passed,
                    Score = r.Score,
                    ActualValue = r.ActualValue,
                    ExpectedValue = r.ExpectedValue,
                    FailureMessage = r.FailureMessage,
                    Metadata = r.Metadata,
                    Severity = r.Severity.ToString()
                };
            }

            return new TestRunComparisonResponseModel
            {
                BaselineRun = context.Map<TestRunResponseModel>(source.BaselineRun)!,
                ComparisonRun = context.Map<TestRunResponseModel>(source.ComparisonRun)!,
                IsRegression = source.IsRegression,
                IsImprovement = source.IsImprovement,
                DurationChangeMs = source.DurationChangeMs,
                GraderComparisons = source.GraderComparisons.Select(gc => new TestGraderComparisonResponseModel
                {
                    GraderId = gc.GraderId,
                    GraderName = gc.GraderName,
                    BaselineResult = MapGraderResult(gc.BaselineResult),
                    ComparisonResult = MapGraderResult(gc.ComparisonResult),
                    Changed = gc.Changed,
                    ScoreChange = gc.ScoreChange
                }).ToList(),
                UsageComparison = source.UsageComparison != null ? new TestUsageComparisonResponseModel
                {
                    InputTokensChange = source.UsageComparison.InputTokensChange,
                    OutputTokensChange = source.UsageComparison.OutputTokensChange,
                    TotalTokensChange = source.UsageComparison.TotalTokensChange,
                    CallCountChange = source.UsageComparison.CallCountChange,
                    FailedCallCountChange = source.UsageComparison.FailedCallCountChange,
                    CallDurationChangeMs = source.UsageComparison.CallDurationChangeMs,
                    HasUnreportedCalls = source.UsageComparison.HasUnreportedCalls,
                    BreakdownChanged = source.UsageComparison.BreakdownChanged,
                    Entries = source.UsageComparison.Entries.Select(e => new TestUsageEntryComparisonResponseModel
                    {
                        Capability = e.Capability.ToString(),
                        ProviderId = e.ProviderId,
                        ModelId = e.ModelId,
                        ProfileId = e.ProfileId,
                        ProfileAlias = e.ProfileAlias,
                        FeatureType = e.FeatureType,
                        FeatureId = e.FeatureId,
                        FeatureAlias = e.FeatureAlias,
                        BaselineEntry = e.BaselineEntry != null ? MapUsageEntry(e.BaselineEntry) : null,
                        ComparisonEntry = e.ComparisonEntry != null ? MapUsageEntry(e.ComparisonEntry) : null,
                        TotalTokensChange = e.TotalTokensChange,
                        CallDurationChangeMs = e.CallDurationChangeMs,
                        FailedCallCountChange = e.FailedCallCountChange
                    }).ToList()
                } : null
            };
        });
    }

    private static TestUsageEntryResponseModel MapUsageEntry(AITestUsageEntry e) => new()
    {
        Capability = e.Capability.ToString(),
        ProviderId = e.ProviderId,
        ModelId = e.ModelId,
        ProfileId = e.ProfileId,
        ProfileAlias = e.ProfileAlias,
        FeatureType = e.FeatureType,
        FeatureId = e.FeatureId,
        FeatureAlias = e.FeatureAlias,
        InputTokens = e.InputTokens,
        OutputTokens = e.OutputTokens,
        TotalTokens = e.TotalTokens,
        CallCount = e.CallCount,
        UnreportedCallCount = e.UnreportedCallCount,
        DurationMs = e.DurationMs,
        FailedCallCount = e.FailedCallCount
    };

    // Umbraco.Code.MapAll -Id -TestFeatureId -IsActive -BaselineRunId -DateCreated -DateModified -Version -CreatedByUserId -ModifiedByUserId
    private static void MapFromUpdateRequest(UpdateTestRequestModel source, AITest target, MapperContext context)
    {
        // Note: Id, TestFeatureId, DateCreated are preserved from the existing entity
        // DateModified and Version will be set by the service/repository
        target.Alias = source.Alias;
        target.Name = source.Name;
        target.Description = source.Description;
        target.TestTargetId = source.TestTargetId;
        target.ProfileId = source.ProfileId;
        target.ContextIds = source.ContextIds?.ToList() ?? [];
        target.KnowledgeSetIds = source.KnowledgeSetIds?.ToList() ?? [];
        target.TestFeatureConfig = source.TestFeatureConfig;
        target.Graders = source.Graders.Select(g => new AITestGraderConfig
        {
            Id = g.Id,
            GraderTypeId = g.GraderTypeId,
            Name = g.Name,
            Description = g.Description,
            Config = g.Config,
            Negate = g.Negate,
            Severity = Enum.Parse<AITestGraderSeverity>(g.Severity, ignoreCase: true),
            Weight = g.Weight
        }).ToList();
        target.Variations = source.Variations?.Select(v => new AITestVariation
        {
            Id = v.Id,
            Name = v.Name,
            Description = v.Description,
            ProfileId = v.ProfileId,
            RunCount = v.RunCount,
            ContextIds = v.ContextIds,
            KnowledgeSetIds = v.KnowledgeSetIds,
            TestFeatureConfig = v.TestFeatureConfig
        }).ToList() ?? [];
        target.RunCount = source.RunCount;
        target.Tags = source.Tags.ToList();
    }

    // Umbraco.Code.MapAll
    private static void MapTestFeature(IAITestFeature source, TestFeatureResponseModel target, MapperContext context)
    {
        target.Id = source.Id;
        target.Name = source.Name;
        target.Description = source.Description;
        target.Category = source.Category;
        target.TestFeatureConfigSchema = source.ConfigType is not null
            ? context.Map<EditableModelSchemaModel>(source.GetConfigSchema())
            : null;
    }

    // Umbraco.Code.MapAll
    private static void MapTestGrader(IAITestGrader source, TestGraderResponseModel target, MapperContext context)
    {
        target.Id = source.Id;
        target.Name = source.Name;
        target.Description = source.Description;
        target.Type = source.Type.ToString();
        target.ConfigSchema = source.ConfigType is not null
            ? context.Map<EditableModelSchemaModel>(source.GetConfigSchema())
            : null;
    }
}
