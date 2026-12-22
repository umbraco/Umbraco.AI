using System.Text.Json;

using Umbraco.AI.Core.Tests;
using Umbraco.AI.Core.Versioning;
using Umbraco.Cms.Core.Events;

namespace Umbraco.AI.Tests.Unit.Services;

public class AITestChildIdValidationTests
{
    private readonly Mock<IAITestRepository> _repositoryMock = new();
    private readonly Mock<IAIEntityVersionService> _versionServiceMock = new();
    private readonly Mock<IEventAggregator> _eventAggregatorMock = new();

    private AITestService CreateService()
        => new(
            _repositoryMock.Object,
            _versionServiceMock.Object,
            new Mock<IAITestRunner>().Object,
            _eventAggregatorMock.Object);

    private void SetupSave()
        => _repositoryMock
            .Setup(x => x.SaveAsync(It.IsAny<AITest>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AITest t, Guid? _, CancellationToken _) => t);

    private static AITest CreateTest(
        IReadOnlyList<AITestGraderConfig> graders,
        IReadOnlyList<AITestVariation>? variations = null)
        => new()
        {
            Alias = "child-ids",
            Name = "Child Ids",
            TestFeatureId = "prompt",
            TestTargetId = Guid.NewGuid(),
            TestFeatureConfig = JsonDocument.Parse("{}").RootElement,
            Graders = graders,
            Variations = variations ?? [],
        };

    private static AITestGraderConfig Grader(Guid id) => new(id) { GraderTypeId = "exact-match", Name = "Grader" };

    private static AITestVariation Variation(Guid id) => new(id) { Name = "Variation" };

    [Fact]
    public async Task SaveTestAsync_WithDuplicateGraderIds_ThrowsNamingTheId()
    {
        // Arrange
        var id = Guid.NewGuid();
        var test = CreateTest([Grader(id), Grader(Guid.NewGuid()), Grader(id)]);
        SetupSave();

        // Act
        var exception = await Should.ThrowAsync<InvalidOperationException>(() => CreateService().SaveTestAsync(test));

        // Assert
        exception.Message.ShouldBe($"Grader ID '{id}' is used by more than one grader.");
    }

    [Fact]
    public async Task SaveTestAsync_WithDuplicateVariationIds_ThrowsNamingTheId()
    {
        // Arrange
        var id = Guid.NewGuid();
        var test = CreateTest([Grader(Guid.NewGuid())], [Variation(id), Variation(id)]);
        SetupSave();

        // Act
        var exception = await Should.ThrowAsync<InvalidOperationException>(() => CreateService().SaveTestAsync(test));

        // Assert
        exception.Message.ShouldBe($"Variation ID '{id}' is used by more than one variation.");
    }

    [Fact]
    public async Task SaveTestAsync_WithDuplicateChildIds_DoesNotSave()
    {
        // Arrange
        var id = Guid.NewGuid();
        var test = CreateTest([Grader(id), Grader(id)]);
        SetupSave();

        // Act
        await Should.ThrowAsync<InvalidOperationException>(() => CreateService().SaveTestAsync(test));

        // Assert
        _repositoryMock.Verify(
            x => x.SaveAsync(It.IsAny<AITest>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task SaveTestAsync_WithDistinctChildIds_Saves()
    {
        // Arrange
        var test = CreateTest(
            [Grader(Guid.NewGuid()), Grader(Guid.NewGuid())],
            [Variation(Guid.NewGuid()), Variation(Guid.NewGuid())]);
        SetupSave();

        // Act
        var result = await CreateService().SaveTestAsync(test);

        // Assert
        result.ShouldBeSameAs(test);
        _repositoryMock.Verify(
            x => x.SaveAsync(test, It.IsAny<Guid?>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task SaveTestAsync_WithSeveralEmptyChildIds_Saves()
    {
        // Arrange - empty IDs are filled in before the uniqueness check
        var test = CreateTest(
            [Grader(Guid.Empty), Grader(Guid.Empty)],
            [Variation(Guid.Empty), Variation(Guid.Empty)]);
        SetupSave();

        // Act
        var result = await CreateService().SaveTestAsync(test);

        // Assert
        result.Graders.Select(g => g.Id).Distinct().Count().ShouldBe(2);
        result.Variations.Select(v => v.Id).Distinct().Count().ShouldBe(2);
    }

    [Fact]
    public async Task RollbackTestAsync_ToSnapshotWithDuplicateGraderIds_ThrowsAndDoesNotSave()
    {
        // Arrange
        var testId = Guid.NewGuid();
        var duplicateId = Guid.NewGuid();
        var current = CreateTest([Grader(Guid.NewGuid())]);
        var snapshot = CreateTest([Grader(duplicateId), Grader(duplicateId)]);
        _repositoryMock
            .Setup(x => x.GetByIdAsync(testId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(current);
        _versionServiceMock
            .Setup(x => x.GetVersionSnapshotAsync<AITest>(testId, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(snapshot);
        SetupSave();

        // Act
        var exception = await Should.ThrowAsync<InvalidOperationException>(
            () => CreateService().RollbackTestAsync(testId, 1));

        // Assert
        exception.Message.ShouldBe($"Grader ID '{duplicateId}' is used by more than one grader.");
        _repositoryMock.Verify(
            x => x.SaveAsync(It.IsAny<AITest>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _versionServiceMock.Verify(
            x => x.SaveVersionAsync(It.IsAny<AITest>(), It.IsAny<Guid?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _eventAggregatorMock.Invocations.ShouldBeEmpty();
    }

    [Fact]
    public void FindDuplicate_WithDuplicateGraderAndVariation_ReportsTheGraderFirst()
    {
        var graderId = Guid.NewGuid();
        var variationId = Guid.NewGuid();
        var test = CreateTest([Grader(graderId), Grader(graderId)], [Variation(variationId), Variation(variationId)]);

        var duplicate = AITestChildIdValidator.FindDuplicate(test);

        duplicate.ShouldNotBeNull();
        duplicate.Kind.ShouldBe(AITestChildKind.Grader);
        duplicate.Id.ShouldBe(graderId);
    }

    [Fact]
    public void FindDuplicate_WithSeveralEmptyIds_ReturnsNull()
    {
        var test = CreateTest(
            [Grader(Guid.Empty), Grader(Guid.Empty)],
            [Variation(Guid.Empty), Variation(Guid.Empty)]);

        AITestChildIdValidator.FindDuplicate(test).ShouldBeNull();
    }

    [Fact]
    public void FindDuplicate_WithUniqueIds_ReturnsNull()
    {
        var test = CreateTest([Grader(Guid.NewGuid())], [Variation(Guid.NewGuid())]);

        AITestChildIdValidator.FindDuplicate(test).ShouldBeNull();
    }
}
