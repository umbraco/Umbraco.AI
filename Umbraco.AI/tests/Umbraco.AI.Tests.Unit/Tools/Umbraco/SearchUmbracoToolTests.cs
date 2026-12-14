using Moq;

using Shouldly;

using Umbraco.AI.Core.Tools;
using Umbraco.AI.Core.Tools.Umbraco;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Entities;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Search;
using Umbraco.Cms.Core.Search.Querying;
using Umbraco.Cms.Core.Search.Querying.Faceting;
using Umbraco.Cms.Core.Search.Querying.Filtering;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Web;

namespace Umbraco.AI.Tests.Unit.Tools.Umbraco;

public class SearchUmbracoToolTests
{
    private const string ContentIndex = "Umb_Content";
    private const string MediaIndex = "Umb_Media";

    private readonly Mock<ISearcherResolver> _searcherResolverMock = new();
    private readonly Mock<ISearcher> _searcherMock = new();
    private readonly Mock<ILanguageService> _languageServiceMock = new();
    private readonly Mock<IUmbracoContextFactory> _umbracoContextFactoryMock = new();
    private readonly Mock<IBackOfficeSecurityAccessor> _backOfficeSecurityAccessorMock = new();
    private readonly Mock<IUmbracoReadAuthorizer> _readAuthorizerMock = TestReadAuthorizers.AllowAll();
    private readonly Mock<IEntityService> _entityServiceMock = new();
    private readonly Mock<IPublishedContentCache> _contentCacheMock = new();
    private readonly CultureVariantContentTestSupport.FakeVariationContextAccessor _variationContextAccessor = new();
    private readonly IAITool _tool;

    public SearchUmbracoToolTests()
    {
        _searcherResolverMock.Setup(x => x.GetSearcher(It.IsAny<string>())).Returns(_searcherMock.Object);
        _searcherMock
            .Setup(x => x.SearchAsync(
                It.IsAny<string>(),
                It.IsAny<string?>(),
                It.IsAny<IEnumerable<Filter>?>(),
                It.IsAny<IEnumerable<Facet>?>(),
                It.IsAny<IEnumerable<global::Umbraco.Cms.Core.Search.Querying.Sorting.Sorter>?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<AccessContext?>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SearchResult(0, [], []));

        SetLanguages("en-US");
        var umbracoContext = new Mock<IUmbracoContext>();
        umbracoContext.Setup(x => x.Content).Returns(_contentCacheMock.Object);
        _umbracoContextFactoryMock
            .Setup(x => x.EnsureUmbracoContext())
            .Returns(new UmbracoContextReference(
                umbracoContext.Object,
                false,
                Mock.Of<IUmbracoContextAccessor>()));
        SetActingUser(allowedSections: ["content"]);

        _tool = new SearchUmbracoTool(
            _searcherResolverMock.Object,
            _languageServiceMock.Object,
            _umbracoContextFactoryMock.Object,
            _backOfficeSecurityAccessorMock.Object,
            _readAuthorizerMock.Object,
            _entityServiceMock.Object,
            _variationContextAccessor);
    }

    [Fact]
    public async Task ExecuteAsync_WithEmptyQuery_ReturnsError()
    {
        // Arrange
        var args = new SearchUmbracoArgs("", "all", null, 10);

        // Act
        var result = await _tool.ExecuteAsync(args, CancellationToken.None);

        // Assert
        var searchResult = result.ShouldBeOfType<SearchUmbracoResult>();
        searchResult.Success.ShouldBeFalse();
        searchResult.Message.ShouldNotBeNullOrEmpty();
        searchResult.Results.ShouldBeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_WithNullQuery_ReturnsError()
    {
        // Arrange
        var args = new SearchUmbracoArgs(null!, "all", null, 10);

        // Act
        var result = await _tool.ExecuteAsync(args, CancellationToken.None);

        // Assert
        var searchResult = result.ShouldBeOfType<SearchUmbracoResult>();
        searchResult.Success.ShouldBeFalse();
        searchResult.Message.ShouldContain("empty");
    }

    [Fact]
    public async Task ExecuteAsync_WithInvalidTypeFilter_ReturnsError()
    {
        // Arrange
        var args = new SearchUmbracoArgs("test", "invalid-type", null, 10);

        // Act
        var result = await _tool.ExecuteAsync(args, CancellationToken.None);

        // Assert
        var searchResult = result.ShouldBeOfType<SearchUmbracoResult>();
        searchResult.Success.ShouldBeFalse();
        searchResult.Message.ShouldContain("Invalid type filter");
    }

    [Theory]
    [InlineData("content")]
    [InlineData("media")]
    [InlineData("all")]
    public async Task ExecuteAsync_WithNoSearcherForTheIndex_ReturnsIndexNotAvailable(string typeFilter)
    {
        // Arrange
        _searcherResolverMock.Setup(x => x.GetSearcher(It.IsAny<string>())).Returns((ISearcher?)null);

        // Act
        var result = await _tool.ExecuteAsync(new SearchUmbracoArgs("test", typeFilter, null, 10), CancellationToken.None);

        // Assert
        var searchResult = result.ShouldBeOfType<SearchUmbracoResult>();
        searchResult.Success.ShouldBeFalse();
        searchResult.Message.ShouldContain("index");
        searchResult.Message.ShouldContain("not available");
    }

    [Fact]
    public async Task ExecuteAsync_WithNoActingUser_ReturnsError_WithoutSearching()
    {
        // Arrange — the index exists, but nobody is signed in (e.g. a background run with no user).
        _backOfficeSecurityAccessorMock.SetupGet(x => x.BackOfficeSecurity).Returns((IBackOfficeSecurity?)null);

        // Act
        var result = await _tool.ExecuteAsync(new SearchUmbracoArgs("test", "all", null, 10), CancellationToken.None);

        // Assert
        var searchResult = result.ShouldBeOfType<SearchUmbracoResult>();
        searchResult.Success.ShouldBeFalse();
        searchResult.Results.ShouldBeEmpty();
        VerifySearchedIndexes();
    }

    [Theory]
    [InlineData("content", new[] { ContentIndex })]
    [InlineData("media", new[] { MediaIndex })]
    [InlineData("all", new[] { ContentIndex, MediaIndex })]
    public async Task ExecuteAsync_SearchesTheIndexesForTheTypeFilter(string typeFilter, string[] expectedIndexes)
    {
        // Act
        var result = await _tool.ExecuteAsync(new SearchUmbracoArgs("test", typeFilter, null, 10), CancellationToken.None);

        // Assert
        result.ShouldBeOfType<SearchUmbracoResult>().Success.ShouldBeTrue();
        VerifySearchedIndexes(expectedIndexes);
    }

    [Fact]
    public async Task ExecuteAsync_SendsTheQueryTextAsIs()
    {
        // Act
        await _tool.ExecuteAsync(new SearchUmbracoArgs("contact form", "content", null, 10), CancellationToken.None);

        // Assert
        _searcherMock.Verify(
            x => x.SearchAsync(ContentIndex, "contact form", It.IsAny<IEnumerable<Filter>?>(), null, null, It.IsAny<string?>(), null, It.IsAny<AccessContext?>(), 0, It.IsAny<int>(), 0, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_WithTags_FiltersOnAnyOfTheTags()
    {
        // Arrange
        IEnumerable<Filter>? captured = null;
        _searcherMock
            .Setup(x => x.SearchAsync(
                It.IsAny<string>(),
                It.IsAny<string?>(),
                It.IsAny<IEnumerable<Filter>?>(),
                It.IsAny<IEnumerable<Facet>?>(),
                It.IsAny<IEnumerable<global::Umbraco.Cms.Core.Search.Querying.Sorting.Sorter>?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<AccessContext?>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .Callback<string, string?, IEnumerable<Filter>?, IEnumerable<Facet>?, IEnumerable<global::Umbraco.Cms.Core.Search.Querying.Sorting.Sorter>?, string?, string?, AccessContext?, int, int, int, CancellationToken>(
                (_, _, filters, _, _, _, _, _, _, _, _, _) => captured = filters)
            .ReturnsAsync(new SearchResult(0, [], []));

        // Act
        await _tool.ExecuteAsync(new SearchUmbracoArgs("test", "content", ["news", "blog"], 10), CancellationToken.None);

        // Assert
        var filter = captured.ShouldNotBeNull().OfType<KeywordFilter>().Where(f => f.FieldName == "Umb_Tags").ShouldHaveSingleItem();
        filter.Values.ShouldBe(["news", "blog"]);
        filter.Negate.ShouldBeFalse();
    }

    [Theory]
    [InlineData(5, 25)]
    [InlineData(10, 50)]
    [InlineData(50, 250)]
    [InlineData(100, 250)] // Capped at 50 results, so at most 250 candidates
    [InlineData(null, 50)] // Defaults to 10 results
    public async Task ExecuteAsync_WithMaxResults_FetchesCappedCandidates(int? maxResults, int expectedTake)
    {
        // Act
        await _tool.ExecuteAsync(new SearchUmbracoArgs("test", "content", null, maxResults), CancellationToken.None);

        // Assert
        _searcherMock.Verify(
            x => x.SearchAsync(ContentIndex, It.IsAny<string?>(), It.IsAny<IEnumerable<Filter>?>(), It.IsAny<IEnumerable<Facet>?>(), It.IsAny<IEnumerable<global::Umbraco.Cms.Core.Search.Querying.Sorting.Sorter>?>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<AccessContext?>(), 0, expectedTake, 0, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_SearchesEveryCulture()
    {
        // Arrange
        SetLanguages("en-US", "da-DK");

        // Act
        await _tool.ExecuteAsync(new SearchUmbracoArgs("test", "content", null, 10), CancellationToken.None);

        // Assert
        foreach (var culture in new[] { "en-US", "da-DK" })
        {
            _searcherMock.Verify(
                x => x.SearchAsync(ContentIndex, It.IsAny<string?>(), It.IsAny<IEnumerable<Filter>?>(), It.IsAny<IEnumerable<Facet>?>(), It.IsAny<IEnumerable<global::Umbraco.Cms.Core.Search.Querying.Sorting.Sorter>?>(), culture, It.IsAny<string?>(), It.IsAny<AccessContext?>(), 0, It.IsAny<int>(), 0, It.IsAny<CancellationToken>()),
                Times.Once);
        }
    }

    [Theory]
    [InlineData("content", "0f582a79-1e41-4cf0-bfa0-76340651891a")]
    [InlineData("media", "bf7c7cbc-952f-4518-97a2-69e9c7b33842")]
    public async Task ExecuteAsync_FiltersOutTheRecycleBin(string typeFilter, string recycleBinKey)
    {
        // Arrange
        IEnumerable<Filter>? captured = null;
        _searcherMock
            .Setup(x => x.SearchAsync(
                It.IsAny<string>(),
                It.IsAny<string?>(),
                It.IsAny<IEnumerable<Filter>?>(),
                It.IsAny<IEnumerable<Facet>?>(),
                It.IsAny<IEnumerable<global::Umbraco.Cms.Core.Search.Querying.Sorting.Sorter>?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<AccessContext?>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .Callback<string, string?, IEnumerable<Filter>?, IEnumerable<Facet>?, IEnumerable<global::Umbraco.Cms.Core.Search.Querying.Sorting.Sorter>?, string?, string?, AccessContext?, int, int, int, CancellationToken>(
                (_, _, filters, _, _, _, _, _, _, _, _, _) => captured = filters)
            .ReturnsAsync(new SearchResult(0, [], []));

        // Act
        await _tool.ExecuteAsync(new SearchUmbracoArgs("home", typeFilter, null, 10), CancellationToken.None);

        // Assert
        var filter = captured.ShouldNotBeNull().ShouldHaveSingleItem().ShouldBeOfType<KeywordFilter>();
        filter.FieldName.ShouldBe("Umb_PathIds");
        filter.Values.ShouldBe([recycleBinKey]);
        filter.Negate.ShouldBeTrue();
    }

    [Fact]
    public async Task ExecuteAsync_DraftPageAtTheRoot_IsFoundWithoutUrl()
    {
        // Arrange
        var key = Guid.NewGuid();
        SetHits(key);
        SetUpEntities(TestDocumentEntities.Create(key, "Draft home", "-1,1100", published: false, id: 1100));

        // Act
        var result = await _tool.ExecuteAsync(new SearchUmbracoArgs("home", "content"), CancellationToken.None);

        // Assert
        var item = result.ShouldBeOfType<SearchUmbracoResult>().Results.ShouldHaveSingleItem();
        item.Id.ShouldBe(key);
        item.IsPublished.ShouldBeFalse();
        item.Url.ShouldBeNull();
        item.Path.ShouldBe("Draft home");
        _contentCacheMock.Verify(x => x.GetById(It.IsAny<Guid>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_DraftChild_IsFoundWithBreadcrumbFromEntityNames()
    {
        // Arrange
        var parentKey = Guid.NewGuid();
        var childKey = Guid.NewGuid();
        SetHits(childKey);
        SetUpEntities(
            TestDocumentEntities.Create(parentKey, "Blog", "-1,1100", published: false, id: 1100),
            TestDocumentEntities.Create(childKey, "Draft post", "-1,1100,1101", published: false, id: 1101));

        // Act
        var result = await _tool.ExecuteAsync(new SearchUmbracoArgs("post", "content"), CancellationToken.None);

        // Assert
        var item = result.ShouldBeOfType<SearchUmbracoResult>().Results.ShouldHaveSingleItem();
        item.Id.ShouldBe(childKey);
        item.Path.ShouldBe("Blog > Draft post");
        item.Metadata["Level"].ShouldBe(2);
    }

    private static readonly Dictionary<string, string> PostNames = new() { ["en-US"] = "Draft post", ["da-DK"] = "Kladde indlaeg" };
    private static readonly Dictionary<string, string> BlogNames = new() { ["en-US"] = "Blog", ["da-DK"] = "Blogg" };

    private void SetUpVariantDraftHit()
    {
        var postKey = Guid.NewGuid();
        SetHits(postKey);
        SetUpEntities(
            TestDocumentEntities.Create(Guid.NewGuid(), "Blog", "-1,1100", published: false, id: 1100, cultureNames: BlogNames),
            TestDocumentEntities.Create(postKey, "Draft post", "-1,1100,1101", published: false, id: 1101, cultureNames: PostNames));
    }

    [Fact]
    public async Task ExecuteAsync_WithCulture_ReturnsNameAndBreadcrumbInThatCulture()
    {
        // Arrange
        SetUpVariantDraftHit();

        // Act
        var result = await _tool.ExecuteAsync(new SearchUmbracoArgs("post") { Culture = "da-DK" }, CancellationToken.None);

        // Assert
        var item = result.ShouldBeOfType<SearchUmbracoResult>().Results.ShouldHaveSingleItem();
        item.Name.ShouldBe("Kladde indlaeg");
        item.Path.ShouldBe("Blogg > Kladde indlaeg");
    }

    [Fact]
    public async Task ExecuteAsync_WithoutCulture_FollowsTheAmbientCulture()
    {
        // Arrange
        SetUpVariantDraftHit();
        _variationContextAccessor.VariationContext = new VariationContext("da-DK");

        // Act
        var result = await _tool.ExecuteAsync(new SearchUmbracoArgs("post"), CancellationToken.None);

        // Assert
        result.ShouldBeOfType<SearchUmbracoResult>().Results.ShouldHaveSingleItem().Name.ShouldBe("Kladde indlaeg");
    }

    [Fact]
    public async Task ExecuteAsync_WithACultureThePageLacks_FallsBackToTheDefaultName()
    {
        // Arrange
        SetUpVariantDraftHit();

        // Act
        var result = await _tool.ExecuteAsync(new SearchUmbracoArgs("post") { Culture = "sv-SE" }, CancellationToken.None);

        // Assert
        var item = result.ShouldBeOfType<SearchUmbracoResult>().Results.ShouldHaveSingleItem();
        item.Name.ShouldBe("Draft post");
        item.Path.ShouldBe("Blog > Draft post");
    }

    [Fact]
    public async Task ExecuteAsync_HitOutsideTheUsersStartNode_IsNotReturned()
    {
        // Arrange
        var visibleKey = Guid.NewGuid();
        var hiddenKey = Guid.NewGuid();
        SetHits(visibleKey, hiddenKey);
        SetUpEntities(
            TestDocumentEntities.Create(visibleKey, "Mine", "-1,1100", id: 1100),
            TestDocumentEntities.Create(hiddenKey, "Not mine", "-1,1200", id: 1200));
        _readAuthorizerMock.Setup(x => x.CanSeeContentInTreeAsync(hiddenKey, "-1,1200")).ReturnsAsync(false);

        // Act
        var result = await _tool.ExecuteAsync(new SearchUmbracoArgs("x", "content"), CancellationToken.None);

        // Assert
        result.ShouldBeOfType<SearchUmbracoResult>().Results.Select(r => r.Id).ShouldBe([visibleKey]);
    }

    [Fact]
    public async Task ExecuteAsync_TrashedHit_IsNotReturned()
    {
        // Arrange: the entity is in the recycle bin even if the index still returned it.
        var key = Guid.NewGuid();
        SetHits(key);
        var trashed = new Mock<IDocumentEntitySlim>();
        trashed.SetupGet(x => x.Id).Returns(1100);
        trashed.SetupGet(x => x.Key).Returns(key);
        trashed.SetupGet(x => x.Path).Returns("-1,-20,1100");
        trashed.SetupGet(x => x.Trashed).Returns(true);
        SetUpEntities(trashed.Object);

        // Act
        var result = await _tool.ExecuteAsync(new SearchUmbracoArgs("x", "content"), CancellationToken.None);

        // Assert
        result.ShouldBeOfType<SearchUmbracoResult>().Results.ShouldBeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_PublishedHit_LooksUpItsUrlInThePublishedCache()
    {
        // Arrange. Url() needs the CMS static service provider, so this checks the cache is the URL source.
        var key = Guid.NewGuid();
        SetHits(key);
        SetUpEntities(TestDocumentEntities.Create(key, "Live", "-1,1100", published: true, edited: true, id: 1100));

        // Act
        var result = await _tool.ExecuteAsync(new SearchUmbracoArgs("live", "content"), CancellationToken.None);

        // Assert
        var item = result.ShouldBeOfType<SearchUmbracoResult>().Results.ShouldHaveSingleItem();
        item.IsPublished.ShouldBeTrue();
        item.HasUnpublishedChanges.ShouldBeTrue();
        _contentCacheMock.Verify(x => x.GetById(key), Times.Once);
    }

    [Fact]
    public void Description_ReturnsNonEmptyString()
    {
        // Act
        var description = _tool.Description;

        // Assert
        description.ShouldNotBeNullOrWhiteSpace();
        description.ShouldContain("Search");
        description.ShouldContain("content");
        description.ShouldContain("media");
    }

    private void SetHits(params Guid[] keys)
    {
        var documents = keys.Select(k => new Document(k, UmbracoObjectTypes.Document)).ToArray();
        _searcherMock
            .Setup(x => x.SearchAsync(
                ContentIndex,
                It.IsAny<string?>(),
                It.IsAny<IEnumerable<Filter>?>(),
                It.IsAny<IEnumerable<Facet>?>(),
                It.IsAny<IEnumerable<global::Umbraco.Cms.Core.Search.Querying.Sorting.Sorter>?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<AccessContext?>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SearchResult(documents.Length, documents, []));
    }

    private void SetUpEntities(params IDocumentEntitySlim[] entities)
    {
        _entityServiceMock
            .Setup(x => x.GetAll(UmbracoObjectTypes.Document, It.IsAny<Guid[]>()))
            .Returns((UmbracoObjectTypes _, Guid[] keys) => entities.Where(e => keys.Contains(e.Key)));
        _entityServiceMock
            .Setup(x => x.GetAll(UmbracoObjectTypes.Document, It.IsAny<int[]>()))
            .Returns((UmbracoObjectTypes _, int[] ids) => entities.Where(e => ids.Contains(e.Id)));
    }

    private void SetLanguages(params string[] isoCodes)
    {
        var languages = isoCodes
            .Select(code =>
            {
                var language = new Mock<ILanguage>();
                language.SetupGet(x => x.IsoCode).Returns(code);
                return language.Object;
            })
            .ToArray();
        _languageServiceMock.Setup(x => x.GetAllAsync()).ReturnsAsync(languages);
    }

    private void SetActingUser(string[] allowedSections)
    {
        var user = new Mock<IUser>();
        user.SetupGet(x => x.AllowedSections).Returns(allowedSections);
        var security = new Mock<IBackOfficeSecurity>();
        security.SetupGet(x => x.CurrentUser).Returns(user.Object);
        _backOfficeSecurityAccessorMock.SetupGet(x => x.BackOfficeSecurity).Returns(security.Object);
    }

    private void VerifySearchedIndexes(params string[] expectedIndexes)
    {
        foreach (var index in new[] { ContentIndex, MediaIndex })
        {
            _searcherMock.Verify(
                x => x.SearchAsync(index, It.IsAny<string?>(), It.IsAny<IEnumerable<Filter>?>(), It.IsAny<IEnumerable<Facet>?>(), It.IsAny<IEnumerable<global::Umbraco.Cms.Core.Search.Querying.Sorting.Sorter>?>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<AccessContext?>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>()),
                expectedIndexes.Contains(index) ? Times.AtLeastOnce() : Times.Never());
        }
    }
}
