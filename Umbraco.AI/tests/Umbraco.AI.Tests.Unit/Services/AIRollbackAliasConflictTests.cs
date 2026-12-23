using System.Text.Json;

using Microsoft.Extensions.Options;

using Umbraco.AI.Core.Connections;
using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.EditableModels;
using Umbraco.AI.Core.Guardrails;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.Providers;
using Umbraco.AI.Core.Settings;
using Umbraco.AI.Core.Tests;
using Umbraco.AI.Core.Versioning;
using Umbraco.AI.Tests.Common.Builders;
using Umbraco.Cms.Core.Events;

namespace Umbraco.AI.Tests.Unit.Services;

/// <summary>
/// A rollback restores the alias of the target version. When another entity has taken that alias since,
/// the service refuses the rollback before it publishes, versions or saves anything.
/// </summary>
public class AIRollbackAliasConflictTests
{
    private const string OldAlias = "old-alias";
    private const string CurrentAlias = "current-alias";

    private readonly Guid _entityId = Guid.NewGuid();
    private readonly Mock<IAIEntityVersionService> _versionServiceMock = new();
    private readonly Mock<IEventAggregator> _eventAggregatorMock = new();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RollbackConnectionAsync_ChecksWhoHoldsTheAlias(bool heldByAnother)
    {
        var repository = new Mock<IAIConnectionRepository>();
        repository.Setup(x => x.GetAsync(_entityId, It.IsAny<CancellationToken>())).ReturnsAsync(Build(_entityId, CurrentAlias));
        repository.Setup(x => x.GetByAliasAsync(OldAlias, It.IsAny<CancellationToken>())).ReturnsAsync(Build(HolderId(heldByAnother), OldAlias));
        repository
            .Setup(x => x.SaveAsync(It.IsAny<AIConnection>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AIConnection c, Guid? _, CancellationToken _) => c);
        SetupSnapshot(Build(_entityId, OldAlias));
        var service = new AIConnectionService(
            repository.Object,
            new AIProviderCollection(() => []),
            new Mock<IAIEditableModelResolver>().Object,
            _versionServiceMock.Object,
            _eventAggregatorMock.Object,
            new Mock<IAIExperimentalFeatures>().Object);

        await AssertRollbackAsync(
            heldByAnother,
            async () => (await service.RollbackConnectionAsync(_entityId, 1)).Alias,
            $"A connection with alias '{OldAlias}' already exists.");

        repository.Verify(
            x => x.SaveAsync(It.IsAny<AIConnection>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()),
            Times.Exactly(heldByAnother ? 0 : 1));

        static AIConnection Build(Guid id, string alias) => new AIConnectionBuilder().WithId(id).WithAlias(alias).Build();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RollbackProfileAsync_ChecksWhoHoldsTheAlias(bool heldByAnother)
    {
        var repository = new Mock<IAIProfileRepository>();
        repository.Setup(x => x.GetByIdAsync(_entityId, It.IsAny<CancellationToken>())).ReturnsAsync(Build(_entityId, CurrentAlias));
        repository.Setup(x => x.GetByAliasAsync(OldAlias, It.IsAny<CancellationToken>())).ReturnsAsync(Build(HolderId(heldByAnother), OldAlias));
        repository
            .Setup(x => x.SaveAsync(It.IsAny<AIProfile>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AIProfile p, Guid? _, CancellationToken _) => p);
        SetupSnapshot(Build(_entityId, OldAlias));
        var service = new AIProfileService(
            repository.Object,
            new Mock<IAISettingsService>().Object,
            Options.Create(new AIOptions()),
            _versionServiceMock.Object,
            _eventAggregatorMock.Object,
            new Mock<IAIExperimentalFeatures>().Object);

        await AssertRollbackAsync(
            heldByAnother,
            async () => (await service.RollbackProfileAsync(_entityId, 1)).Alias,
            $"A profile with alias '{OldAlias}' already exists.");

        repository.Verify(
            x => x.SaveAsync(It.IsAny<AIProfile>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()),
            Times.Exactly(heldByAnother ? 0 : 1));

        static AIProfile Build(Guid id, string alias) => new AIProfileBuilder().WithId(id).WithAlias(alias).Build();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RollbackContextAsync_ChecksWhoHoldsTheAlias(bool heldByAnother)
    {
        var repository = new Mock<IAIContextRepository>();
        repository.Setup(x => x.GetByIdAsync(_entityId, It.IsAny<CancellationToken>())).ReturnsAsync(Build(_entityId, CurrentAlias));
        repository.Setup(x => x.GetByAliasAsync(OldAlias, It.IsAny<CancellationToken>())).ReturnsAsync(Build(HolderId(heldByAnother), OldAlias));
        repository
            .Setup(x => x.SaveAsync(It.IsAny<AIContext>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AIContext c, Guid? _, CancellationToken _) => c);
        SetupSnapshot(Build(_entityId, OldAlias));
        var service = new AIContextService(repository.Object, _versionServiceMock.Object, _eventAggregatorMock.Object);

        await AssertRollbackAsync(
            heldByAnother,
            async () => (await service.RollbackContextAsync(_entityId, 1)).Alias,
            $"A context with alias '{OldAlias}' already exists.");

        repository.Verify(
            x => x.SaveAsync(It.IsAny<AIContext>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()),
            Times.Exactly(heldByAnother ? 0 : 1));

        static AIContext Build(Guid id, string alias) => new AIContextBuilder().WithId(id).WithAlias(alias).Build();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RollbackGuardrailAsync_ChecksWhoHoldsTheAlias(bool heldByAnother)
    {
        var repository = new Mock<IAIGuardrailRepository>();
        repository.Setup(x => x.GetByIdAsync(_entityId, It.IsAny<CancellationToken>())).ReturnsAsync(Build(_entityId, CurrentAlias));
        repository.Setup(x => x.GetByAliasAsync(OldAlias, It.IsAny<CancellationToken>())).ReturnsAsync(Build(HolderId(heldByAnother), OldAlias));
        repository
            .Setup(x => x.SaveAsync(It.IsAny<AIGuardrail>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AIGuardrail g, Guid? _, CancellationToken _) => g);
        SetupSnapshot(Build(_entityId, OldAlias));
        var service = new AIGuardrailService(repository.Object, _versionServiceMock.Object, _eventAggregatorMock.Object);

        await AssertRollbackAsync(
            heldByAnother,
            async () => (await service.RollbackGuardrailAsync(_entityId, 1)).Alias,
            $"A guardrail with alias '{OldAlias}' already exists.");

        repository.Verify(
            x => x.SaveAsync(It.IsAny<AIGuardrail>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()),
            Times.Exactly(heldByAnother ? 0 : 1));

        static AIGuardrail Build(Guid id, string alias) => new AIGuardrailBuilder().WithId(id).WithAlias(alias).Build();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RollbackTestAsync_ChecksWhoHoldsTheAlias(bool heldByAnother)
    {
        var repository = new Mock<IAITestRepository>();
        repository.Setup(x => x.GetByIdAsync(_entityId, It.IsAny<CancellationToken>())).ReturnsAsync(Build(_entityId, CurrentAlias));
        repository.Setup(x => x.GetByAliasAsync(OldAlias, It.IsAny<CancellationToken>())).ReturnsAsync(Build(HolderId(heldByAnother), OldAlias));
        repository
            .Setup(x => x.SaveAsync(It.IsAny<AITest>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AITest t, Guid? _, CancellationToken _) => t);
        SetupSnapshot(Build(_entityId, OldAlias));
        var service = new AITestService(
            repository.Object,
            _versionServiceMock.Object,
            new Mock<IAITestRunner>().Object,
            _eventAggregatorMock.Object);

        await AssertRollbackAsync(
            heldByAnother,
            async () => (await service.RollbackTestAsync(_entityId, 1)).Alias,
            $"A test with alias '{OldAlias}' already exists.");

        repository.Verify(
            x => x.SaveAsync(It.IsAny<AITest>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()),
            Times.Exactly(heldByAnother ? 0 : 1));

        static AITest Build(Guid id, string alias) => new()
        {
            Id = id,
            Alias = alias,
            Name = "Test",
            TestFeatureId = "prompt",
            TestTargetId = Guid.NewGuid(),
            TestFeatureConfig = JsonDocument.Parse("{}").RootElement,
        };
    }

    private Guid HolderId(bool heldByAnother) => heldByAnother ? Guid.NewGuid() : _entityId;

    private void SetupSnapshot<TEntity>(TEntity snapshot)
        where TEntity : class, IAIVersionableEntity
        => _versionServiceMock
            .Setup(x => x.GetVersionSnapshotAsync<TEntity>(_entityId, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(snapshot);

    private async Task AssertRollbackAsync(bool refused, Func<Task<string>> rollback, string refusal)
    {
        if (!refused)
        {
            (await rollback()).ShouldBe(OldAlias);
            return;
        }

        var exception = await Should.ThrowAsync<InvalidOperationException>(rollback);

        exception.Message.ShouldBe(refusal);
        _versionServiceMock.Invocations.ShouldNotContain(i => i.Method.Name == nameof(IAIEntityVersionService.SaveVersionAsync));
        _eventAggregatorMock.Invocations.ShouldBeEmpty();
    }
}
