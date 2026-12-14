using System.Text.Json;
using Umbraco.AI.Core.EditableModels;
using Umbraco.AI.Core.Tests;

namespace Umbraco.AI.Tests.Unit.Tests;

/// <summary>
/// Verifies <see cref="AITestRunner"/> preserves the null-vs-empty distinction when flowing stored
/// test <see cref="AITest.ContextIds"/> into the feature's <c>contextIdsOverride</c> slot.
/// Regression test: an empty stored list used to reach the resolvers as "replace profile contexts
/// with nothing" and suppress them, so a test with only a profile override lost the override
/// profile's contexts.
/// </summary>
public class AITestRunnerTests
{
    private readonly Mock<IAITestRunRepository> _runRepositoryMock = new();
    private readonly Mock<IAITestTranscriptRepository> _transcriptRepositoryMock = new();
    private readonly List<AITestRun> _savedRuns = [];

    public AITestRunnerTests()
    {
        _runRepositoryMock
            .Setup(r => r.SaveAsync(It.IsAny<AITestRun>(), It.IsAny<CancellationToken>()))
            .Callback<AITestRun, CancellationToken>((run, _) => _savedRuns.Add(run))
            .ReturnsAsync((AITestRun run, CancellationToken _) => run);
    }

    private AITestRunner CreateRunner(IAITestFeature feature)
    {
        var features = new AITestFeatureCollection(() => [feature]);
        var graders = new AITestGraderCollection(() => []);
        return new AITestRunner(
            _runRepositoryMock.Object,
            _transcriptRepositoryMock.Object,
            features,
            graders);
    }

    private static AITest BuildTest(IReadOnlyList<Guid> contextIds, params AITestVariation[] variations) => new()
    {
        Id = Guid.NewGuid(),
        Alias = "t",
        Name = "t",
        TestFeatureId = "recording",
        TestTargetId = Guid.NewGuid(),
        ContextIds = contextIds,
        Variations = variations,
        RunCount = 1,
    };

    [Fact]
    public async Task ExecuteTestAsync_NoOverrideAndEmptyStoredContexts_PassesNullToFeature()
    {
        var feature = new RecordingTestFeature();
        var runner = CreateRunner(feature);

        await runner.ExecuteTestAsync(BuildTest([]), AITestRunOverrides.None);

        feature.ReceivedContextIdsOverride.ShouldBeNull();
    }

    [Fact]
    public async Task ExecuteTestAsync_NoOverrideAndPopulatedStoredContexts_PassesStoredListToFeature()
    {
        var stored = Guid.NewGuid();
        var feature = new RecordingTestFeature();
        var runner = CreateRunner(feature);

        await runner.ExecuteTestAsync(BuildTest([stored]), AITestRunOverrides.None);

        feature.ReceivedContextIdsOverride.ShouldNotBeNull();
        feature.ReceivedContextIdsOverride!.ShouldBe([stored]);
    }

    [Fact]
    public async Task ExecuteTestAsync_CallerOverridePresent_PassesCallerListToFeatureEvenIfEmpty()
    {
        // An explicit empty caller override means "explicit zero contexts" (mirrors builder SetContexts([])),
        // and should reach the feature so the resolvers receive the override signal.
        var feature = new RecordingTestFeature();
        var runner = CreateRunner(feature);

        await runner.ExecuteTestAsync(BuildTest([Guid.NewGuid()]), new AITestRunOverrides { ContextIds = [] });

        feature.ReceivedContextIdsOverride.ShouldNotBeNull();
        feature.ReceivedContextIdsOverride!.ShouldBeEmpty();
    }

    [Fact]
    public async Task ExecuteTestAsync_VariationWithNoContextIds_FallsBackToNullWhenTestStoredEmpty()
    {
        var feature = new RecordingTestFeature();
        var runner = CreateRunner(feature);

        var variation = new AITestVariation { Id = Guid.NewGuid(), Name = "v", ContextIds = null };
        await runner.ExecuteTestAsync(BuildTest([], variation), AITestRunOverrides.None);

        // Two runs captured: default + variation, both should have null (no override)
        feature.AllReceivedContextIdsOverrides.Count.ShouldBe(2);
        feature.AllReceivedContextIdsOverrides.ShouldAllBe(x => x == null);
    }

    [Fact]
    public async Task ExecuteTestAsync_VariationWithExplicitEmptyContextIds_PassesEmptyOverride()
    {
        var feature = new RecordingTestFeature();
        var runner = CreateRunner(feature);

        var variation = new AITestVariation { Id = Guid.NewGuid(), Name = "v", ContextIds = [] };
        await runner.ExecuteTestAsync(BuildTest([Guid.NewGuid()], variation), AITestRunOverrides.None);

        // Default run uses test's stored list; variation run uses the explicit [] override.
        feature.AllReceivedContextIdsOverrides.Count.ShouldBe(2);
        feature.AllReceivedContextIdsOverrides[1].ShouldNotBeNull();
        feature.AllReceivedContextIdsOverrides[1]!.ShouldBeEmpty();
    }

    [Fact]
    public async Task ExecuteTestAsync_NoKnowledgeSetOverrideAndEmptyStoredList_PassesNullToFeature()
    {
        var feature = new OverridesRecordingFeature();
        var runner = CreateRunner(feature);

        await runner.ExecuteTestAsync(BuildTest([]), AITestRunOverrides.None);

        feature.Received.ShouldHaveSingleItem().KnowledgeSetIds.ShouldBeNull();
        _savedRuns.ShouldHaveSingleItem().KnowledgeSetIds.ShouldBeEmpty();
    }

    [Fact]
    public async Task ExecuteTestAsync_StoredKnowledgeSets_PassedToFeatureAndRecordedOnRun()
    {
        var feature = new OverridesRecordingFeature();
        var runner = CreateRunner(feature);
        var test = BuildTest([]);
        test.KnowledgeSetIds = ["engage"];

        await runner.ExecuteTestAsync(test, AITestRunOverrides.None);

        feature.Received.ShouldHaveSingleItem().KnowledgeSetIds.ShouldBe(["engage"]);
        _savedRuns.ShouldHaveSingleItem().KnowledgeSetIds.ShouldBe(["engage"]);
    }

    [Fact]
    public async Task ExecuteTestAsync_CallerKnowledgeSetOverride_ReplacesStoredListForDefaultRunOnly()
    {
        var feature = new OverridesRecordingFeature();
        var runner = CreateRunner(feature);
        var variation = new AITestVariation { Id = Guid.NewGuid(), Name = "v" };
        var test = BuildTest([], variation);
        test.KnowledgeSetIds = ["engage"];

        await runner.ExecuteTestAsync(test, new AITestRunOverrides { KnowledgeSetIds = ["commerce"] });

        feature.Received.Count.ShouldBe(2);
        feature.Received[0].KnowledgeSetIds.ShouldBe(["commerce"]);
        feature.Received[1].KnowledgeSetIds.ShouldBe(["engage"]);
    }

    [Fact]
    public async Task ExecuteTestAsync_VariationKnowledgeSets_OverrideOrInheritTheTestList()
    {
        var feature = new OverridesRecordingFeature();
        var runner = CreateRunner(feature);
        var inherit = new AITestVariation { Id = Guid.NewGuid(), Name = "inherit", KnowledgeSetIds = null };
        var none = new AITestVariation { Id = Guid.NewGuid(), Name = "none", KnowledgeSetIds = [] };
        var other = new AITestVariation { Id = Guid.NewGuid(), Name = "other", KnowledgeSetIds = ["commerce"] };
        var test = BuildTest([], inherit, none, other);
        test.KnowledgeSetIds = ["engage"];

        await runner.ExecuteTestAsync(test, AITestRunOverrides.None);

        feature.Received.Select(o => o.KnowledgeSetIds).ShouldBe(
            [["engage"], ["engage"], [], ["commerce"]]);
    }

    [Fact]
    public async Task ExecuteTestAsync_GuardrailOverride_ReachesEveryRun()
    {
        var feature = new OverridesRecordingFeature();
        var runner = CreateRunner(feature);
        var guardrail = Guid.NewGuid();

        await runner.ExecuteTestAsync(
            BuildTest([], new AITestVariation { Id = Guid.NewGuid(), Name = "v" }),
            new AITestRunOverrides { GuardrailIds = [guardrail] });

        feature.Received.Count.ShouldBe(2);
        feature.Received.ShouldAllBe(o => o.GuardrailIds!.Single() == guardrail);
    }

    [Fact]
    [Obsolete("Exercises the obsolete overload.")]
    public async Task ExecuteTestAsync_ObsoleteOverload_ProxiesItsParameters()
    {
        var feature = new OverridesRecordingFeature();
        var runner = CreateRunner(feature);
        var profile = Guid.NewGuid();
        var context = Guid.NewGuid();
        var guardrail = Guid.NewGuid();

        await runner.ExecuteTestAsync(BuildTest([]), profile, [context], [guardrail]);

        var received = feature.Received.ShouldHaveSingleItem();
        received.ProfileId.ShouldBe(profile);
        received.ContextIds.ShouldBe([context]);
        received.GuardrailIds.ShouldBe([guardrail]);
        received.KnowledgeSetIds.ShouldBeNull();
    }

    [Fact]
    public async Task ExecuteAsync_DefaultInterfaceMethod_ForwardsToTheObsoleteOverload()
    {
        IAITestFeature feature = new RecordingTestFeature();
        var context = Guid.NewGuid();

        await feature.ExecuteAsync(
            BuildTest([]),
            1,
            new AITestRunOverrides { ContextIds = [context], KnowledgeSetIds = ["engage"] },
            CancellationToken.None);

        ((RecordingTestFeature)feature).ReceivedContextIdsOverride.ShouldBe([context]);
    }

    private sealed class RecordingTestFeature : IAITestFeature
    {
        public string Id => "recording";
        public string Name => "Recording";
        public string Description => "Captures the overrides it received for assertions";
        public string Category => "test";
        public Type? ConfigType => null;
        public AIEditableModelSchema? GetConfigSchema() => null;
        public string ExtractOutputValue(AITestTranscript transcript) => string.Empty;

        public List<IReadOnlyList<Guid>?> AllReceivedContextIdsOverrides { get; } = [];
        public IReadOnlyList<Guid>? ReceivedContextIdsOverride => AllReceivedContextIdsOverrides.Count > 0
            ? AllReceivedContextIdsOverrides[0]
            : null;

        public Task<AITestTranscript> ExecuteAsync(
            AITest test,
            int runNumber,
            Guid? profileIdOverride,
            IEnumerable<Guid>? contextIdsOverride,
            IEnumerable<Guid>? guardrailIdsOverride,
            CancellationToken cancellationToken)
        {
            AllReceivedContextIdsOverrides.Add(contextIdsOverride?.ToList());
            return Task.FromResult(new AITestTranscript
            {
                RunId = Guid.Empty,
                FinalOutput = JsonDocument.Parse("{}").RootElement,
            });
        }
    }

    /// <summary>
    /// A feature written against the new overload; records every <see cref="AITestRunOverrides"/> it receives.
    /// </summary>
    private sealed class OverridesRecordingFeature : IAITestFeature
    {
        public string Id => "recording";
        public string Name => "Recording";
        public string Description => "Captures the overrides it received for assertions";
        public string Category => "test";
        public Type? ConfigType => null;
        public AIEditableModelSchema? GetConfigSchema() => null;
        public string ExtractOutputValue(AITestTranscript transcript) => string.Empty;

        public List<AITestRunOverrides> Received { get; } = [];

        public Task<AITestTranscript> ExecuteAsync(
            AITest test,
            int runNumber,
            Guid? profileIdOverride,
            IEnumerable<Guid>? contextIdsOverride,
            IEnumerable<Guid>? guardrailIdsOverride,
            CancellationToken cancellationToken)
            => throw new InvalidOperationException("The runner should call the AITestRunOverrides overload.");

        public Task<AITestTranscript> ExecuteAsync(
            AITest test,
            int runNumber,
            AITestRunOverrides overrides,
            CancellationToken cancellationToken)
        {
            Received.Add(overrides);
            return Task.FromResult(new AITestTranscript
            {
                RunId = Guid.Empty,
                FinalOutput = JsonDocument.Parse("{}").RootElement,
            });
        }
    }
}
