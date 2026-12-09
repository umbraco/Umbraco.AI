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

public class GetUmbracoContentChildrenToolTests
{
    private readonly Mock<IUmbracoReadAuthorizer> _readAuthorizerMock = TestReadAuthorizers.AllowAll();
    private readonly Mock<IUmbracoContextFactory> _umbracoContextFactoryMock;
    private readonly Mock<IEntityService> _entityServiceMock = new();
    private readonly Mock<IDocumentNavigationQueryService> _navigationMock = new();
    private readonly Mock<IPublishedContentCache> _contentCacheMock = new();
    private readonly CultureVariantContentTestSupport.FakeVariationContextAccessor _variationContextAccessor = new();
    private readonly IAITool _tool;

    public GetUmbracoContentChildrenToolTests()
    {
        _umbracoContextFactoryMock = new Mock<IUmbracoContextFactory>();
        _tool = new GetUmbracoContentChildrenTool(
            _umbracoContextFactoryMock.Object,
            _readAuthorizerMock.Object,
            _entityServiceMock.Object,
            _navigationMock.Object,
            _variationContextAccessor);

        // The published cache holds nothing: every page in these tests is a draft or has no URL to resolve.
        var umbracoContextMock = new Mock<IUmbracoContext>();
        umbracoContextMock.Setup(x => x.Content).Returns(_contentCacheMock.Object);
        var reference = new UmbracoContextReference(umbracoContextMock.Object, false, Mock.Of<IUmbracoContextAccessor>());
        _umbracoContextFactoryMock.Setup(x => x.EnsureUmbracoContext()).Returns(reference);
    }

    private void SetUpRoots(params Guid[] keys)
    {
        IEnumerable<Guid> rootKeys = keys;
        _navigationMock.Setup(x => x.TryGetRootKeys(out rootKeys)).Returns(true);
    }

    private void SetUpChildren(Guid parentKey, params Guid[] keys)
    {
        IEnumerable<Guid> childKeys = keys;
        _navigationMock.Setup(x => x.TryGetChildrenKeys(parentKey, out childKeys)).Returns(true);
    }

    [Fact]
    public async Task ExecuteAsync_WithoutParentKey_ListsDraftPagesAtTheRoot()
    {
        // Arrange
        var draftKey = Guid.NewGuid();
        var draft = TestDocumentEntities.Create(draftKey, "Draft home", "-1,1100", published: false);
        _entityServiceMock.Register(draft);
        SetUpRoots(draftKey);

        // Act
        var result = await _tool.ExecuteAsync(new GetUmbracoContentChildrenArgs(Guid.Empty), CancellationToken.None);

        // Assert
        var childrenResult = result.ShouldBeOfType<GetUmbracoContentChildrenResult>();
        childrenResult.Success.ShouldBeTrue();
        childrenResult.TotalCount.ShouldBe(1);
        var item = childrenResult.Children.ShouldHaveSingleItem();
        item.Key.ShouldBe(draftKey);
        item.Name.ShouldBe("Draft home");
        item.IsPublished.ShouldBeFalse();
        item.Url.ShouldBeNull();
    }

    [Fact]
    public async Task ExecuteAsync_WithParent_ListsDraftChildInTreeOrder()
    {
        // Arrange
        var parentKey = Guid.NewGuid();
        var firstKey = Guid.NewGuid();
        var secondKey = Guid.NewGuid();
        var parent = TestDocumentEntities.Create(parentKey, "Blog", "-1,1100", published: true);
        var first = TestDocumentEntities.Create(firstKey, "Draft post", "-1,1100,1101", published: false);
        var second = TestDocumentEntities.Create(secondKey, "Second draft", "-1,1100,1102", published: false);
        // The entity service returns rows in its own order; the tool must follow the navigation order.
        _entityServiceMock.Register(parent, second, first);
        SetUpChildren(parentKey, firstKey, secondKey);

        // Act
        var result = await _tool.ExecuteAsync(new GetUmbracoContentChildrenArgs(parentKey), CancellationToken.None);

        // Assert
        var childrenResult = result.ShouldBeOfType<GetUmbracoContentChildrenResult>();
        childrenResult.Success.ShouldBeTrue();
        childrenResult.Children.Select(c => c.Key).ShouldBe([firstKey, secondKey]);
        childrenResult.Children.ShouldAllBe(c => !c.IsPublished && c.Url == null);
    }

    [Fact]
    public async Task ExecuteAsync_WithContentTypeFilter_ReturnsOnlyMatchingChildren()
    {
        // Arrange
        var parentKey = Guid.NewGuid();
        var postKey = Guid.NewGuid();
        var otherKey = Guid.NewGuid();
        var parent = TestDocumentEntities.Create(parentKey, "Blog", "-1,1100");
        var post = TestDocumentEntities.Create(postKey, "Post", "-1,1100,1101", contentTypeAlias: "blogPost");
        var other = TestDocumentEntities.Create(otherKey, "About", "-1,1100,1102", contentTypeAlias: "page");
        _entityServiceMock.Register(parent, post, other);
        SetUpChildren(parentKey, postKey, otherKey);

        // Act
        var result = await _tool.ExecuteAsync(new GetUmbracoContentChildrenArgs(parentKey, "BLOGPOST"), CancellationToken.None);

        // Assert
        var childrenResult = result.ShouldBeOfType<GetUmbracoContentChildrenResult>();
        childrenResult.Children.Select(c => c.Key).ShouldBe([postKey]);
        childrenResult.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task ExecuteAsync_RootPageTheUserCannotSee_IsNotListed()
    {
        // Arrange: a start-node user sees one root branch only.
        var visibleKey = Guid.NewGuid();
        var hiddenKey = Guid.NewGuid();
        var visible = TestDocumentEntities.Create(visibleKey, "Mine", "-1,1100");
        var hidden = TestDocumentEntities.Create(hiddenKey, "Not mine", "-1,1200");
        _entityServiceMock.Register(visible, hidden);
        SetUpRoots(visibleKey, hiddenKey);
        _readAuthorizerMock.Setup(x => x.CanSeeContentInTreeAsync(hiddenKey, "-1,1200")).ReturnsAsync(false);

        // Act
        var result = await _tool.ExecuteAsync(new GetUmbracoContentChildrenArgs(Guid.Empty), CancellationToken.None);

        // Assert
        var childrenResult = result.ShouldBeOfType<GetUmbracoContentChildrenResult>();
        childrenResult.Children.Select(c => c.Key).ShouldBe([visibleKey]);
        childrenResult.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task ExecuteAsync_ChildTheUserCannotSee_IsNotListed()
    {
        // Arrange
        var parentKey = Guid.NewGuid();
        var visibleKey = Guid.NewGuid();
        var hiddenKey = Guid.NewGuid();
        var parent = TestDocumentEntities.Create(parentKey, "Section", "-1,1100");
        var visible = TestDocumentEntities.Create(visibleKey, "Mine", "-1,1100,1101");
        var hidden = TestDocumentEntities.Create(hiddenKey, "Not mine", "-1,1100,1102");
        _entityServiceMock.Register(parent, visible, hidden);
        SetUpChildren(parentKey, visibleKey, hiddenKey);
        _readAuthorizerMock.Setup(x => x.CanSeeContentInTreeAsync(hiddenKey, "-1,1100,1102")).ReturnsAsync(false);

        // Act
        var result = await _tool.ExecuteAsync(new GetUmbracoContentChildrenArgs(parentKey), CancellationToken.None);

        // Assert
        var childrenResult = result.ShouldBeOfType<GetUmbracoContentChildrenResult>();
        childrenResult.Children.Select(c => c.Key).ShouldBe([visibleKey]);
    }

    [Fact]
    public async Task ExecuteAsync_WithNonExistentParent_ReturnsNotFound()
    {
        // Arrange
        var parentKey = Guid.NewGuid();
        _entityServiceMock.Setup(x => x.Get(parentKey, UmbracoObjectTypes.Document)).Returns((IEntitySlim?)null);

        // Act
        var result = await _tool.ExecuteAsync(new GetUmbracoContentChildrenArgs(parentKey), CancellationToken.None);

        // Assert
        var childrenResult = result.ShouldBeOfType<GetUmbracoContentChildrenResult>();
        childrenResult.Success.ShouldBeFalse();
        childrenResult.Message.ShouldContain("not found");
        childrenResult.Message.ShouldNotContain("published");
    }

    [Fact]
    public async Task ExecuteAsync_ParentInTheRecycleBin_ReturnsNotFound()
    {
        // Arrange: the navigation structure doesn't hold trashed documents.
        var parentKey = Guid.NewGuid();
        var parent = TestDocumentEntities.Create(parentKey, "Deleted", "-1,-20,1100");
        _entityServiceMock.Register(parent);
        IEnumerable<Guid> none = [];
        _navigationMock.Setup(x => x.TryGetChildrenKeys(parentKey, out none)).Returns(false);

        // Act
        var result = await _tool.ExecuteAsync(new GetUmbracoContentChildrenArgs(parentKey), CancellationToken.None);

        // Assert
        var childrenResult = result.ShouldBeOfType<GetUmbracoContentChildrenResult>();
        childrenResult.Success.ShouldBeFalse();
        childrenResult.Message.ShouldContain("not found");
    }

    private static readonly Dictionary<string, string> DanishName = new() { ["en-US"] = "Draft home", ["da-DK"] = "Kladde forside" };

    [Fact]
    public async Task ExecuteAsync_WithCulture_ReturnsTheNameInThatCulture()
    {
        // Arrange: a draft variant page, named differently per culture.
        var key = Guid.NewGuid();
        _entityServiceMock.Register(TestDocumentEntities.Create(key, "Draft home", "-1,1100", published: false, cultureNames: DanishName));
        SetUpRoots(key);

        // Act
        var result = await _tool.ExecuteAsync(new GetUmbracoContentChildrenArgs(Guid.Empty) { Culture = "da-DK" }, CancellationToken.None);

        // Assert
        result.ShouldBeOfType<GetUmbracoContentChildrenResult>().Children.ShouldHaveSingleItem().Name.ShouldBe("Kladde forside");
    }

    [Fact]
    public async Task ExecuteAsync_WithoutCulture_FollowsTheAmbientCulture()
    {
        // Arrange
        var key = Guid.NewGuid();
        _entityServiceMock.Register(TestDocumentEntities.Create(key, "Draft home", "-1,1100", published: false, cultureNames: DanishName));
        SetUpRoots(key);
        _variationContextAccessor.VariationContext = new VariationContext("da-DK");

        // Act
        var result = await _tool.ExecuteAsync(new GetUmbracoContentChildrenArgs(Guid.Empty), CancellationToken.None);

        // Assert
        result.ShouldBeOfType<GetUmbracoContentChildrenResult>().Children.ShouldHaveSingleItem().Name.ShouldBe("Kladde forside");
    }

    [Fact]
    public async Task ExecuteAsync_WithACultureThePageLacks_FallsBackToTheDefaultName()
    {
        // Arrange
        var key = Guid.NewGuid();
        _entityServiceMock.Register(TestDocumentEntities.Create(key, "Draft home", "-1,1100", published: false, cultureNames: DanishName));
        SetUpRoots(key);

        // Act
        var result = await _tool.ExecuteAsync(new GetUmbracoContentChildrenArgs(Guid.Empty) { Culture = "sv-SE" }, CancellationToken.None);

        // Assert
        result.ShouldBeOfType<GetUmbracoContentChildrenResult>().Children.ShouldHaveSingleItem().Name.ShouldBe("Draft home");
    }

    [Fact]
    public async Task ExecuteAsync_RequestedCulture_WinsOverTheAmbientCulture()
    {
        // Arrange
        var key = Guid.NewGuid();
        _entityServiceMock.Register(TestDocumentEntities.Create(key, "Draft home", "-1,1100", published: false, cultureNames: DanishName));
        SetUpRoots(key);
        _variationContextAccessor.VariationContext = new VariationContext("da-DK");

        // Act
        var result = await _tool.ExecuteAsync(new GetUmbracoContentChildrenArgs(Guid.Empty) { Culture = "en-US" }, CancellationToken.None);

        // Assert
        result.ShouldBeOfType<GetUmbracoContentChildrenResult>().Children.ShouldHaveSingleItem().Name.ShouldBe("Draft home");
    }

    [Fact]
    public async Task ExecuteAsync_PublishedPageNotPublishedInTheRequestedCulture_ReportsUnpublishedWithoutUrl()
    {
        // Arrange: published in en-US only.
        var key = Guid.NewGuid();
        _entityServiceMock.Register(TestDocumentEntities.Create(
            key, "Home", "-1,1100", published: true, cultureNames: DanishName, publishedCultures: ["en-US"]));
        SetUpRoots(key);

        // Act
        var result = await _tool.ExecuteAsync(new GetUmbracoContentChildrenArgs(Guid.Empty) { Culture = "da-DK" }, CancellationToken.None);

        // Assert
        var item = result.ShouldBeOfType<GetUmbracoContentChildrenResult>().Children.ShouldHaveSingleItem();
        item.IsPublished.ShouldBeFalse();
        item.Url.ShouldBeNull();
        _contentCacheMock.Verify(x => x.GetById(key), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_PublishedChildWithSavedEdits_ReportsUnpublishedChanges()
    {
        // Arrange
        var key = Guid.NewGuid();
        _entityServiceMock.Register(TestDocumentEntities.Create(key, "Live", "-1,1100", published: true, edited: true));
        SetUpRoots(key);

        // Act
        var result = await _tool.ExecuteAsync(new GetUmbracoContentChildrenArgs(Guid.Empty), CancellationToken.None);

        // Assert
        var item = result.ShouldBeOfType<GetUmbracoContentChildrenResult>().Children.ShouldHaveSingleItem();
        item.IsPublished.ShouldBeTrue();
        item.HasUnpublishedChanges.ShouldBeTrue();
    }

    [Fact]
    public async Task ExecuteAsync_DraftChildNeverPublished_HasNoUnpublishedChanges()
    {
        // Arrange: a draft is edited, but "unpublished changes" only means changes on top of a published version.
        var key = Guid.NewGuid();
        _entityServiceMock.Register(TestDocumentEntities.Create(key, "Draft", "-1,1100", published: false, edited: true));
        SetUpRoots(key);

        // Act
        var result = await _tool.ExecuteAsync(new GetUmbracoContentChildrenArgs(Guid.Empty), CancellationToken.None);

        // Assert
        result.ShouldBeOfType<GetUmbracoContentChildrenResult>().Children.ShouldHaveSingleItem()
            .HasUnpublishedChanges.ShouldBeFalse();
    }

    [Fact]
    public async Task ExecuteAsync_ResolvesUrlsFromThePublishedCacheForPublishedChildrenOnly()
    {
        // Arrange. Url() itself needs the CMS static service provider, so this checks which items are
        // looked up in the published cache (the URL source), not the URL string.
        var publishedKey = Guid.NewGuid();
        var draftKey = Guid.NewGuid();
        _entityServiceMock.Register(
            TestDocumentEntities.Create(publishedKey, "Live", "-1,1100", published: true, edited: false),
            TestDocumentEntities.Create(draftKey, "Draft", "-1,1101", published: false));
        SetUpRoots(publishedKey, draftKey);

        // Act
        var result = await _tool.ExecuteAsync(new GetUmbracoContentChildrenArgs(Guid.Empty), CancellationToken.None);

        // Assert
        var items = result.ShouldBeOfType<GetUmbracoContentChildrenResult>().Children;
        items.Single(c => c.Key == draftKey).Url.ShouldBeNull();
        _contentCacheMock.Verify(x => x.GetById(publishedKey), Times.Once);
        _contentCacheMock.Verify(x => x.GetById(draftKey), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_ParentTheUserCannotSee_ReturnsNotFound()
    {
        // Arrange: a parent outside the user's start node.
        var parentKey = Guid.NewGuid();
        var childKey = Guid.NewGuid();
        var parent = TestDocumentEntities.Create(parentKey, "Outside", "-1,1200");
        var child = TestDocumentEntities.Create(childKey, "Child", "-1,1200,1201");
        _entityServiceMock.Register(parent, child);
        SetUpChildren(parentKey, childKey);
        _readAuthorizerMock.Setup(x => x.CanSeeContentInTreeAsync(parentKey, "-1,1200")).ReturnsAsync(false);

        // Act
        var result = await _tool.ExecuteAsync(new GetUmbracoContentChildrenArgs(parentKey), CancellationToken.None);

        // Assert
        var childrenResult = result.ShouldBeOfType<GetUmbracoContentChildrenResult>();
        childrenResult.Success.ShouldBeFalse();
        childrenResult.Children.ShouldBeEmpty();
        childrenResult.Message.ShouldContain("not found");
    }

    [Fact]
    public void Description_ReturnsNonEmptyString()
    {
        // Act
        var description = _tool.Description;

        // Assert
        description.ShouldNotBeNullOrWhiteSpace();
        description.ShouldContain("child");
        description.ShouldContain("root");
    }
}
