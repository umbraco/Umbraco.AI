// Shared arrange for the Media resource type specs (MT1, MT3, MT10, MT11). Not a spec file.
//
// Guessed: MediaResourceType's constructor takes IAIMediaTextService as a fifth, last parameter.
// The published item is a mock with a name and no properties; if ContentToolHelpers.BuildContentItem
// needs more of IPublishedContent, extend CreatePublishedMedia here.
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.Contexts.ResourceTypes.BuiltIn;
using Umbraco.AI.Tests.Unit.Media;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Security.Authorization;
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
            new Mock<IAIContextResourceTypeInfrastructure>().Object,
            _umbracoContextAccessor.Object,
            _authorizer.Object,
            _securityAccessor.Object,
            Text.CreateService());

    /// <summary>Resolves the resource as a request would, and returns what the AI is sent (null when nothing resolves).</summary>
    public async Task<string?> ResolveFormattedAsync()
    {
        var sut = CreateSut();
        var data = await sut.ResolveDataAsync(Settings);
        return data is null ? null : sut.FormatDataForLlm(data);
    }

    private static IPublishedContent CreatePublishedMedia(Guid key)
    {
        var media = new Mock<IPublishedContent>();
        media.SetupGet(m => m.Key).Returns(key);
        media.SetupGet(m => m.Name).Returns("Marketing playbook");
        media.SetupGet(m => m.Properties).Returns([]);
        return media.Object;
    }
}
