using Moq;

using Shouldly;

using Umbraco.AI.Core.Tools;
using Umbraco.AI.Core.Tools.Umbraco;
using Umbraco.AI.Tests.Unit.Api.Management;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Models;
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
public class GetUmbracoContentToolTests : IDisposable
{
    private readonly IServiceProvider? _originalServiceProvider = StaticServiceProvider.Instance;

    private readonly Mock<IUmbracoReadAuthorizer> _readAuthorizerMock = TestReadAuthorizers.AllowAll();
    private readonly Mock<IContentEditingService> _contentEditingServiceMock;
    private readonly Mock<IContentService> _contentServiceMock;
    private readonly Mock<IUmbracoContextFactory> _umbracoContextFactoryMock;
    private readonly Mock<IPublishedContentCache> _contentCacheMock = new();
    private readonly CultureVariantContentTestSupport.FakeVariationContextAccessor _variationContextAccessor = new();
    private readonly IAITool _tool;

    public GetUmbracoContentToolTests()
    {
        StaticServiceProvider.Instance = CultureVariantContentTestSupport.BuildStaticServices();
        _contentEditingServiceMock = new Mock<IContentEditingService>();
        _contentServiceMock = new Mock<IContentService>();
        _umbracoContextFactoryMock = new Mock<IUmbracoContextFactory>();
        _tool = new GetUmbracoContentTool(
            _contentEditingServiceMock.Object,
            _contentServiceMock.Object,
            _umbracoContextFactoryMock.Object,
            _readAuthorizerMock.Object,
            _variationContextAccessor,
            DefaultLanguage("en-US"));

        // Item not (yet) in the nucache by default, so BuildEnrichedContentItem falls back to the
        // raw/IContentService.GetAncestors path. Tests that cover the preview-cache path put the item in the cache.
        _contentCacheMock.Setup(x => x.GetById(true, It.IsAny<Guid>())).Returns((IPublishedContent?)null);
        var umbracoContextMock = new Mock<IUmbracoContext>();
        umbracoContextMock.Setup(x => x.Content).Returns(_contentCacheMock.Object);
        var reference = new UmbracoContextReference(umbracoContextMock.Object, false, Mock.Of<IUmbracoContextAccessor>());
        _umbracoContextFactoryMock.Setup(x => x.EnsureUmbracoContext()).Returns(reference);
    }

    public void Dispose() => StaticServiceProvider.Instance = _originalServiceProvider!;

    private static ILanguageService DefaultLanguage(string isoCode)
    {
        var languageService = new Mock<ILanguageService>();
        languageService.Setup(x => x.GetDefaultIsoCodeAsync()).ReturnsAsync(isoCode);
        return languageService.Object;
    }

    private static Mock<IContent> CreateContentMock(Guid key, string name, string contentTypeAlias, int level = 1)
    {
        var contentTypeMock = new Mock<ISimpleContentType>();
        contentTypeMock.Setup(x => x.Alias).Returns(contentTypeAlias);

        var contentMock = new Mock<IContent>();
        contentMock.Setup(x => x.Key).Returns(key);
        contentMock.Setup(x => x.Name).Returns(name);
        contentMock.Setup(x => x.GetCultureName(It.IsAny<string?>())).Returns((string?)null);
        contentMock.Setup(x => x.ContentType).Returns(contentTypeMock.Object);
        contentMock.Setup(x => x.CreateDate).Returns(DateTime.UtcNow);
        contentMock.Setup(x => x.UpdateDate).Returns(DateTime.UtcNow);
        contentMock.Setup(x => x.Level).Returns(level);
        contentMock.Setup(x => x.Path).Returns("-1,1234");
        contentMock.Setup(x => x.Properties).Returns(new PropertyCollection());
        return contentMock;
    }

    [Fact]
    public async Task ExecuteAsync_WithEmptyKey_ReturnsError()
    {
        // Arrange
        var args = new GetUmbracoContentArgs(Guid.Empty);

        // Act
        var result = await _tool.ExecuteAsync(args, CancellationToken.None);

        // Assert
        var contentResult = result.ShouldBeOfType<GetUmbracoContentResult>();
        contentResult.Success.ShouldBeFalse();
        contentResult.Message.ShouldContain("empty");
        contentResult.Content.ShouldBeNull();
        _contentEditingServiceMock.Verify(x => x.GetAsync(It.IsAny<Guid>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_WithNonExistentKey_ReturnsNotFound()
    {
        // Arrange
        var key = Guid.NewGuid();
        var args = new GetUmbracoContentArgs(key);
        _contentEditingServiceMock.Setup(x => x.GetAsync(key)).ReturnsAsync((IContent?)null);

        // Act
        var result = await _tool.ExecuteAsync(args, CancellationToken.None);

        // Assert
        var contentResult = result.ShouldBeOfType<GetUmbracoContentResult>();
        contentResult.Success.ShouldBeFalse();
        contentResult.Message.ShouldContain("not found");
    }

    [Fact]
    public async Task ExecuteAsync_ContentTheUserCannotRead_ReturnsNotFound_WithoutLoadingIt()
    {
        // Arrange
        var key = Guid.NewGuid();
        _readAuthorizerMock.Setup(x => x.CanReadContentAsync(key)).ReturnsAsync(false);

        // Act
        var result = await _tool.ExecuteAsync(new GetUmbracoContentArgs(key), CancellationToken.None);

        // Assert
        var contentResult = result.ShouldBeOfType<GetUmbracoContentResult>();
        contentResult.Success.ShouldBeFalse();
        contentResult.Content.ShouldBeNull();
        contentResult.Message.ShouldContain("not found");
        _contentEditingServiceMock.Verify(x => x.GetAsync(It.IsAny<Guid>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_WithDraftContent_ReturnsContentWithBreadcrumbAndParent_ButNoUrl()
    {
        // Arrange — proves get_umbraco_content can fetch content that has never been published, and
        // still resolves a real breadcrumb/parent (unlike the write tools' lean confirmation payload)
        // via IContentService.GetAncestors, which works regardless of publish state.
        var key = Guid.NewGuid();
        var args = new GetUmbracoContentArgs(key);
        var contentMock = CreateContentMock(key, "Draft Page", "page", level: 2);
        var rootMock = CreateContentMock(Guid.NewGuid(), "Home", "home", level: 1);

        _contentEditingServiceMock.Setup(x => x.GetAsync(key)).ReturnsAsync(contentMock.Object);
        _contentServiceMock.Setup(x => x.GetAncestors(contentMock.Object)).Returns([rootMock.Object]);

        // Act
        var result = await _tool.ExecuteAsync(args, CancellationToken.None);

        // Assert
        var contentResult = result.ShouldBeOfType<GetUmbracoContentResult>();
        contentResult.Success.ShouldBeTrue();
        contentResult.Content.ShouldNotBeNull();
        contentResult.Content!.Key.ShouldBe(key);
        contentResult.Content.Name.ShouldBe("Draft Page");
        contentResult.Content.Url.ShouldBeNull();
        contentResult.Content.Parent.ShouldNotBeNull();
        contentResult.Content.Parent!.Name.ShouldBe("Home");
        contentResult.Content.Path.ShouldBe("Home > Draft Page");
    }

    [Fact]
    public async Task ExecuteAsync_WithCultureVariantContent_ListsTheItemsCultures_AndFlagsTheDefault()
    {
        // Arrange: a Swedish-only item on a site whose default language is English.
        var key = Guid.NewGuid();
        var contentMock = CreateContentMock(key, "Hem", "home");
        var contentTypeMock = new Mock<ISimpleContentType>();
        contentTypeMock.Setup(x => x.Alias).Returns("home");
        contentTypeMock.Setup(x => x.Variations).Returns(ContentVariation.Culture);
        contentMock.Setup(x => x.ContentType).Returns(contentTypeMock.Object);
        contentMock.Setup(x => x.AvailableCultures).Returns(["sv-SE", "en-US"]);
        contentMock.Setup(x => x.GetCultureName("en-US")).Returns("Home");
        contentMock.Setup(x => x.GetCultureName("sv-SE")).Returns("Hem");
        contentMock.Setup(x => x.IsCulturePublished("sv-SE")).Returns(true);
        _contentEditingServiceMock.Setup(x => x.GetAsync(key)).ReturnsAsync(contentMock.Object);
        _contentServiceMock.Setup(x => x.GetAncestors(contentMock.Object)).Returns([]);

        // Act
        var result = await _tool.ExecuteAsync(new GetUmbracoContentArgs(key, "sv-SE"), CancellationToken.None);

        // Assert
        var cultures = result.ShouldBeOfType<GetUmbracoContentResult>().Content!.Cultures;
        cultures.ShouldNotBeNull();
        cultures.Count.ShouldBe(2);
        var sv = cultures.Single(c => c.Culture == "sv-SE");
        sv.Name.ShouldBe("Hem");
        sv.Published.ShouldBeTrue();
        sv.Default.ShouldBe(false);
        cultures.Single(c => c.Culture == "en-US").Default.ShouldBe(true);
    }

    [Fact]
    public async Task ExecuteAsync_WithInvariantContent_HasNoCultures()
    {
        // Arrange
        var key = Guid.NewGuid();
        var contentMock = CreateContentMock(key, "Home", "home");
        _contentEditingServiceMock.Setup(x => x.GetAsync(key)).ReturnsAsync(contentMock.Object);
        _contentServiceMock.Setup(x => x.GetAncestors(contentMock.Object)).Returns([]);

        // Act
        var result = await _tool.ExecuteAsync(new GetUmbracoContentArgs(key), CancellationToken.None);

        // Assert
        result.ShouldBeOfType<GetUmbracoContentResult>().Content!.Cultures.ShouldBeNull();
    }

    [Fact]
    public async Task ExecuteAsync_WithNoAncestors_ReturnsSelfOnlyBreadcrumbAndNullParent()
    {
        // Arrange — a root-level item has no ancestors at all.
        var key = Guid.NewGuid();
        var args = new GetUmbracoContentArgs(key);
        var contentMock = CreateContentMock(key, "Home", "home");

        _contentEditingServiceMock.Setup(x => x.GetAsync(key)).ReturnsAsync(contentMock.Object);
        _contentServiceMock.Setup(x => x.GetAncestors(contentMock.Object)).Returns([]);

        // Act
        var result = await _tool.ExecuteAsync(args, CancellationToken.None);

        // Assert
        var contentResult = result.ShouldBeOfType<GetUmbracoContentResult>();
        contentResult.Content!.Parent.ShouldBeNull();
        contentResult.Content.Path.ShouldBe("Home");
    }

    [Fact]
    public async Task ExecuteAsync_WithCulture_ReadsPublishedItemInThatCulture_AndRestoresContext()
    {
        // Arrange: the item is in the preview cache, so the published path builds it.
        var key = Guid.NewGuid();
        var original = new VariationContext("en-US");
        _variationContextAccessor.VariationContext = original;
        var contentMock = CreateContentMock(key, "Home", "home");
        contentMock.Setup(x => x.IsCulturePublished("da-DK")).Returns(true);
        _contentEditingServiceMock.Setup(x => x.GetAsync(key)).ReturnsAsync(contentMock.Object);
        _contentCacheMock
            .Setup(x => x.GetById(true, key))
            .Returns(CultureVariantContentTestSupport.BuildContent(key, _variationContextAccessor, culture => $"value-{culture}"));

        // Act
        var result = await _tool.ExecuteAsync(new GetUmbracoContentArgs(key, "da-DK"), CancellationToken.None);

        // Assert
        var content = result.ShouldBeOfType<GetUmbracoContentResult>().Content!;
        content.Name.ShouldBe("value-da-DK");
        content.Properties.ShouldHaveSingleItem().Value.ShouldBe("value-da-DK");
        _variationContextAccessor.VariationContext.ShouldBeSameAs(original);
    }

    [Fact]
    public void Description_ReturnsNonEmptyString()
    {
        // Act
        var description = _tool.Description;

        // Assert
        description.ShouldNotBeNullOrWhiteSpace();
        description.ShouldContain("content");
        description.ShouldContain("property");
    }
}
