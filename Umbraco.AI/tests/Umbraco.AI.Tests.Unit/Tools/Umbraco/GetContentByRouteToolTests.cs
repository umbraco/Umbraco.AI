using Moq;

using Shouldly;

using Umbraco.AI.Core.Tools;
using Umbraco.AI.Core.Tools.Umbraco;
using Umbraco.AI.Tests.Unit.Api.Management;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Web;

namespace Umbraco.AI.Tests.Unit.Tools.Umbraco;

/// <remarks>
/// Building a published item calls the CMS's friendly <c>Url()</c>, which reads
/// <see cref="StaticServiceProvider.Instance"/>, so this joins the collection that owns swapping it.
/// </remarks>
[Collection(nameof(StaticServiceProviderTestCollection))]
public class GetContentByRouteToolTests : IDisposable
{
    private readonly IServiceProvider? _originalServiceProvider = StaticServiceProvider.Instance;

    private readonly Mock<IUmbracoReadAuthorizer> _readAuthorizerMock = TestReadAuthorizers.AllowAll();
    private readonly Mock<IUmbracoContextFactory> _umbracoContextFactoryMock;
    private readonly Mock<IDocumentUrlService> _documentUrlServiceMock;
    private readonly CultureVariantContentTestSupport.FakeVariationContextAccessor _variationContextAccessor = new();
    private readonly IAITool _tool;

    public GetContentByRouteToolTests()
    {
        StaticServiceProvider.Instance = CultureVariantContentTestSupport.BuildStaticServices();
        _umbracoContextFactoryMock = new Mock<IUmbracoContextFactory>();
        _documentUrlServiceMock = new Mock<IDocumentUrlService>();
        _tool = new GetContentByRouteTool(_umbracoContextFactoryMock.Object, _documentUrlServiceMock.Object, _readAuthorizerMock.Object, _variationContextAccessor);
    }

    /// <summary>
    /// EnsureUmbracoContext() never fails to produce a context — unlike the old TryGetUmbracoContext
    /// check this replaced, it either reuses an ambient one or creates a fresh one (which is exactly
    /// what makes this tool work from Umbraco.Automate's background dispatcher, which has no ambient
    /// context). Tests below set up the context this factory hands back.
    /// </summary>
    private void SetUpUmbracoContext(IUmbracoContext umbracoContext)
    {
        var reference = new UmbracoContextReference(umbracoContext, false, Mock.Of<IUmbracoContextAccessor>());
        _umbracoContextFactoryMock.Setup(x => x.EnsureUmbracoContext()).Returns(reference);
    }

    public void Dispose() => StaticServiceProvider.Instance = _originalServiceProvider!;

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task ExecuteAsync_WithEmptyRoute_ReturnsError(string? route)
    {
        // Arrange
        var args = new GetContentByRouteArgs(route!);

        // Act
        var result = await _tool.ExecuteAsync(args, CancellationToken.None);

        // Assert
        result.ShouldBeOfType<GetUmbracoContentResult>();
        var contentResult = (GetUmbracoContentResult)result;
        contentResult.Success.ShouldBeFalse();
        contentResult.Message.ShouldContain("empty");
        _umbracoContextFactoryMock.Verify(x => x.EnsureUmbracoContext(), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_WithNonExistentRoute_ReturnsNotFound()
    {
        // Arrange
        var args = new GetContentByRouteArgs("/non-existent-page");

        SetUpUmbracoContext(Mock.Of<IUmbracoContext>());

        _documentUrlServiceMock
            .Setup(x => x.GetDocumentKeyByRoute("/non-existent-page", string.Empty, null, false))
            .Returns((Guid?)null);

        // Act
        var result = await _tool.ExecuteAsync(args, CancellationToken.None);

        // Assert
        result.ShouldBeOfType<GetUmbracoContentResult>();
        var contentResult = (GetUmbracoContentResult)result;
        contentResult.Success.ShouldBeFalse();
        contentResult.Message.ShouldContain("No published content was found");
    }

    [Fact]
    public async Task ExecuteAsync_WithRouteWithoutLeadingSlash_NormalizesRoute()
    {
        // Arrange
        var args = new GetContentByRouteArgs("about-us");

        SetUpUmbracoContext(Mock.Of<IUmbracoContext>());

        // Should be called with normalized route (leading slash added)
        _documentUrlServiceMock
            .Setup(x => x.GetDocumentKeyByRoute("/about-us", string.Empty, null, false))
            .Returns((Guid?)null);

        // Act
        await _tool.ExecuteAsync(args, CancellationToken.None);

        // Assert - verify the route was normalized
        _documentUrlServiceMock.Verify(
            x => x.GetDocumentKeyByRoute("/about-us", string.Empty, null, false),
            Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_WithCulture_ReadsPropertiesAndNameInThatCulture_AndRestoresContext()
    {
        // Arrange: the property value and the name come from the ambient variation context.
        var key = Guid.NewGuid();
        var original = new VariationContext("en-US", "seg");
        _variationContextAccessor.VariationContext = original;
        var content = CultureVariantContentTestSupport.BuildContent(key, _variationContextAccessor, culture => $"value-{culture}");
        SetUpPublishedContent(key, content);
        _documentUrlServiceMock.Setup(x => x.GetDocumentKeyByRoute("/page", "da-DK", null, false)).Returns(key);

        // Act
        var result = (GetUmbracoContentResult)await _tool.ExecuteAsync(new GetContentByRouteArgs("/page", "da-DK"), CancellationToken.None);

        // Assert
        result.Success.ShouldBeTrue();
        result.Content!.Name.ShouldBe("value-da-DK");
        result.Content.Properties.ShouldHaveSingleItem().Value.ShouldBe("value-da-DK");
        _variationContextAccessor.VariationContext.ShouldBeSameAs(original);
    }

    [Fact]
    public async Task ExecuteAsync_WithCulture_KeepsTheSegmentOfTheOriginalContext()
    {
        var key = Guid.NewGuid();
        _variationContextAccessor.VariationContext = new VariationContext("en-US", "seg");
        string? segmentSeen = null;
        var content = CultureVariantContentTestSupport.BuildContent(key, _variationContextAccessor, _ =>
        {
            segmentSeen = _variationContextAccessor.VariationContext?.Segment;
            return "x";
        });
        SetUpPublishedContent(key, content);
        _documentUrlServiceMock.Setup(x => x.GetDocumentKeyByRoute("/page", "da-DK", null, false)).Returns(key);

        await _tool.ExecuteAsync(new GetContentByRouteArgs("/page", "da-DK"), CancellationToken.None);

        segmentSeen.ShouldBe("seg");
    }

    [Fact]
    public async Task ExecuteAsync_WithoutCulture_LeavesTheAmbientContextAlone()
    {
        var key = Guid.NewGuid();
        var original = new VariationContext("en-US");
        _variationContextAccessor.VariationContext = original;
        var content = CultureVariantContentTestSupport.BuildContent(key, _variationContextAccessor, culture => $"value-{culture}");
        SetUpPublishedContent(key, content);
        _documentUrlServiceMock.Setup(x => x.GetDocumentKeyByRoute("/page", string.Empty, null, false)).Returns(key);

        var result = (GetUmbracoContentResult)await _tool.ExecuteAsync(new GetContentByRouteArgs("/page"), CancellationToken.None);

        result.Content!.Name.ShouldBe("value-en-US");
        _variationContextAccessor.VariationContext.ShouldBeSameAs(original);
    }

    [Fact]
    public async Task ExecuteAsync_WithWhitespaceCulture_LeavesTheAmbientContextAlone()
    {
        var key = Guid.NewGuid();
        _variationContextAccessor.VariationContext = new VariationContext("en-US");
        var content = CultureVariantContentTestSupport.BuildContent(key, _variationContextAccessor, culture => $"value-{culture}");
        SetUpPublishedContent(key, content);
        _documentUrlServiceMock.Setup(x => x.GetDocumentKeyByRoute("/page", " ", null, false)).Returns(key);

        var result = (GetUmbracoContentResult)await _tool.ExecuteAsync(new GetContentByRouteArgs("/page", " "), CancellationToken.None);

        result.Content!.Name.ShouldBe("value-en-US");
    }

    [Fact]
    public async Task ExecuteAsync_WhenBuildingFails_RestoresTheOriginalContext()
    {
        var key = Guid.NewGuid();
        var original = new VariationContext("en-US");
        _variationContextAccessor.VariationContext = original;
        var content = CultureVariantContentTestSupport.BuildContent(key, _variationContextAccessor, _ => throw new InvalidOperationException("boom"));
        SetUpPublishedContent(key, content);
        _documentUrlServiceMock.Setup(x => x.GetDocumentKeyByRoute("/page", "da-DK", null, false)).Returns(key);

        await Should.ThrowAsync<InvalidOperationException>(
            async () => await _tool.ExecuteAsync(new GetContentByRouteArgs("/page", "da-DK"), CancellationToken.None));

        _variationContextAccessor.VariationContext.ShouldBeSameAs(original);
    }

    private void SetUpPublishedContent(Guid key, IPublishedContent content)
    {
        var contentCache = new Mock<IPublishedContentCache>();
        contentCache.Setup(x => x.GetById(key)).Returns(content);
        var umbracoContext = new Mock<IUmbracoContext>();
        umbracoContext.Setup(x => x.Content).Returns(contentCache.Object);
        SetUpUmbracoContext(umbracoContext.Object);
    }

    [Fact]
    public void Description_ReturnsNonEmptyString()
    {
        // Act
        var description = _tool.Description;

        // Assert
        description.ShouldNotBeNullOrWhiteSpace();
        description.ShouldContain("URL");
    }
}
