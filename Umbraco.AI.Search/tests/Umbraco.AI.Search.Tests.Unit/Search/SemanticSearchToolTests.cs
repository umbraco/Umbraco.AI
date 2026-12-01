using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using Moq;

using Shouldly;

using Umbraco.AI.Core.Embeddings;
using Umbraco.AI.Core.Tools;
using Umbraco.AI.Core.Tools.Umbraco;
using Umbraco.AI.Search.Core.Configuration;
using Umbraco.AI.Search.Core.Search;
using Umbraco.AI.Search.Core.Tools;
using Umbraco.AI.Search.Core.VectorStore;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Routing;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services.Navigation;
using Umbraco.Cms.Core.Web;

using Xunit;

namespace Umbraco.AI.Search.Tests.Unit.Search;

/// <summary>
/// Collection for tests that swap <see cref="StaticServiceProvider.Instance"/>; it runs on its own so no
/// other test sees the swapped provider.
/// </summary>
[CollectionDefinition(nameof(StaticServiceProviderTestCollection), DisableParallelization = true)]
public class StaticServiceProviderTestCollection;

/// <summary>
/// semantic_search only returns items the acting user can access, and nothing without a user.
/// </summary>
[Collection(nameof(StaticServiceProviderTestCollection))]
public class SemanticSearchToolTests : IDisposable
{
    private readonly IServiceProvider? _originalServiceProvider = StaticServiceProvider.Instance;

    private static readonly Guid SourceKey = Guid.NewGuid();
    private static readonly Guid VisibleKey = Guid.NewGuid();
    private static readonly Guid HiddenKey = Guid.NewGuid();

    private readonly Mock<IAIVectorStore> _vectorStore = new();
    private readonly Mock<IBackOfficeSecurityAccessor> _securityAccessor = new();
    private readonly Mock<IUmbracoReadAuthorizer> _readAuthorizer = new();
    private readonly Mock<IUmbracoContextAccessor> _umbracoContextAccessor = new();
    private readonly FakeVariationContextAccessor _variationContextAccessor = new();

    public SemanticSearchToolTests()
    {
        // "Find similar to SourceKey" returns one item the user can see and one they can't.
        _vectorStore
            .Setup(x => x.GetVectorsByDocumentAsync(It.IsAny<string>(), SourceKey.ToString(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new AIVectorEntry(SourceKey.ToString(), null, 0, new float[] { 1f, 0f }, null)]);
        _vectorStore
            .Setup(x => x.SearchAsync(It.IsAny<string>(), It.IsAny<ReadOnlyMemory<float>>(), It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new AIVectorSearchResult(VisibleKey.ToString(), 0.9, null),
                new AIVectorSearchResult(HiddenKey.ToString(), 0.8, null),
            ]);

        var contentCache = new Mock<IPublishedContentCache>();
        contentCache.Setup(x => x.GetById(VisibleKey)).Returns(Content(VisibleKey, "Visible", "-1,1100"));
        contentCache.Setup(x => x.GetById(HiddenKey)).Returns(Content(HiddenKey, "Hidden", "-1,1200"));
        var umbracoContext = new Mock<IUmbracoContext>();
        umbracoContext.SetupGet(x => x.Content).Returns(contentCache.Object);
        var context = umbracoContext.Object;
        _umbracoContextAccessor.Setup(x => x.TryGetUmbracoContext(out context)).Returns(true);

        _readAuthorizer.Setup(x => x.CanSeeContentInTreeAsync(VisibleKey, "-1,1100")).ReturnsAsync(true);
        _readAuthorizer.Setup(x => x.CanSeeContentInTreeAsync(HiddenKey, "-1,1200")).ReturnsAsync(false);
    }

    [Fact]
    public async Task ItemsTheUserCannotSee_AreLeftOut()
    {
        // (Building a returned item needs the URL provider, which isn't available in a unit test, so this
        // checks the filter by denying every match; the live demo-site check covers returned items.)
        WithUser(new Mock<IUser>().Object);
        _readAuthorizer.Setup(x => x.CanSeeContentInTreeAsync(VisibleKey, "-1,1100")).ReturnsAsync(false);

        var result = await SearchAsync();

        result.Success.ShouldBeTrue();
        result.Results.ShouldBeEmpty();
        _readAuthorizer.Verify(x => x.CanSeeContentInTreeAsync(VisibleKey, "-1,1100"), Times.Once);
        _readAuthorizer.Verify(x => x.CanSeeContentInTreeAsync(HiddenKey, "-1,1200"), Times.Once);
    }

    [Fact]
    public async Task WithNoActingUser_ReturnsNothing()
    {
        WithUser(null);

        var result = await SearchAsync();

        result.Success.ShouldBeFalse();
        result.Results.ShouldBeEmpty();
        _vectorStore.Verify(x => x.SearchAsync(It.IsAny<string>(), It.IsAny<ReadOnlyMemory<float>>(), It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task WithCulture_BuildsResultsInThatCulture_AndRestoresContext()
    {
        // Arrange: the item's name comes from the ambient variation context, like PublishedContentBase.Name.
        EnsureStaticServices();
        WithUser(new Mock<IUser>().Object);
        var original = new VariationContext("en-US");
        _variationContextAccessor.VariationContext = original;
        var contentCache = new Mock<IPublishedContentCache>();
        contentCache.Setup(x => x.GetById(VisibleKey)).Returns(VariantContent(VisibleKey, _variationContextAccessor));
        var umbracoContext = new Mock<IUmbracoContext>();
        umbracoContext.SetupGet(x => x.Content).Returns(contentCache.Object);
        var context = umbracoContext.Object;
        _umbracoContextAccessor.Setup(x => x.TryGetUmbracoContext(out context)).Returns(true);
        _readAuthorizer.Setup(x => x.CanSeeContentInTreeAsync(VisibleKey, "-1,1100")).ReturnsAsync(true);

        // Act
        var result = await SearchAsync("da-DK");

        // Assert
        var item = result.Results.ShouldHaveSingleItem();
        item.Name.ShouldBe("name-da-DK");
        item.Path.ShouldBe("name-da-DK");
        _variationContextAccessor.VariationContext.ShouldBeSameAs(original);
    }

    [Fact]
    public async Task WithEmptyCulture_LeavesTheAmbientContextAlone()
    {
        EnsureStaticServices();
        WithUser(new Mock<IUser>().Object);
        var original = new VariationContext("en-US");
        _variationContextAccessor.VariationContext = original;
        var contentCache = new Mock<IPublishedContentCache>();
        contentCache.Setup(x => x.GetById(VisibleKey)).Returns(VariantContent(VisibleKey, _variationContextAccessor));
        var umbracoContext = new Mock<IUmbracoContext>();
        umbracoContext.SetupGet(x => x.Content).Returns(contentCache.Object);
        var context = umbracoContext.Object;
        _umbracoContextAccessor.Setup(x => x.TryGetUmbracoContext(out context)).Returns(true);
        _readAuthorizer.Setup(x => x.CanSeeContentInTreeAsync(VisibleKey, "-1,1100")).ReturnsAsync(true);

        var result = await SearchAsync(" ");

        result.Results.ShouldHaveSingleItem().Name.ShouldBe("name-en-US");
    }

    [Fact]
    public async Task WithoutCulture_LeavesTheAmbientContextAlone()
    {
        EnsureStaticServices();
        WithUser(new Mock<IUser>().Object);
        var original = new VariationContext("en-US");
        _variationContextAccessor.VariationContext = original;
        var contentCache = new Mock<IPublishedContentCache>();
        contentCache.Setup(x => x.GetById(VisibleKey)).Returns(VariantContent(VisibleKey, _variationContextAccessor));
        var umbracoContext = new Mock<IUmbracoContext>();
        umbracoContext.SetupGet(x => x.Content).Returns(contentCache.Object);
        var context = umbracoContext.Object;
        _umbracoContextAccessor.Setup(x => x.TryGetUmbracoContext(out context)).Returns(true);
        _readAuthorizer.Setup(x => x.CanSeeContentInTreeAsync(VisibleKey, "-1,1100")).ReturnsAsync(true);

        var result = await SearchAsync();

        result.Results.ShouldHaveSingleItem().Name.ShouldBe("name-en-US");
        _variationContextAccessor.VariationContext.ShouldBeSameAs(original);
    }

    private sealed class FakeVariationContextAccessor : IVariationContextAccessor
    {
        public VariationContext? VariationContext { get; set; }
    }

    public void Dispose() => StaticServiceProvider.Instance = _originalServiceProvider!;

    // Url() and Ancestors() reach for their services through StaticServiceProvider. Restored in Dispose.
    private static void EnsureStaticServices()
    {
        var urlProvider = new Mock<IPublishedUrlProvider>();
        urlProvider
            .Setup(x => x.GetUrl(It.IsAny<IPublishedContent>(), It.IsAny<UrlMode>(), It.IsAny<string?>(), It.IsAny<Uri?>()))
            .Returns("/url");
        var navigation = new Mock<IDocumentNavigationQueryService>();
        Guid? parentKey = null;
        navigation.Setup(x => x.TryGetParentKey(It.IsAny<Guid>(), out parentKey)).Returns(true);
        IEnumerable<Guid> ancestorKeys = [];
        navigation.Setup(x => x.TryGetAncestorsKeys(It.IsAny<Guid>(), out ancestorKeys)).Returns(true);

        StaticServiceProvider.Instance = new LooseMockServiceProvider(urlProvider.Object, navigation.Object);
    }

    // On CMS 17 the friendly extensions resolve every service they use once, when first touched, and keep
    // them for the process. Anything not named here is a loose mock.
    private sealed class LooseMockServiceProvider(IPublishedUrlProvider urlProvider, IDocumentNavigationQueryService navigation)
        : IServiceProvider
    {
        public object? GetService(Type serviceType)
        {
            if (serviceType == typeof(IPublishedUrlProvider))
            {
                return urlProvider;
            }

            if (serviceType == typeof(IDocumentNavigationQueryService))
            {
                return navigation;
            }

            return ((Mock)Activator.CreateInstance(typeof(Mock<>).MakeGenericType(serviceType))!).Object;
        }
    }

    private static IPublishedContent VariantContent(Guid key, IVariationContextAccessor accessor)
    {
        var contentType = new Mock<IPublishedContentType>();
        contentType.SetupGet(x => x.Alias).Returns("page");
        contentType.SetupGet(x => x.ItemType).Returns(PublishedItemType.Content);
        var content = new Mock<IPublishedContent>();
        content.SetupGet(x => x.Key).Returns(key);
        content.SetupGet(x => x.Name).Returns(() => $"name-{accessor.VariationContext?.Culture}");
        content.SetupGet(x => x.Path).Returns("-1,1100");
        content.SetupGet(x => x.ItemType).Returns(PublishedItemType.Content);
        content.SetupGet(x => x.ContentType).Returns(contentType.Object);
        return content.Object;
    }

    private async Task<SemanticSearchResult> SearchAsync(string? culture = null)
    {
        var searcher = new AIVectorSearcher(
            _vectorStore.Object,
            Mock.Of<IAIEmbeddingService>(),
            Options.Create(new AIVectorSearchOptions()),
            NullLogger<AIVectorSearcher>.Instance);

        IAITool tool = new SemanticSearchTool(
            searcher,
            _vectorStore.Object,
            _umbracoContextAccessor.Object,
            _securityAccessor.Object,
            _readAuthorizer.Object,
            _variationContextAccessor,
            NullLogger<SemanticSearchTool>.Instance);

        var result = await tool.ExecuteAsync(new SemanticSearchArgs(DocumentId: SourceKey.ToString(), Culture: culture), CancellationToken.None);
        return result.ShouldBeOfType<SemanticSearchResult>();
    }

    private void WithUser(IUser? user)
    {
        var security = new Mock<IBackOfficeSecurity>();
        security.SetupGet(x => x.CurrentUser).Returns(user);
        _securityAccessor.SetupGet(x => x.BackOfficeSecurity).Returns(security.Object);
    }

    private static IPublishedContent Content(Guid key, string name, string path)
    {
        var contentType = new Mock<IPublishedContentType>();
        contentType.SetupGet(x => x.Alias).Returns("page");
        var content = new Mock<IPublishedContent>();
        content.SetupGet(x => x.Key).Returns(key);
        content.SetupGet(x => x.Name).Returns(name);
        content.SetupGet(x => x.Path).Returns(path);
        content.SetupGet(x => x.ContentType).Returns(contentType.Object);
        return content.Object;
    }
}
