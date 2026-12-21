using Moq;

using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Routing;
using Umbraco.Cms.Core.Services.Navigation;

namespace Umbraco.AI.Tests.Unit.Tools.Umbraco;

/// <summary>
/// Builds published content whose name and property value come from the ambient variation context,
/// the way a culture-aware value converter and <c>PublishedContentBase.Name</c> do.
/// </summary>
internal static class CultureVariantContentTestSupport
{
    internal sealed class FakeVariationContextAccessor : IVariationContextAccessor
    {
        public VariationContext? VariationContext { get; set; }
    }

    /// <summary>
    /// A navigation service where every item is a root: no parent, no ancestors.
    /// </summary>
    public static IDocumentNavigationQueryService BuildRootNavigation()
    {
        var navigation = new Mock<IDocumentNavigationQueryService>();
        Guid? parentKey = null;
        navigation.Setup(x => x.TryGetParentKey(It.IsAny<Guid>(), out parentKey)).Returns(true);
        IEnumerable<Guid> ancestorKeys = [];
        navigation.Setup(x => x.TryGetAncestorsKeys(It.IsAny<Guid>(), out ancestorKeys)).Returns(true);
        return navigation.Object;
    }

    private static IMediaNavigationQueryService BuildRootMediaNavigation()
    {
        var navigation = new Mock<IMediaNavigationQueryService>();
        Guid? parentKey = null;
        navigation.Setup(x => x.TryGetParentKey(It.IsAny<Guid>(), out parentKey)).Returns(true);
        IEnumerable<Guid> ancestorKeys = [];
        navigation.Setup(x => x.TryGetAncestorsKeys(It.IsAny<Guid>(), out ancestorKeys)).Returns(true);
        return navigation.Object;
    }

    /// <summary>
    /// Builds the services the <c>Url()</c>, <c>Parent()</c> and <c>Ancestors()</c> extensions reach for
    /// through <see cref="StaticServiceProvider"/>. On CMS 17 the friendly extensions resolve every service
    /// they use once, when the class is first touched, and keep them for the process, so anything not named
    /// here is a loose mock and the URL provider and navigation service match the ones the other tests that
    /// swap the provider use.
    /// </summary>
    public static IServiceProvider BuildStaticServices()
    {
        var urlProvider = new Mock<IPublishedUrlProvider>();
        urlProvider
            .Setup(x => x.GetUrl(It.IsAny<IPublishedContent>(), It.IsAny<UrlMode>(), It.IsAny<string?>(), It.IsAny<Uri?>()))
            .Returns("/url");

        return new LooseMockServiceProvider(urlProvider.Object, BuildRootNavigation(), BuildRootMediaNavigation());
    }

    private sealed class LooseMockServiceProvider(IPublishedUrlProvider urlProvider, IDocumentNavigationQueryService navigation, IMediaNavigationQueryService mediaNavigation)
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

            if (serviceType == typeof(IMediaNavigationQueryService))
            {
                return mediaNavigation;
            }

            return ((Mock)Activator.CreateInstance(typeof(Mock<>).MakeGenericType(serviceType))!).Object;
        }
    }

    public static IPublishedContent BuildContent(Guid key, IVariationContextAccessor accessor, Func<string?, string> valueFor)
    {
        var dataType = new PublishedDataType(1, "Umbraco.TextBox", "Umbraco.TextBox", new Lazy<object?>(() => null));
        var propertyType = new Mock<IPublishedPropertyType>();
        propertyType.Setup(x => x.EditorAlias).Returns("Umbraco.TextBox");
        propertyType.Setup(x => x.DataType).Returns(dataType);

        var property = new Mock<IPublishedProperty>();
        property.Setup(x => x.Alias).Returns("greeting");
        property.Setup(x => x.PropertyType).Returns(propertyType.Object);
        property
            .Setup(x => x.GetValue(It.IsAny<string?>(), It.IsAny<string?>()))
            .Returns(() => valueFor(accessor.VariationContext?.Culture));

        var contentType = new Mock<IPublishedContentType>();
        contentType.Setup(x => x.Alias).Returns("page");
        contentType.Setup(x => x.ItemType).Returns(PublishedItemType.Content);

        var content = new Mock<IPublishedContent>();
        content.Setup(x => x.Key).Returns(key);
        content.Setup(x => x.Name).Returns(() => valueFor(accessor.VariationContext?.Culture));
        content.Setup(x => x.ItemType).Returns(PublishedItemType.Content);
        content.Setup(x => x.ContentType).Returns(contentType.Object);
        content.Setup(x => x.Path).Returns("-1,1100");
        content.Setup(x => x.Properties).Returns([property.Object]);
        return content.Object;
    }
}
