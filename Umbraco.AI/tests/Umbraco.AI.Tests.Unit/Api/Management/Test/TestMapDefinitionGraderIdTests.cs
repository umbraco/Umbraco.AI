using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;
using Umbraco.AI.Core.Tests;
using Umbraco.AI.Web.Api.Management.Test.Mapping;
using Umbraco.AI.Web.Api.Management.Test.Models;
using Umbraco.AI.Web.Api.Management.TestRun.Models;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Scoping;
using Xunit;

namespace Umbraco.AI.Tests.Unit.Api.Management.Test;

// Tests saved before grader IDs were filled in on save can hold several graders with the same
// (empty) ID. Opening or comparing their runs must still work.
public class TestMapDefinitionGraderIdTests
{
    private readonly UmbracoMapper _mapper = new(
        new MapDefinitionCollection(() => new IMapDefinition[] { new TestMapDefinition() }),
        Mock.Of<ICoreScopeProvider>(),
        NullLogger<UmbracoMapper>.Instance);

    private static AITest TestWithDuplicateGraderIds() => new()
    {
        Alias = "duplicate-grader-ids",
        Name = "Duplicate grader ids",
        TestFeatureId = "prompt",
        TestTargetId = Guid.NewGuid(),
        TestFeatureConfig = JsonDocument.Parse("{}").RootElement,
        Graders =
        [
            new AITestGraderConfig(Guid.Empty) { GraderTypeId = "exact-match", Name = "First" },
            new AITestGraderConfig(Guid.Empty) { GraderTypeId = "contains", Name = "Second" },
        ],
    };

    private static AITestRun RunOf(AITest test) => new()
    {
        TestId = test.Id,
        GraderResults =
        [
            new AITestGraderResult { GraderId = Guid.Empty, Passed = true, Score = 1 },
            new AITestGraderResult { GraderId = Guid.Empty, Passed = false, Score = 0 },
        ],
    };

    [Fact]
    public void MappingARun_WhenTheTestHasDuplicateGraderIds_ReturnsEveryGraderResult()
    {
        var test = TestWithDuplicateGraderIds();

        var response = _mapper.Map<TestRunResponseModel>(RunOf(test), ctx => ctx.Items["test"] = test)!;

        response.GraderResults.Count.ShouldBe(2);
    }

    [Fact]
    public void MappingAComparison_WhenTheTestHasDuplicateGraderIds_ReturnsTheComparison()
    {
        var test = TestWithDuplicateGraderIds();
        var baseline = RunOf(test);
        var comparison = RunOf(test);
        var source = new AITestRunComparison
        {
            BaselineRun = baseline,
            ComparisonRun = comparison,
            GraderComparisons =
            [
                new AITestGraderComparison
                {
                    GraderId = Guid.Empty,
                    GraderName = "First",
                    BaselineResult = baseline.GraderResults[0],
                    ComparisonResult = comparison.GraderResults[0],
                },
            ],
        };

        var response = _mapper.Map<TestRunComparisonResponseModel>(source, ctx => ctx.Items["test"] = test)!;

        response.GraderComparisons.Count.ShouldBe(1);
    }
}
