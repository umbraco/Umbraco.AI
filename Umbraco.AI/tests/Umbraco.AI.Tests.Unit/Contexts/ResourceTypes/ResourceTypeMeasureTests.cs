// MT10 — The modal shows how big a resource is (AC1 detail, AC5, AC6, AC8 at the resource type)
using Moq;

using Shouldly;

using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.Contexts.ResourceTypes.BuiltIn;
using Umbraco.AI.Core.EditableModels;
using Umbraco.AI.Tests.Unit.Api.Management;
using Umbraco.AI.Tests.Unit.Media;

using Xunit;

namespace Umbraco.AI.Tests.Unit.Contexts.ResourceTypes;

public class ResourceTypeMeasureTests
{
    private const string Pdf = "application/pdf";

    private static IAIContextResourceTypeInfrastructure Infrastructure => PassThroughInfrastructure.Create();

    [Collection(nameof(StaticServiceProviderTestCollection))]
    public class GivenAMediaResourceOnAReadablePdf
    {
        private readonly MediaResourceTypeHarness _harness;

        public GivenAMediaResourceOnAReadablePdf()
        {
            var text = new MediaTextHarness().WithFile("/media/a/Marketing-Playbook-2026.pdf", 2048, Pdf);
            text.WithHandler(Pdf, "one two three four", pageCount: 42);
            _harness = new MediaResourceTypeHarness(text);
        }

        private Task<AIContextResourceMeasurement> MeasureAsync() => _harness.MeasureAsync();

        [Fact]
        public async Task TheStatusIsOk()
            => (await MeasureAsync()).Status.ShouldBe(AIContextResourceMeasurementStatus.Ok);

        [Fact]
        public async Task TheDetailNamesTheFileAndPageCount()
            => (await MeasureAsync()).Detail.ShouldBe("Read from Marketing-Playbook-2026.pdf, 42 pages.");

        [Fact]
        public async Task TheWordsCountRunsOfNonSpaceCharactersInWhatTheAiWouldGet()
            => (await MeasureAsync()).Words!.Value.ShouldBeGreaterThanOrEqualTo(4);

        [Fact]
        public async Task TheFirstSizeCheckStoresTheFilesText()
        {
            await MeasureAsync();

            _harness.Text.Repository.Rows.ShouldHaveSingleItem();
        }
    }

    public class GivenATextResource
    {
        [Fact]
        public async Task MeasuringReturnsTheWordCountOfItsFormattedText()
        {
            var measurement = await new TextResourceType(Infrastructure).MeasureAsync(
                new TextResourceSettings { Content = "one two  three" }, CancellationToken.None);

            measurement.Words.ShouldBe(3);
        }

        [Fact]
        public async Task MeasuringReturnsTheCharacterCountOfItsFormattedText()
        {
            var measurement = await new TextResourceType(Infrastructure).MeasureAsync(
                new TextResourceSettings { Content = "one two  three" }, CancellationToken.None);

            measurement.Characters.ShouldBe(14);
        }
    }

    public class GivenAResourceTypeThatDoesNotOverrideMeasuring
    {
        [Fact]
        public async Task TheDefaultMeasuringResolvesFormatsAndCounts()
        {
            var measurement = await ((IAIContextResourceType)new StubResourceType("one two three")).MeasureAsync(new object(), CancellationToken.None);

            (measurement.Status, measurement.Characters, measurement.Words)
                .ShouldBe((AIContextResourceMeasurementStatus.Ok, 13, 3));
        }

        [Fact]
        public async Task ABlankResourceIsEmpty()
            => (await ((IAIContextResourceType)new StubResourceType("  ")).MeasureAsync(new object(), CancellationToken.None))
                .Status.ShouldBe(AIContextResourceMeasurementStatus.Empty);

        [Fact]
        public async Task AResourceThatResolvesNothingIsUnavailable()
            => (await ((IAIContextResourceType)new StubResourceType(null)).MeasureAsync(new object(), CancellationToken.None))
                .Status.ShouldBe(AIContextResourceMeasurementStatus.Unavailable);

        // Hand written, not a Moq mock: a mock would return default values and hide a missing default member.
        private sealed class StubResourceType(string? text) : IAIContextResourceType
        {
            public string Id => "stub";
            public string Name => "Stub";
            public string? Description => null;
            public string? Icon => null;
            public Type? SettingsType => null;
            public Type? DataType => null;
            public AIEditableModelSchema? GetSettingsSchema() => null;
            public Task<object?> ResolveDataAsync(object? settings, CancellationToken cancellationToken = default) => Task.FromResult<object?>(text);
            public string FormatDataForLlm(object? data) => (string?)data ?? string.Empty;
        }
    }

    // Sad path

    [Collection(nameof(StaticServiceProviderTestCollection))]
    public class GivenTheActingUserCannotReadThePickedMedia
    {
        private readonly MediaResourceTypeHarness _harness;

        public GivenTheActingUserCannotReadThePickedMedia()
        {
            var text = new MediaTextHarness().WithFile("/media/a/secret.pdf", 2048, Pdf);
            text.WithHandler(Pdf, "secret words");
            _harness = new MediaResourceTypeHarness(text).DenyRead();
        }

        private Task<AIContextResourceMeasurement> MeasureAsync() => _harness.MeasureAsync();

        [Fact]
        public async Task TheStatusIsUnavailable()
            => (await MeasureAsync()).Status.ShouldBe(AIContextResourceMeasurementStatus.Unavailable);

        [Fact]
        public async Task ThereAreNoCounts()
            => (await MeasureAsync()).Characters.ShouldBeNull();

        [Fact]
        public async Task TheFileIsNeverRead()
        {
            await MeasureAsync();

            _harness.Text.Repository.Rows.ShouldBeEmpty();
        }
    }
}
