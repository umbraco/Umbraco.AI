// MT10 — The modal shows how big a resource is (AC1 detail, AC5, AC6, AC8 at the resource type)
// MT11 — A new resource starts with its type's default mode (AC1, AC2 at the resource type)
//
// Assumed: MeasureAsync(object? settings, CancellationToken) returns AIContextResourceMeasurement with
// Characters and Words as int?, Status as an enum, and Detail as string?. Status names follow SPEC.md:
// Ok, Empty, Unsupported, Unavailable, TooLarge, Failed.
using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.Contexts.ResourceTypes.BuiltIn;
using Umbraco.AI.Tests.Unit.Media;

namespace Umbraco.AI.Tests.Unit.Contexts.ResourceTypes;

public class ResourceTypeMeasureTests
{
    private const string Pdf = "application/pdf";

    private static IAIContextResourceTypeInfrastructure Infrastructure => new Mock<IAIContextResourceTypeInfrastructure>().Object;

    public class GivenAMediaResourceOnAReadablePdf
    {
        private readonly MediaResourceTypeHarness _harness;

        public GivenAMediaResourceOnAReadablePdf()
        {
            var text = new MediaTextHarness().WithFile("/media/a/Marketing-Playbook-2026.pdf", 2048, Pdf);
            text.WithHandler(Pdf, "one two three four", pageCount: 42);
            _harness = new MediaResourceTypeHarness(text);
        }

        private Task<AIContextResourceMeasurement> MeasureAsync() => _harness.CreateSut().MeasureAsync(_harness.Settings, CancellationToken.None);

        [Fact(Skip = "Pending")]
        public async Task TheStatusIsOk()
            => (await MeasureAsync()).Status.ShouldBe(AIContextResourceMeasurementStatus.Ok);

        [Fact(Skip = "Pending")]
        public async Task TheDetailNamesTheFileAndPageCount()
            => (await MeasureAsync()).Detail.ShouldBe("Read from Marketing-Playbook-2026.pdf, 42 pages.");

        [Fact(Skip = "Pending")]
        public async Task TheWordsCountRunsOfNonSpaceCharactersInWhatTheAiWouldGet()
            => (await MeasureAsync()).Words.ShouldBeGreaterThanOrEqualTo(4);

        [Fact(Skip = "Pending")]
        public async Task TheFirstSizeCheckStoresTheFilesText()
        {
            await MeasureAsync();

            _harness.Text.Repository.Rows.ShouldHaveSingleItem();
        }
    }

    public class GivenATextResource
    {
        [Fact(Skip = "Pending")]
        public async Task MeasuringReturnsTheWordCountOfItsFormattedText()
        {
            var measurement = await new TextResourceType(Infrastructure).MeasureAsync(
                new TextResourceSettings { Content = "one two  three" }, CancellationToken.None);

            measurement.Words.ShouldBe(3);
        }

        [Fact(Skip = "Pending")]
        public async Task MeasuringReturnsTheCharacterCountOfItsFormattedText()
        {
            var measurement = await new TextResourceType(Infrastructure).MeasureAsync(
                new TextResourceSettings { Content = "one two  three" }, CancellationToken.None);

            measurement.Characters.ShouldBe(14);
        }
    }

    public class GivenTheResourceTypeList
    {
        [Fact(Skip = "Pending")]
        public void TheMediaTypesDefaultInjectionModeIsOnDemand()
        {
            var media = new MediaResourceTypeHarness(new MediaTextHarness()).CreateSut();

            media.DefaultInjectionMode.ShouldBe(AIContextResourceInjectionMode.OnDemand);
        }

        [Fact(Skip = "Pending")]
        public void TheTextTypesDefaultInjectionModeIsAlways()
            => new TextResourceType(Infrastructure).DefaultInjectionMode.ShouldBe(AIContextResourceInjectionMode.Always);

        [Fact(Skip = "Pending")]
        public void TheBrandVoiceTypesDefaultInjectionModeIsAlways()
            => new BrandVoiceResourceType(Infrastructure).DefaultInjectionMode.ShouldBe(AIContextResourceInjectionMode.Always);

        [Fact(Skip = "Pending")]
        public void AResourceTypeThatSetsNothingDefaultsToAlways()
            => new Mock<IAIContextResourceType> { CallBase = true }.Object.DefaultInjectionMode.ShouldBe(AIContextResourceInjectionMode.Always);
    }

    // Sad path

    public class GivenTheActingUserCannotReadThePickedMedia
    {
        private readonly MediaResourceTypeHarness _harness;

        public GivenTheActingUserCannotReadThePickedMedia()
        {
            var text = new MediaTextHarness().WithFile("/media/a/secret.pdf", 2048, Pdf);
            text.WithHandler(Pdf, "secret words");
            _harness = new MediaResourceTypeHarness(text).DenyRead();
        }

        private Task<AIContextResourceMeasurement> MeasureAsync() => _harness.CreateSut().MeasureAsync(_harness.Settings, CancellationToken.None);

        [Fact(Skip = "Pending")]
        public async Task TheStatusIsUnavailable()
            => (await MeasureAsync()).Status.ShouldBe(AIContextResourceMeasurementStatus.Unavailable);

        [Fact(Skip = "Pending")]
        public async Task ThereAreNoCounts()
            => (await MeasureAsync()).Characters.ShouldBeNull();

        [Fact(Skip = "Pending")]
        public async Task TheFileIsNeverRead()
        {
            await MeasureAsync();

            _harness.Text.Repository.Rows.ShouldBeEmpty();
        }
    }
}
