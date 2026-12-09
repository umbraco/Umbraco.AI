using Moq;

using Shouldly;

using Umbraco.AI.Core.Tools;
using Umbraco.AI.Core.Tools.Umbraco;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Entities;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.Navigation;
using Umbraco.Cms.Core.Web;

namespace Umbraco.AI.Tests.Unit.Tools.Umbraco;

public class GetContentTreePathToolTests
{
    private readonly Mock<IUmbracoReadAuthorizer> _readAuthorizerMock = TestReadAuthorizers.AllowAll();
    private readonly Mock<IUmbracoContextFactory> _umbracoContextFactoryMock;
    private readonly Mock<IEntityService> _entityServiceMock = new();
    private readonly Mock<IDocumentNavigationQueryService> _navigationMock = new();
    private readonly CultureVariantContentTestSupport.FakeVariationContextAccessor _variationContextAccessor = new();
    private readonly IAITool _tool;

    public GetContentTreePathToolTests()
    {
        _umbracoContextFactoryMock = new Mock<IUmbracoContextFactory>();
        _tool = new GetContentTreePathTool(
            _umbracoContextFactoryMock.Object,
            _readAuthorizerMock.Object,
            _entityServiceMock.Object,
            _navigationMock.Object,
            _variationContextAccessor);

        // The published cache holds nothing: every page in these tests is a draft or has no URL to resolve.
        var contentCacheMock = new Mock<IPublishedContentCache>();
        var umbracoContextMock = new Mock<IUmbracoContext>();
        umbracoContextMock.Setup(x => x.Content).Returns(contentCacheMock.Object);
        var reference = new UmbracoContextReference(umbracoContextMock.Object, false, Mock.Of<IUmbracoContextAccessor>());
        _umbracoContextFactoryMock.Setup(x => x.EnsureUmbracoContext()).Returns(reference);
    }

    private void SetUpAncestors(Guid key, params Guid[] nearestFirst)
    {
        IEnumerable<Guid> ancestors = nearestFirst;
        _navigationMock.Setup(x => x.TryGetAncestorsKeys(key, out ancestors)).Returns(true);
    }

    private void SetUpSiblings(Guid key, params Guid[] siblings)
    {
        IEnumerable<Guid> keys = siblings;
        _navigationMock.Setup(x => x.TryGetSiblingsKeys(key, out keys)).Returns(true);
    }

    [Fact]
    public async Task ExecuteAsync_WithEmptyKey_ReturnsError()
    {
        // Act
        var result = await _tool.ExecuteAsync(new GetContentTreePathArgs(Guid.Empty), CancellationToken.None);

        // Assert
        var pathResult = result.ShouldBeOfType<GetContentTreePathResult>();
        pathResult.Success.ShouldBeFalse();
        pathResult.Message.ShouldContain("empty");
        _umbracoContextFactoryMock.Verify(x => x.EnsureUmbracoContext(), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_WithNonExistentKey_ReturnsNotFound()
    {
        // Arrange
        var key = Guid.NewGuid();
        _entityServiceMock.Setup(x => x.Get(key, UmbracoObjectTypes.Document)).Returns((IEntitySlim?)null);

        // Act
        var result = await _tool.ExecuteAsync(new GetContentTreePathArgs(key), CancellationToken.None);

        // Assert
        var pathResult = result.ShouldBeOfType<GetContentTreePathResult>();
        pathResult.Success.ShouldBeFalse();
        pathResult.Message.ShouldContain("not found");
        pathResult.Message.ShouldNotContain("published");
    }

    [Fact]
    public async Task ExecuteAsync_DraftItemWithDraftAncestor_ReturnsPathFromRoot()
    {
        // Arrange
        var rootKey = Guid.NewGuid();
        var sectionKey = Guid.NewGuid();
        var itemKey = Guid.NewGuid();
        var root = TestDocumentEntities.Create(rootKey, "Home", "-1,1100", published: false);
        var section = TestDocumentEntities.Create(sectionKey, "Blog", "-1,1100,1101", published: false);
        var item = TestDocumentEntities.Create(itemKey, "Draft post", "-1,1100,1101,1102", published: false);
        _entityServiceMock.Register(item, section, root);
        SetUpAncestors(itemKey, sectionKey, rootKey);

        // Act
        var result = await _tool.ExecuteAsync(new GetContentTreePathArgs(itemKey), CancellationToken.None);

        // Assert
        var pathResult = result.ShouldBeOfType<GetContentTreePathResult>();
        pathResult.Success.ShouldBeTrue();
        pathResult.Ancestors!.Select(a => a.Key).ShouldBe([rootKey, sectionKey]);
        pathResult.Current!.Key.ShouldBe(itemKey);
        pathResult.Current.IsPublished.ShouldBeFalse();
        pathResult.Current.Url.ShouldBeNull();
        pathResult.Ancestors!.ShouldAllBe(a => !a.IsPublished && a.Url == null);
    }

    private static readonly Dictionary<string, string> ItemNames = new() { ["en-US"] = "Draft post", ["da-DK"] = "Kladde indlaeg" };
    private static readonly Dictionary<string, string> SectionNames = new() { ["en-US"] = "Blog", ["da-DK"] = "Blogg" };

    private Guid SetUpVariantDraftItem()
    {
        var sectionKey = Guid.NewGuid();
        var itemKey = Guid.NewGuid();
        var section = TestDocumentEntities.Create(sectionKey, "Blog", "-1,1100", published: false, cultureNames: SectionNames);
        var item = TestDocumentEntities.Create(itemKey, "Draft post", "-1,1100,1101", published: false, cultureNames: ItemNames);
        _entityServiceMock.Register(item, section);
        SetUpAncestors(itemKey, sectionKey);
        return itemKey;
    }

    [Fact]
    public async Task ExecuteAsync_WithCulture_ReturnsNamesInThatCulture()
    {
        // Arrange
        var itemKey = SetUpVariantDraftItem();

        // Act
        var result = await _tool.ExecuteAsync(new GetContentTreePathArgs(itemKey) { Culture = "da-DK" }, CancellationToken.None);

        // Assert
        var pathResult = result.ShouldBeOfType<GetContentTreePathResult>();
        pathResult.Current!.Name.ShouldBe("Kladde indlaeg");
        pathResult.Ancestors!.Select(a => a.Name).ShouldBe(["Blogg"]);
    }

    [Fact]
    public async Task ExecuteAsync_WithoutCulture_FollowsTheAmbientCulture()
    {
        // Arrange
        var itemKey = SetUpVariantDraftItem();
        _variationContextAccessor.VariationContext = new VariationContext("da-DK");

        // Act
        var result = await _tool.ExecuteAsync(new GetContentTreePathArgs(itemKey), CancellationToken.None);

        // Assert
        result.ShouldBeOfType<GetContentTreePathResult>().Current!.Name.ShouldBe("Kladde indlaeg");
    }

    [Fact]
    public async Task ExecuteAsync_WithACultureThePageLacks_FallsBackToTheDefaultName()
    {
        // Arrange
        var itemKey = SetUpVariantDraftItem();

        // Act
        var result = await _tool.ExecuteAsync(new GetContentTreePathArgs(itemKey) { Culture = "sv-SE" }, CancellationToken.None);

        // Assert
        var pathResult = result.ShouldBeOfType<GetContentTreePathResult>();
        pathResult.Current!.Name.ShouldBe("Draft post");
        pathResult.Ancestors!.Select(a => a.Name).ShouldBe(["Blog"]);
    }

    [Fact]
    public async Task ExecuteAsync_WithSiblings_ListsDraftSiblingsTheUserCanSee()
    {
        // Arrange
        var itemKey = Guid.NewGuid();
        var visibleKey = Guid.NewGuid();
        var hiddenKey = Guid.NewGuid();
        var item = TestDocumentEntities.Create(itemKey, "Item", "-1,1100");
        var visible = TestDocumentEntities.Create(visibleKey, "Draft sibling", "-1,1101");
        var hidden = TestDocumentEntities.Create(hiddenKey, "Outside start node", "-1,1200");
        _entityServiceMock.Register(item, visible, hidden);
        SetUpAncestors(itemKey);
        SetUpSiblings(itemKey, visibleKey, hiddenKey);
        _readAuthorizerMock.Setup(x => x.CanSeeContentInTreeAsync(hiddenKey, "-1,1200")).ReturnsAsync(false);

        // Act
        var result = await _tool.ExecuteAsync(new GetContentTreePathArgs(itemKey, IncludeSiblings: true), CancellationToken.None);

        // Assert
        var pathResult = result.ShouldBeOfType<GetContentTreePathResult>();
        pathResult.Siblings!.Select(s => s.Key).ShouldBe([visibleKey]);
    }

    [Fact]
    public async Task ExecuteAsync_ItemTheUserCannotSee_ReturnsNotFound()
    {
        // Arrange: an item outside the user's start node.
        var itemKey = Guid.NewGuid();
        var item = TestDocumentEntities.Create(itemKey, "Outside", "-1,1200");
        _entityServiceMock.Register(item);
        SetUpAncestors(itemKey);
        _readAuthorizerMock.Setup(x => x.CanSeeContentInTreeAsync(itemKey, "-1,1200")).ReturnsAsync(false);

        // Act
        var result = await _tool.ExecuteAsync(new GetContentTreePathArgs(itemKey), CancellationToken.None);

        // Assert
        var pathResult = result.ShouldBeOfType<GetContentTreePathResult>();
        pathResult.Success.ShouldBeFalse();
        pathResult.Current.ShouldBeNull();
        pathResult.Message.ShouldContain("not found");
    }

    [Fact]
    public void Description_ReturnsNonEmptyString()
    {
        // Act
        var description = _tool.Description;

        // Assert
        description.ShouldNotBeNullOrWhiteSpace();
        description.ShouldContain("ancestor");
    }
}
