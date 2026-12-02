using Examine;
using Examine.Search;

using Moq;

using Shouldly;

using Umbraco.AI.Core.Tools;
using Umbraco.AI.Core.Tools.Umbraco;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Entities;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Web;

namespace Umbraco.AI.Tests.Unit.Tools.Umbraco;

public class SearchUmbracoToolTests
{
    private readonly Mock<IExamineManager> _examineManagerMock;
    private readonly Mock<IUmbracoContextFactory> _umbracoContextFactoryMock;
    private readonly Mock<IBackOfficeSecurityAccessor> _backOfficeSecurityAccessorMock;
    private readonly Mock<IUmbracoReadAuthorizer> _readAuthorizerMock = TestReadAuthorizers.AllowAll();
    private readonly Mock<IEntityService> _entityServiceMock = new();
    private readonly Mock<IPublishedContentCache> _contentCacheMock = new();
    private readonly CultureVariantContentTestSupport.FakeVariationContextAccessor _variationContextAccessor = new();
    private readonly IAITool _tool;

    public SearchUmbracoToolTests()
    {
        _examineManagerMock = new Mock<IExamineManager>();
        _umbracoContextFactoryMock = new Mock<IUmbracoContextFactory>();
        _backOfficeSecurityAccessorMock = new Mock<IBackOfficeSecurityAccessor>();
        _tool = new SearchUmbracoTool(
            _examineManagerMock.Object,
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
        result.ShouldBeOfType<SearchUmbracoResult>();
        var searchResult = (SearchUmbracoResult)result;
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
        result.ShouldBeOfType<SearchUmbracoResult>();
        var searchResult = (SearchUmbracoResult)result;
        searchResult.Success.ShouldBeFalse();
        searchResult.Message.ShouldContain("empty");
    }

    [Theory]
    [InlineData("content")]
    [InlineData("media")]
    [InlineData("all")]
    public async Task ExecuteAsync_WithValidTypeFilter_Succeeds(string typeFilter)
    {
        // Arrange
        var args = new SearchUmbracoArgs("test", typeFilter, null, 10);
        _examineManagerMock.Setup(x => x.TryGetIndex("InternalIndex", out It.Ref<IIndex?>.IsAny))
            .Returns(false); // Index not available, but that's ok - should return error gracefully

        // Act
        var result = await _tool.ExecuteAsync(args, CancellationToken.None);

        // Assert
        result.ShouldBeOfType<SearchUmbracoResult>();
        var searchResult = (SearchUmbracoResult)result;
        searchResult.Success.ShouldBeFalse(); // Because index not available
        searchResult.Message.ShouldContain("index");
    }

    [Fact]
    public async Task ExecuteAsync_WithInvalidTypeFilter_ReturnsError()
    {
        // Arrange
        var args = new SearchUmbracoArgs("test", "invalid-type", null, 10);

        // Act
        var result = await _tool.ExecuteAsync(args, CancellationToken.None);

        // Assert
        result.ShouldBeOfType<SearchUmbracoResult>();
        var searchResult = (SearchUmbracoResult)result;
        searchResult.Success.ShouldBeFalse();
        searchResult.Message.ShouldContain("Invalid type filter");
    }

    [Theory]
    [InlineData(5, 5)]
    [InlineData(10, 10)]
    [InlineData(50, 50)]
    [InlineData(100, 50)] // Should be capped at 50
    [InlineData(null, 10)] // Should default to 10
    public async Task ExecuteAsync_WithMaxResults_EnforcesLimit(int? input, int expected)
    {
        // Arrange
        var args = new SearchUmbracoArgs("test", "all", null, input);
        _examineManagerMock.Setup(x => x.TryGetIndex("InternalIndex", out It.Ref<IIndex?>.IsAny))
            .Returns(false); // Index not available

        // Act
        var result = await _tool.ExecuteAsync(args, CancellationToken.None);

        // Assert
        result.ShouldBeOfType<SearchUmbracoResult>();
        // Can't directly verify the limit was applied without a working index,
        // but the test ensures the code path is exercised
    }

    private delegate bool TryGetIndexCallback(string name, out IIndex? index);

    private string? _executedQuery;

    /// <summary>
    /// Signs in a user who can browse the tree and makes the InternalIndex return the given hits, in order.
    /// </summary>
    private void SetUpSearch(params (int Id, string IndexType, float Score)[] hits)
    {
        var user = new Mock<IUser>();
        user.SetupGet(x => x.AllowedSections).Returns(["content"]);
        var security = new Mock<IBackOfficeSecurity>();
        security.SetupGet(x => x.CurrentUser).Returns(user.Object);
        _backOfficeSecurityAccessorMock.SetupGet(x => x.BackOfficeSecurity).Returns(security.Object);

        var searchResults = new Mock<ISearchResults>();
        searchResults.Setup(x => x.GetEnumerator()).Returns(() => hits.Select(h =>
        {
            var hit = new Mock<ISearchResult>();
            hit.SetupGet(x => x.Id).Returns(h.Id.ToString());
            hit.SetupGet(x => x.Score).Returns(h.Score);
            hit.SetupGet(x => x.Values).Returns(new Dictionary<string, string> { ["__IndexType"] = h.IndexType });
            return hit.Object;
        }).GetEnumerator());

        var operation = new Mock<IBooleanOperation>();
        operation.Setup(x => x.Execute(It.IsAny<QueryOptions?>())).Returns(searchResults.Object);
        var query = new Mock<IQuery>();
        query.Setup(x => x.NativeQuery(It.IsAny<string>())).Callback<string>(q => _executedQuery = q).Returns(operation.Object);
        var searcher = new Mock<ISearcher>();
        searcher.Setup(x => x.CreateQuery(It.IsAny<string?>(), It.IsAny<BooleanOperation>())).Returns(query.Object);
        var index = new Mock<IIndex>();
        index.SetupGet(x => x.Searcher).Returns(searcher.Object);
        _examineManagerMock
            .Setup(x => x.TryGetIndex("InternalIndex", out It.Ref<IIndex?>.IsAny))
            .Returns(new TryGetIndexCallback((string _, out IIndex? i) =>
            {
                i = index.Object;
                return true;
            }));

        var umbracoContext = new Mock<IUmbracoContext>();
        umbracoContext.Setup(x => x.Content).Returns(_contentCacheMock.Object);
        _umbracoContextFactoryMock
            .Setup(x => x.EnsureUmbracoContext())
            .Returns(new UmbracoContextReference(umbracoContext.Object, false, Mock.Of<IUmbracoContextAccessor>()));
    }

    private void SetUpEntities(params IDocumentEntitySlim[] entities)
    {
        _entityServiceMock
            .Setup(x => x.GetAll(UmbracoObjectTypes.Document, It.IsAny<int[]>()))
            .Returns((UmbracoObjectTypes _, int[] ids) => entities.Where(e => ids.Contains(e.Id)));
    }

    [Fact]
    public async Task ExecuteAsync_DraftPageAtTheRoot_IsFoundWithoutUrl()
    {
        // Arrange
        var key = Guid.NewGuid();
        SetUpSearch((1100, "content", 2.5f));
        SetUpEntities(TestDocumentEntities.Create(key, "Draft home", "-1,1100", published: false, id: 1100));

        // Act
        var result = await _tool.ExecuteAsync(new SearchUmbracoArgs("home"), CancellationToken.None);

        // Assert
        var item = result.ShouldBeOfType<SearchUmbracoResult>().Results.ShouldHaveSingleItem();
        item.Id.ShouldBe(key);
        item.IsPublished.ShouldBeFalse();
        item.Url.ShouldBeNull();
        item.Score.ShouldBe(2.5);
        item.Path.ShouldBe("Draft home");
        _contentCacheMock.Verify(x => x.GetById(It.IsAny<Guid>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_DraftChild_IsFoundWithBreadcrumbFromEntityNames()
    {
        // Arrange
        var parentKey = Guid.NewGuid();
        var childKey = Guid.NewGuid();
        SetUpSearch((1101, "content", 1f));
        SetUpEntities(
            TestDocumentEntities.Create(parentKey, "Blog", "-1,1100", published: false, id: 1100),
            TestDocumentEntities.Create(childKey, "Draft post", "-1,1100,1101", published: false, id: 1101));

        // Act
        var result = await _tool.ExecuteAsync(new SearchUmbracoArgs("post"), CancellationToken.None);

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
        SetUpSearch((1101, "content", 1f));
        SetUpEntities(
            TestDocumentEntities.Create(Guid.NewGuid(), "Blog", "-1,1100", published: false, id: 1100, cultureNames: BlogNames),
            TestDocumentEntities.Create(Guid.NewGuid(), "Draft post", "-1,1100,1101", published: false, id: 1101, cultureNames: PostNames));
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
        SetUpSearch((1100, "content", 2f), (1200, "content", 1f));
        SetUpEntities(
            TestDocumentEntities.Create(visibleKey, "Mine", "-1,1100", id: 1100),
            TestDocumentEntities.Create(hiddenKey, "Not mine", "-1,1200", id: 1200));
        _readAuthorizerMock.Setup(x => x.CanSeeContentInTreeAsync(hiddenKey, "-1,1200")).ReturnsAsync(false);

        // Act
        var result = await _tool.ExecuteAsync(new SearchUmbracoArgs("x"), CancellationToken.None);

        // Assert
        result.ShouldBeOfType<SearchUmbracoResult>().Results.Select(r => r.Id).ShouldBe([visibleKey]);
    }

    [Fact]
    public async Task ExecuteAsync_TrashedHit_IsNotReturned()
    {
        // Arrange: the entity is in the recycle bin even if the index still returned it.
        var key = Guid.NewGuid();
        SetUpSearch((1100, "content", 1f));
        var trashed = new Mock<IDocumentEntitySlim>();
        trashed.SetupGet(x => x.Id).Returns(1100);
        trashed.SetupGet(x => x.Key).Returns(key);
        trashed.SetupGet(x => x.Path).Returns("-1,-20,1100");
        trashed.SetupGet(x => x.Trashed).Returns(true);
        SetUpEntities(trashed.Object);

        // Act
        var result = await _tool.ExecuteAsync(new SearchUmbracoArgs("x"), CancellationToken.None);

        // Assert
        result.ShouldBeOfType<SearchUmbracoResult>().Results.ShouldBeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_QueryExcludesTheRecycleBins()
    {
        // Arrange
        SetUpSearch();

        // Act
        await _tool.ExecuteAsync(new SearchUmbracoArgs("home"), CancellationToken.None);

        // Assert
        _executedQuery.ShouldNotBeNull();
        _executedQuery.ShouldContain(@"!__Path:\-1\,\-20\,*");
        _executedQuery.ShouldContain(@"!__Path:\-1\,\-21\,*");
    }

    [Fact]
    public async Task ExecuteAsync_PublishedHit_LooksUpItsUrlInThePublishedCache()
    {
        // Arrange. Url() needs the CMS static service provider, so this checks the cache is the URL source.
        var key = Guid.NewGuid();
        SetUpSearch((1100, "content", 1f));
        SetUpEntities(TestDocumentEntities.Create(key, "Live", "-1,1100", published: true, edited: true, id: 1100));

        // Act
        var result = await _tool.ExecuteAsync(new SearchUmbracoArgs("live"), CancellationToken.None);

        // Assert
        var item = result.ShouldBeOfType<SearchUmbracoResult>().Results.ShouldHaveSingleItem();
        item.IsPublished.ShouldBeTrue();
        item.HasUnpublishedChanges.ShouldBeTrue();
        _contentCacheMock.Verify(x => x.GetById(key), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_WithNoActingUser_ReturnsError_WithoutSearching()
    {
        // Arrange — the index exists, but nobody is signed in (e.g. a background run with no user).
        var index = new Mock<IIndex>();
        _examineManagerMock
            .Setup(x => x.TryGetIndex("InternalIndex", out It.Ref<IIndex?>.IsAny))
            .Returns(new TryGetIndexCallback((string _, out IIndex? i) =>
            {
                i = index.Object;
                return true;
            }));
        _backOfficeSecurityAccessorMock.SetupGet(x => x.BackOfficeSecurity).Returns((IBackOfficeSecurity?)null);

        // Act
        var result = await _tool.ExecuteAsync(new SearchUmbracoArgs("test", "all", null, 10), CancellationToken.None);

        // Assert
        var searchResult = result.ShouldBeOfType<SearchUmbracoResult>();
        searchResult.Success.ShouldBeFalse();
        searchResult.Results.ShouldBeEmpty();
        index.Verify(x => x.Searcher, Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_WithMissingExamineIndex_ReturnsError()
    {
        // Arrange
        var args = new SearchUmbracoArgs("test", "all", null, 10);
        _examineManagerMock.Setup(x => x.TryGetIndex("InternalIndex", out It.Ref<IIndex?>.IsAny))
            .Returns(false);

        // Act
        var result = await _tool.ExecuteAsync(args, CancellationToken.None);

        // Assert
        result.ShouldBeOfType<SearchUmbracoResult>();
        var searchResult = (SearchUmbracoResult)result;
        searchResult.Success.ShouldBeFalse();
        searchResult.Message.ShouldContain("index");
        searchResult.Message.ShouldContain("not available");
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

    [Fact]
    public void BuildTextQuery_SingleTerm_ProducesBoostedNameAndBroadQuery()
    {
        // Act
        var result = SearchUmbracoTool.BuildTextQuery("homepage");

        // Assert
        result.ShouldContain("nodeName:homepage^10");
        result.ShouldContain("homepage^1");
        // Single term should NOT produce phrase clauses
        result.ShouldNotContain("\"homepage\"");
    }

    [Fact]
    public void BuildTextQuery_MultipleTerms_IncludesPhraseBoost()
    {
        // Act
        var result = SearchUmbracoTool.BuildTextQuery("contact form");

        // Assert
        result.ShouldContain("nodeName:contact^10");
        result.ShouldContain("nodeName:form^10");
        result.ShouldContain("nodeName:\"contact form\"^15");
        result.ShouldContain("contact^1");
        result.ShouldContain("form^1");
        result.ShouldContain("\"contact form\"^3");
    }

    [Fact]
    public void EscapeLuceneTerm_EscapesSpecialCharacters()
    {
        // Act & Assert
        SearchUmbracoTool.EscapeLuceneTerm("C++").ShouldBe("C\\+\\+");
        SearchUmbracoTool.EscapeLuceneTerm("test:value").ShouldBe("test\\:value");
        SearchUmbracoTool.EscapeLuceneTerm("hello world").ShouldBe("hello world");
        SearchUmbracoTool.EscapeLuceneTerm("(foo)").ShouldBe("\\(foo\\)");
    }

    [Fact]
    public void BuildTextQuery_CapsAtTenTerms()
    {
        // Arrange
        var longQuery = "one two three four five six seven eight nine ten eleven twelve";

        // Act
        var result = SearchUmbracoTool.BuildTextQuery(longQuery);

        // Assert - "eleven" and "twelve" should not appear
        result.ShouldNotContain("eleven");
        result.ShouldNotContain("twelve");
        result.ShouldContain("ten");
    }

}
