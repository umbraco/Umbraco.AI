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

    // The statuses the measure endpoint exposes for a file that could not give text

    [Collection(nameof(StaticServiceProviderTestCollection))]
    public class GivenAMediaResourceOnASinglePagePdf
    {
        [Fact]
        public async Task TheDetailSaysPageInTheSingular()
        {
            var text = new MediaTextHarness().WithFile("/media/a/one.pdf", 2048, Pdf);
            text.WithHandler(Pdf, "one two", pageCount: 1);

            (await new MediaResourceTypeHarness(text).MeasureAsync()).Detail.ShouldBe("Read from one.pdf, 1 page.");
        }
    }

    [Collection(nameof(StaticServiceProviderTestCollection))]
    public class GivenAMediaResourceOnAFileWithNoText
    {
        private readonly Task<AIContextResourceMeasurement> _measurement;

        public GivenAMediaResourceOnAFileWithNoText()
        {
            var text = new MediaTextHarness().WithFile("/media/a/blank.pdf", 2048, Pdf);
            text.WithHandler(Pdf, string.Empty);
            _measurement = new MediaResourceTypeHarness(text).MeasureAsync();
        }

        [Fact]
        public async Task TheStatusIsEmpty()
            => (await _measurement).Status.ShouldBe(AIContextResourceMeasurementStatus.Empty);

        [Fact]
        public async Task TheDetailSaysNoTextWasFound()
            => (await _measurement).Detail.ShouldBe("No text found in blank.pdf.");
    }

    [Collection(nameof(StaticServiceProviderTestCollection))]
    public class GivenAMediaResourceOnAFileOverTheSizeLimit
    {
        private readonly Task<AIContextResourceMeasurement> _measurement;

        public GivenAMediaResourceOnAFileOverTheSizeLimit()
        {
            var text = new MediaTextHarness();
            text.WithFile("/media/a/huge.pdf", text.Options.MaxFileSizeBytes + 1, Pdf);
            text.WithHandler(Pdf, "never read");
            _measurement = new MediaResourceTypeHarness(text).MeasureAsync();
        }

        [Fact]
        public async Task TheStatusIsTooLarge()
            => (await _measurement).Status.ShouldBe(AIContextResourceMeasurementStatus.TooLarge);

        [Fact]
        public async Task TheDetailNamesTheFile()
            => (await _measurement).Detail.ShouldBe("huge.pdf is too large to read.");
    }

    [Collection(nameof(StaticServiceProviderTestCollection))]
    public class GivenAMediaResourceOnAFileNothingCanRead
    {
        private readonly Task<AIContextResourceMeasurement> _measurement;

        public GivenAMediaResourceOnAFileNothingCanRead()
        {
            var text = new MediaTextHarness().WithFile("/media/a/clip.xyz", 2048, "application/x-unknown");
            _measurement = new MediaResourceTypeHarness(text).MeasureAsync();
        }

        [Fact]
        public async Task TheStatusIsUnsupported()
            => (await _measurement).Status.ShouldBe(AIContextResourceMeasurementStatus.Unsupported);

        [Fact]
        public async Task TheDetailSaysTheTextCannotBeRead()
            => (await _measurement).Detail.ShouldBe("Can't read text from clip.xyz.");
    }

    [Collection(nameof(StaticServiceProviderTestCollection))]
    public class GivenAMediaResourceOnADamagedFile
    {
        private readonly Task<AIContextResourceMeasurement> _measurement;

        public GivenAMediaResourceOnADamagedFile()
        {
            var text = new MediaTextHarness().WithFile("/media/a/broken.pdf", 2048, Pdf);
            text.WithHandler(Pdf, "x").Throws = true;
            _measurement = new MediaResourceTypeHarness(text).MeasureAsync();
        }

        [Fact]
        public async Task TheStatusIsFailed()
            => (await _measurement).Status.ShouldBe(AIContextResourceMeasurementStatus.Failed);

        [Fact]
        public async Task TheDetailSaysTheFileCouldNotBeRead()
            => (await _measurement).Detail.ShouldBe("Couldn't read broken.pdf.");
    }
}
