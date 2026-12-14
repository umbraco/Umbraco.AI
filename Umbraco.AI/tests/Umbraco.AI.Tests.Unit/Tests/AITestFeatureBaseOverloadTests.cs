using Moq;

using Shouldly;

using Umbraco.AI.Core.EditableModels;
using Umbraco.AI.Core.Tests;

using Xunit;

namespace Umbraco.AI.Tests.Unit.Tests;

/// <summary>
/// The obsolete and the <see cref="AITestRunOverrides"/> overloads of <c>ExecuteAsync</c> reach the
/// feature whichever one it overrides.
/// </summary>
#pragma warning disable CS0618 // The obsolete overload is what is under test.
public class AITestFeatureBaseOverloadTests
{
    private static readonly AITest Test = new()
    {
        Alias = "t",
        Name = "T",
        TestFeatureId = "fake",
        TestTargetId = Guid.NewGuid(),
    };

    private static readonly AITestTranscript Transcript = new() { RunId = Guid.NewGuid(), FinalOutput = default };

    [Fact]
    public async Task ObsoleteOverload_OnAFeatureOverridingTheNewOne_ReachesIt()
    {
        var feature = new NewStyleFeature(Infrastructure());
        var profileId = Guid.NewGuid();

        await ((IAITestFeature)feature).ExecuteAsync(Test, 1, profileId, null, null, CancellationToken.None);

        feature.Received.ShouldNotBeNull().ProfileId.ShouldBe(profileId);
    }

    [Fact]
    public async Task NewOverload_OnAFeatureOverridingOnlyTheObsoleteOne_ReachesIt()
    {
        var feature = new OldStyleFeature(Infrastructure());
        var profileId = Guid.NewGuid();

        await ((IAITestFeature)feature).ExecuteAsync(Test, 1, new AITestRunOverrides { ProfileId = profileId }, CancellationToken.None);

        feature.ReceivedProfileId.ShouldBe(profileId);
    }

    [Fact]
    public async Task NewOverload_OnAFeatureOverridingNeither_ThrowsNotImplemented()
    {
        var feature = new EmptyFeature(Infrastructure());

        await Should.ThrowAsync<NotImplementedException>(
            () => ((IAITestFeature)feature).ExecuteAsync(Test, 1, AITestRunOverrides.None, CancellationToken.None));
    }

    private static IAITestFeatureInfrastructure Infrastructure()
        => Mock.Of<IAITestFeatureInfrastructure>(x =>
            x.SchemaBuilder == Mock.Of<IAIEditableModelSchemaBuilder>()
            && x.ModelResolver == Mock.Of<IAIEditableModelResolver>());

    public sealed class FakeConfig : AITestFeatureConfigBase;

    [AITestFeature("new-style", "New style")]
    private sealed class NewStyleFeature(IAITestFeatureInfrastructure infrastructure) : AITestFeatureBase<FakeConfig>(infrastructure)
    {
        public AITestRunOverrides? Received { get; private set; }

        public override string Description => "New style";

        public override Task<AITestTranscript> ExecuteAsync(
            AITest test,
            int runNumber,
            AITestRunOverrides overrides,
            CancellationToken cancellationToken)
        {
            Received = overrides;
            return Task.FromResult(Transcript);
        }
    }

    [AITestFeature("old-style", "Old style")]
    private sealed class OldStyleFeature(IAITestFeatureInfrastructure infrastructure) : AITestFeatureBase<FakeConfig>(infrastructure)
    {
        public Guid? ReceivedProfileId { get; private set; }

        public override string Description => "Old style";

        public override Task<AITestTranscript> ExecuteAsync(
            AITest test,
            int runNumber,
            Guid? profileIdOverride,
            IEnumerable<Guid>? contextIdsOverride,
            IEnumerable<Guid>? guardrailIdsOverride,
            CancellationToken cancellationToken)
        {
            ReceivedProfileId = profileIdOverride;
            return Task.FromResult(Transcript);
        }
    }

    [AITestFeature("empty", "Empty")]
    private sealed class EmptyFeature(IAITestFeatureInfrastructure infrastructure) : AITestFeatureBase<FakeConfig>(infrastructure)
    {
        public override string Description => "Empty";
    }
}
#pragma warning restore CS0618
