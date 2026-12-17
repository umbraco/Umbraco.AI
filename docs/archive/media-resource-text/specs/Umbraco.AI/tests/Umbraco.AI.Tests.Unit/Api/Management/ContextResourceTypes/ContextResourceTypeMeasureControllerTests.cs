// MT10 — The modal shows how big a resource is (AC1, AC5, AC8, AC10 at the endpoint)
// MT11 — A new resource starts with its type's default mode (AC1, AC2 through the list endpoint)
//
// The controller is called directly, as ExtractControllerTests does. The Media resource type is the real
// one over the media text harness, so the measure runs the real service end to end.
// Guessed: MeasureContextResourceTypeController(AIContextResourceTypeCollection, IOptions<AIContextOptions>),
// action MeasureContextResourceType(string id, MeasureContextResourceRequestModel request, CancellationToken),
// request model { JsonElement Settings }, response model { int? Characters, int? Words, string Status,
// string? Detail, int AlwaysLimitCharacters }.
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.Contexts.ResourceTypes.BuiltIn;
using Umbraco.AI.Tests.Unit.Contexts.ResourceTypes;
using Umbraco.AI.Tests.Unit.Media;
using Umbraco.AI.Web.Api.Management.ContextResourceTypes.Controllers;
using Umbraco.AI.Web.Api.Management.ContextResourceTypes.Mapping;
using Umbraco.AI.Web.Api.Management.ContextResourceTypes.Models;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Scoping;

namespace Umbraco.AI.Tests.Unit.Api.Management.ContextResourceTypes;

public class ContextResourceTypeMeasureControllerTests
{
    private const string Pdf = "application/pdf";

    private static MeasureContextResourceTypeController CreateController(params IAIContextResourceType[] types)
        => new(new AIContextResourceTypeCollection(() => types), Options.Create(new AIContextOptions()));

    private static MeasureContextResourceRequestModel RequestFor(Guid mediaKey) => new()
    {
        Settings = JsonSerializer.SerializeToElement(new { media = new[] { new { mediaKey } } }),
    };

    private static MediaResourceTypeHarness PdfHarness(out Guid key)
    {
        var text = new MediaTextHarness().WithFile("/media/a/Marketing-Playbook-2026.pdf", 2048, Pdf);
        text.WithHandler(Pdf, "one two three four", pageCount: 42);
        key = text.MediaKey;
        return new MediaResourceTypeHarness(text);
    }

    private static async Task<ContextResourceMeasurementResponseModel> MeasureAsync(MediaResourceTypeHarness harness, Guid key)
    {
        var result = await CreateController(harness.CreateSut()).MeasureContextResourceType("media", RequestFor(key), CancellationToken.None);
        return (ContextResourceMeasurementResponseModel)((OkObjectResult)result).Value!;
    }

    public class GivenAMediaResourceOnAReadable42PagePdf
    {
        private readonly MediaResourceTypeHarness _harness;
        private readonly Guid _key;

        public GivenAMediaResourceOnAReadable42PagePdf() => _harness = PdfHarness(out _key);

        [Fact(Skip = "Pending")]
        public async Task TheEndpointReturns200()
            => (await CreateController(_harness.CreateSut()).MeasureContextResourceType("media", RequestFor(_key), CancellationToken.None))
                .ShouldBeOfType<OkObjectResult>();

        [Fact(Skip = "Pending")]
        public async Task TheBodyCarriesTheCharacterCount()
            => (await MeasureAsync(_harness, _key)).Characters.ShouldBeGreaterThan(0);

        [Fact(Skip = "Pending")]
        public async Task TheBodyCarriesTheWordCount()
            => (await MeasureAsync(_harness, _key)).Words.ShouldBeGreaterThan(0);

        [Fact(Skip = "Pending")]
        public async Task TheStatusIsOk()
            => (await MeasureAsync(_harness, _key)).Status.ShouldBe("ok");

        [Fact(Skip = "Pending")]
        public async Task TheDetailNamesTheFileAndPageCount()
            => (await MeasureAsync(_harness, _key)).Detail.ShouldBe("Read from Marketing-Playbook-2026.pdf, 42 pages.");

        [Fact(Skip = "Pending")]
        public async Task TheBodyCarriesTheAlwaysLimit()
            => (await MeasureAsync(_harness, _key)).AlwaysLimitCharacters.ShouldBe(20_000);
    }

    public class GivenAFileThatHasNeverBeenRead
    {
        [Fact(Skip = "Pending")]
        public async Task TheSizeCheckStoresTheFilesText()
        {
            var harness = PdfHarness(out var key);

            await MeasureAsync(harness, key);

            harness.Text.Repository.Rows.ShouldHaveSingleItem();
        }
    }

    public class GivenTheResourceTypeList
    {
        private static IReadOnlyList<ContextResourceTypeResponseModel> List()
        {
            var infrastructure = new Mock<IAIContextResourceTypeInfrastructure>().Object;
            var media = new MediaResourceTypeHarness(new MediaTextHarness()).CreateSut();
            var mapper = new UmbracoMapper(
                new MapDefinitionCollection(() => new IMapDefinition[] { new ContextResourceTypeMapDefinition() }),
                Mock.Of<ICoreScopeProvider>(),
                NullLogger<UmbracoMapper>.Instance);
            var controller = new AllContextResourceTypeController(
                new AIContextResourceTypeCollection(() => [media, new TextResourceType(infrastructure), new BrandVoiceResourceType(infrastructure)]),
                mapper);

            var result = controller.GetAllContextResourceTypes().GetAwaiter().GetResult();
            return ((IEnumerable<ContextResourceTypeResponseModel>)((OkObjectResult)result.Result!).Value!).ToList();
        }

        [Fact(Skip = "Pending")]
        public void TheMediaTypeDefaultsToOnDemand()
            => List().Single(t => t.Id == "media").DefaultInjectionMode.ToString().ShouldBe("OnDemand");

        [Fact(Skip = "Pending")]
        public void TheTextTypeDefaultsToAlways()
            => List().Single(t => t.Id == "text").DefaultInjectionMode.ToString().ShouldBe("Always");

        [Fact(Skip = "Pending")]
        public void TheBrandVoiceTypeDefaultsToAlways()
            => List().Single(t => t.Id == "brand-voice").DefaultInjectionMode.ToString().ShouldBe("Always");
    }

    // Sad path

    public class GivenTheActingUserCannotReadThePickedMedia
    {
        private readonly MediaResourceTypeHarness _harness;
        private readonly Guid _key;

        public GivenTheActingUserCannotReadThePickedMedia() => _harness = PdfHarness(out _key).DenyRead();

        [Fact(Skip = "Pending")]
        public async Task TheStatusIsUnavailable()
            => (await MeasureAsync(_harness, _key)).Status.ShouldBe("unavailable");

        [Fact(Skip = "Pending")]
        public async Task ThereAreNoCounts()
            => (await MeasureAsync(_harness, _key)).Characters.ShouldBeNull();
    }

    public class GivenAResourceTypeIdThatDoesNotExist
    {
        [Fact(Skip = "Pending")]
        public async Task TheEndpointReturns404()
            => (await CreateController().MeasureContextResourceType("nope", new MeasureContextResourceRequestModel { Settings = default }, CancellationToken.None))
                .ShouldBeOfType<NotFoundObjectResult>();
    }

    public class GivenAnInternalResourceType
    {
        [Fact(Skip = "Pending")]
        public async Task TheEndpointReturns404()
        {
            var internalType = new Mock<IAIContextResourceType>();
            internalType.SetupGet(t => t.Id).Returns("knowledge-content");
            internalType.SetupGet(t => t.IsInternal).Returns(true);

            var result = await CreateController(internalType.Object)
                .MeasureContextResourceType("knowledge-content", new MeasureContextResourceRequestModel { Settings = default }, CancellationToken.None);

            result.ShouldBeOfType<NotFoundObjectResult>();
        }
    }
}
