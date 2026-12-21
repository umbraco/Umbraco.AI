using System.Text.Json;

using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Shouldly;

using Umbraco.AI.Core.Tests;
using Umbraco.AI.Web.Api.Management.Test;
using Umbraco.AI.Web.Api.Management.Test.Controllers;
using Umbraco.AI.Web.Api.Management.Test.Mapping;
using Umbraco.AI.Web.Api.Management.Test.Models;
using Umbraco.Cms.Core.Mapping;

using Xunit;

namespace Umbraco.AI.Tests.Unit.Api.Management.Test;

// Saving a test with two graders or variations sharing an ID must be a 400 naming the ID, not a
// 500 from the service. Drives the real controllers through the real mapper.
public class TestDuplicateChildIdControllersTests
{
    private const string FeatureId = "prompt";
    private static readonly Guid DuplicateId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private readonly Mock<IAITestService> _service = new();
    private readonly AITestFeatureCollection _features;
    private readonly IUmbracoMapper _mapper = new UmbracoMapper(
        new MapDefinitionCollection(() => new IMapDefinition[] { new TestMapDefinition() }),
        global::Umbraco.AI.Tests.Common.TestCoreScopeProvider.Create(),
        NullLogger<UmbracoMapper>.Instance);

    public TestDuplicateChildIdControllersTests()
    {
        var feature = new Mock<IAITestFeature>();
        feature.SetupGet(f => f.Id).Returns(FeatureId);
        _features = new AITestFeatureCollection(() => [feature.Object]);
    }

    private static TestGraderModel Grader(Guid id) => new() { Id = id, GraderTypeId = "exact-match", Name = "Grader" };

    private static TestVariationModel Variation(Guid id) => new() { Id = id, Name = "Variation" };

    private static CreateTestRequestModel CreateRequest(
        IReadOnlyList<TestGraderModel> graders,
        IReadOnlyList<TestVariationModel>? variations = null) => new()
        {
            Alias = "my-test",
            Name = "My test",
            TestFeatureId = FeatureId,
            TestTargetId = Guid.NewGuid(),
            TestFeatureConfig = JsonDocument.Parse("{}").RootElement,
            Graders = graders,
            Variations = variations,
        };

    private static UpdateTestRequestModel UpdateRequest(
        IReadOnlyList<TestGraderModel> graders,
        IReadOnlyList<TestVariationModel>? variations = null) => new()
        {
            Alias = "my-test",
            Name = "My test",
            TestTargetId = Guid.NewGuid(),
            TestFeatureConfig = JsonDocument.Parse("{}").RootElement,
            Graders = graders,
            Variations = variations,
        };

    private static AITest ExistingTest() => new()
    {
        Alias = "my-test",
        Name = "My test",
        TestFeatureId = FeatureId,
        TestTargetId = Guid.NewGuid(),
        TestFeatureConfig = JsonDocument.Parse("{}").RootElement,
    };

    private CreateTestController CreateController() => new(_service.Object, _features, _mapper);

    private UpdateTestController UpdateController(AITest existing)
    {
        _service.Setup(s => s.GetTestAsync(existing.Id, It.IsAny<CancellationToken>())).ReturnsAsync(existing);
        return new UpdateTestController(_service.Object, _features, _mapper);
    }

    private static ProblemDetails ProblemOf(IActionResult result)
    {
        var bad = result.ShouldBeOfType<BadRequestObjectResult>();
        return bad.Value.ShouldBeOfType<ProblemDetails>();
    }

    [Fact]
    public async Task Create_WithDuplicateGraderIds_Returns400NamingTheId()
    {
        var result = await CreateController().CreateTest(CreateRequest([Grader(DuplicateId), Grader(DuplicateId)]));

        var problem = ProblemOf(result);
        problem.Detail.ShouldContain(DuplicateId.ToString());
        problem.Detail.ShouldContain("Grader");
    }

    [Fact]
    public async Task Create_WithDuplicateVariationIds_Returns400NamingTheId()
    {
        var result = await CreateController().CreateTest(
            CreateRequest([], [Variation(DuplicateId), Variation(DuplicateId)]));

        var problem = ProblemOf(result);
        problem.Detail.ShouldContain(DuplicateId.ToString());
        problem.Detail.ShouldContain("Variation");
    }

    [Fact]
    public async Task Create_WithDuplicateIds_DoesNotSave()
    {
        await CreateController().CreateTest(CreateRequest([Grader(DuplicateId), Grader(DuplicateId)]));

        _service.Verify(s => s.SaveTestAsync(It.IsAny<AITest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Create_WithSeveralEmptyGraderIds_Saves()
    {
        _service.Setup(s => s.SaveTestAsync(It.IsAny<AITest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AITest t, CancellationToken _) => t);

        var result = await CreateController().CreateTest(CreateRequest([Grader(Guid.Empty), Grader(Guid.Empty)]));

        result.ShouldBeOfType<CreatedAtActionResult>();
    }

    [Fact]
    public async Task Update_WithDuplicateGraderIds_Returns400NamingTheId()
    {
        var existing = ExistingTest();

        var result = await UpdateController(existing)
            .UpdateTest(existing.Id.ToString(), UpdateRequest([Grader(DuplicateId), Grader(DuplicateId)]));

        var problem = ProblemOf(result);
        problem.Detail.ShouldContain(DuplicateId.ToString());
        problem.Detail.ShouldContain("Grader");
    }

    [Fact]
    public async Task Update_WithDuplicateVariationIds_Returns400NamingTheId()
    {
        var existing = ExistingTest();

        var result = await UpdateController(existing)
            .UpdateTest(existing.Id.ToString(), UpdateRequest([], [Variation(DuplicateId), Variation(DuplicateId)]));

        var problem = ProblemOf(result);
        problem.Detail.ShouldContain(DuplicateId.ToString());
        problem.Detail.ShouldContain("Variation");
    }

    private sealed class StatusProbeController : TestControllerBase
    {
        public IActionResult Map(TestOperationStatus status) => TestOperationStatusResult(status);
    }

    [Theory]
    [InlineData(TestOperationStatus.DuplicateGraderId, "Duplicate grader ID")]
    [InlineData(TestOperationStatus.DuplicateVariationId, "Duplicate variation ID")]
    public void TestOperationStatusResult_ForDuplicateChildId_Returns400(TestOperationStatus status, string title)
    {
        var result = new StatusProbeController().Map(status);

        ProblemOf(result).Title.ShouldBe(title);
    }

    [Fact]
    public async Task Update_WithDuplicateIds_DoesNotSave()
    {
        var existing = ExistingTest();

        await UpdateController(existing)
            .UpdateTest(existing.Id.ToString(), UpdateRequest([Grader(DuplicateId), Grader(DuplicateId)]));

        _service.Verify(s => s.SaveTestAsync(It.IsAny<AITest>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
