// Shared arrange for the Media resource type specs (MT1, MT3, MT10, MT11). Not a spec file.
//
// Guessed: MediaResourceType's constructor takes IAIMediaTextService as a fifth, last parameter.
// The published item is a mock with a name and no properties; if ContentToolHelpers.BuildContentItem
// needs more of IPublishedContent, extend CreatePublishedMedia here.
using Microsoft.Extensions.DependencyInjection;

using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.Contexts.ResourceTypes.BuiltIn;
using Umbraco.AI.Core.EditableModels;
using Umbraco.AI.Tests.Unit.Media;
using Umbraco.AI.Tests.Unit.Tools.Umbraco;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Routing;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Security.Authorization;
using Umbraco.Cms.Core.Services.Navigation;
using Umbraco.Cms.Core.Web;

namespace Umbraco.AI.Tests.Unit.Contexts.ResourceTypes;

internal sealed class MediaResourceTypeHarness
{
    private readonly Mock<IUmbracoContextAccessor> _umbracoContextAccessor = new();
    private readonly Mock<IMediaPermissionAuthorizer> _authorizer = new();
    private readonly Mock<IBackOfficeSecurityAccessor> _securityAccessor = new();

    public MediaResourceTypeHarness(MediaTextHarness text)
    {
        Text = text;

        var user = new Mock<IUser>();
        user.SetupGet(u => u.AllowedSections).Returns(["media"]);
        var security = new Mock<IBackOfficeSecurity>();
        security.SetupGet(s => s.CurrentUser).Returns(user.Object);
        _securityAccessor.SetupGet(a => a.BackOfficeSecurity).Returns(security.Object);
        _authorizer.Setup(a => a.IsDeniedAsync(user.Object, It.IsAny<Guid>())).ReturnsAsync(false);

        var published = CreatePublishedMedia(text.MediaKey);
        var mediaCache = new Mock<IPublishedMediaCache>();
        mediaCache.Setup(c => c.GetById(text.MediaKey)).Returns(published);
        var umbracoContext = new Mock<IUmbracoContext>();
        umbracoContext.SetupGet(c => c.Media).Returns(mediaCache.Object);
        IUmbracoContext? context = umbracoContext.Object;
        _umbracoContextAccessor
            .Setup(a => a.TryGetUmbracoContext(out context))
            .Returns(true);
    }

    public MediaTextHarness Text { get; }

    /// <summary>Makes the acting user unable to read the media item.</summary>
    public MediaResourceTypeHarness DenyRead()
    {
        _authorizer.Setup(a => a.IsDeniedAsync(It.IsAny<IUser>(), It.IsAny<Guid>())).ReturnsAsync(true);
        return this;
    }

    public MediaResourceSettings Settings => new() { Media = [new MediaResourcePickedItem { MediaKey = Text.MediaKey }] };

    public MediaResourceType CreateSut()
        => new(
            PassThroughInfrastructure.Create(),
            _umbracoContextAccessor.Object,
            _authorizer.Object,
            _securityAccessor.Object,
            Text.CreateService());

    /// <summary>Resolves the resource as a request would, and returns what the AI is sent (null when nothing resolves).</summary>
    public Task<string?> ResolveFormattedAsync()
        => WithStaticServicesAsync(async () =>
        {
            var sut = CreateSut();
            var data = await sut.ResolveDataAsync(Settings);
            return data is null ? null : sut.FormatDataForLlm(data);
        });

    /// <summary>Measures the resource as the modal's size check does.</summary>
    public Task<AIContextResourceMeasurement> MeasureAsync()
        => WithStaticServicesAsync(() => CreateSut().MeasureAsync(Settings, CancellationToken.None));

    // Building the item reads Url() and Parent(), which go through StaticServiceProvider. The specs
    // that call this join the collection that owns swapping it.
    private static async Task<T> WithStaticServicesAsync<T>(Func<Task<T>> action)
    {
        var original = StaticServiceProvider.Instance;
        StaticServiceProvider.Instance = BuildStaticServices();
        try
        {
            return await action();
        }
        finally
        {
            StaticServiceProvider.Instance = original!;
        }
    }

    // A root media item: no parent. The CMS keeps the URL provider and navigation services it first resolves
    // for the whole process (CMS 17 resolves them all up front), so this shares the provider the other specs
    // that swap it use, or whichever of them ran first would leave the rest with the wrong ones.
    private static IServiceProvider BuildStaticServices()
        => CultureVariantContentTestSupport.BuildStaticServices();

    private static IPublishedContent CreatePublishedMedia(Guid key)
    {
        var media = new Mock<IPublishedContent>();
        media.SetupGet(m => m.Key).Returns(key);
        media.SetupGet(m => m.Name).Returns("Marketing playbook");
        media.SetupGet(m => m.Properties).Returns([]);
        media.SetupGet(m => m.ItemType).Returns(PublishedItemType.Media);
        media.SetupGet(m => m.Path).Returns("-1,1100");
        var contentType = new Mock<IPublishedContentType>();
        contentType.SetupGet(t => t.Alias).Returns("File");
        contentType.SetupGet(t => t.ItemType).Returns(PublishedItemType.Media);
        media.SetupGet(m => m.ContentType).Returns(contentType.Object);
        return media.Object;
    }
}

/// <summary>An infrastructure whose model resolver hands typed settings straight back, for specs that go through the untyped <c>object?</c> entry points.</summary>
internal static class PassThroughInfrastructure
{
    public static IAIContextResourceTypeInfrastructure Create()
    {
        var infrastructure = new Mock<IAIContextResourceTypeInfrastructure>();
        infrastructure.SetupGet(i => i.ModelResolver).Returns(new PassThroughResolver());
        return infrastructure.Object;
    }

    private sealed class PassThroughResolver : IAIEditableModelResolver
    {
        public TModel? ResolveModel<TModel>(object? data, AIEditableModelSchema? schema = null)
            where TModel : class, new()
            => data as TModel;
    }
}
