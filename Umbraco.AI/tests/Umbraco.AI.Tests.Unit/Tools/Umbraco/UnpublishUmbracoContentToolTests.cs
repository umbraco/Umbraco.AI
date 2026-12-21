using Moq;
using Shouldly;
using Umbraco.AI.Core.Tools;
using Umbraco.AI.Core.Tools.Umbraco;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Actions;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;

namespace Umbraco.AI.Tests.Unit.Tools.Umbraco;

public class UnpublishUmbracoContentToolTests
{
    private readonly Mock<IContentPublishingService> _contentPublishingServiceMock;
    private readonly Mock<IContentEditingService> _contentEditingServiceMock;
    private readonly Mock<IUmbracoWriteAuthorizer> _authorizerMock;
    private readonly IAITool _tool;

    public UnpublishUmbracoContentToolTests()
    {
        _contentPublishingServiceMock = new Mock<IContentPublishingService>();
        _contentEditingServiceMock = new Mock<IContentEditingService>();
        _authorizerMock = new Mock<IUmbracoWriteAuthorizer>();
        _tool = new UnpublishUmbracoContentTool(_contentPublishingServiceMock.Object, _contentEditingServiceMock.Object, _authorizerMock.Object);
    }

    [Fact]
    public async Task ExecuteAsync_WithEmptyKey_ReturnsError()
    {
        var args = new UnpublishUmbracoContentArgs(Guid.Empty);

        var result = await _tool.ExecuteAsync(args, CancellationToken.None);

        var typed = result.ShouldBeOfType<UnpublishUmbracoContentResult>();
        typed.Success.ShouldBeFalse();
        typed.Message.ShouldContain("empty");
        _authorizerMock.Verify(x => x.AuthorizeContentAsync(It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<IEnumerable<string>?>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_AuthorizationDenied_ReturnsErrorWithoutCallingService()
    {
        var key = Guid.NewGuid();
        var args = new UnpublishUmbracoContentArgs(key);
        _authorizerMock
            .Setup(x => x.AuthorizeContentAsync(ActionUnpublish.ActionLetter, key, null))
            .ReturnsAsync(UmbracoWriteAuthorizationResult.Denied("no permission"));

        var result = await _tool.ExecuteAsync(args, CancellationToken.None);

        var typed = result.ShouldBeOfType<UnpublishUmbracoContentResult>();
        typed.Success.ShouldBeFalse();
        typed.Message.ShouldBe("no permission");
        _contentPublishingServiceMock.Verify(
            x => x.UnpublishAsync(It.IsAny<Guid>(), It.IsAny<ISet<string>?>(), It.IsAny<Guid>()),
            Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_UnpublishFails_ReturnsMappedMessage()
    {
        var userKey = Guid.NewGuid();
        var key = Guid.NewGuid();
        var args = new UnpublishUmbracoContentArgs(key);
        _authorizerMock
            .Setup(x => x.AuthorizeContentAsync(ActionUnpublish.ActionLetter, key, null))
            .ReturnsAsync(UmbracoWriteAuthorizationResult.Allowed(userKey));
        _contentPublishingServiceMock
            .Setup(x => x.UnpublishAsync(key, null, userKey))
            .ReturnsAsync(Attempt<ContentPublishingOperationStatus>.Fail(ContentPublishingOperationStatus.ContentNotFound));

        var result = await _tool.ExecuteAsync(args, CancellationToken.None);

        var typed = result.ShouldBeOfType<UnpublishUmbracoContentResult>();
        typed.Success.ShouldBeFalse();
        typed.Message.ShouldContain("not found");
    }

    [Fact]
    public async Task ExecuteAsync_WithCulture_UnpublishesJustThatCulture()
    {
        var userKey = Guid.NewGuid();
        var key = Guid.NewGuid();
        var args = new UnpublishUmbracoContentArgs(key, "da-DK");
        _authorizerMock
            .Setup(x => x.AuthorizeContentAsync(ActionUnpublish.ActionLetter, key, It.Is<IEnumerable<string>>(c => c.Single() == "da-DK")))
            .ReturnsAsync(UmbracoWriteAuthorizationResult.Allowed(userKey));
        _contentPublishingServiceMock
            .Setup(x => x.UnpublishAsync(key, It.Is<ISet<string>>(s => s.Single() == "da-DK"), userKey))
            .ReturnsAsync(Attempt<ContentPublishingOperationStatus>.Succeed(ContentPublishingOperationStatus.Success));

        var result = await _tool.ExecuteAsync(args, CancellationToken.None);

        var typed = result.ShouldBeOfType<UnpublishUmbracoContentResult>();
        typed.Success.ShouldBeTrue();
    }

    [Fact]
    public async Task ExecuteAsync_WithNoCulture_UnpublishesAllCultures()
    {
        var userKey = Guid.NewGuid();
        var key = Guid.NewGuid();
        var args = new UnpublishUmbracoContentArgs(key);
        _authorizerMock
            .Setup(x => x.AuthorizeContentAsync(ActionUnpublish.ActionLetter, key, null))
            .ReturnsAsync(UmbracoWriteAuthorizationResult.Allowed(userKey));
        _contentPublishingServiceMock
            .Setup(x => x.UnpublishAsync(key, null, userKey))
            .ReturnsAsync(Attempt<ContentPublishingOperationStatus>.Succeed(ContentPublishingOperationStatus.Success));

        var result = await _tool.ExecuteAsync(args, CancellationToken.None);

        var typed = result.ShouldBeOfType<UnpublishUmbracoContentResult>();
        typed.Success.ShouldBeTrue();
    }

    [Fact]
    public void Description_ReturnsNonEmptyString()
    {
        var description = _tool.Description;

        description.ShouldNotBeNullOrWhiteSpace();
        description.ShouldContain("offline");
    }

    [Fact]
    public async Task ResolveConfirmationPhraseAsync_ReturnsNull_SoApprovalIsAPlainClick()
    {
        var key = Guid.NewGuid();
        _contentEditingServiceMock.Setup(x => x.GetAsync(key)).ReturnsAsync(Mock.Of<IContent>(c => c.Name == "Home"));

        var phrase = await _tool.ResolveConfirmationPhraseAsync(new UnpublishUmbracoContentArgs(key));

        phrase.ShouldBeNull();
    }

    [Fact]
    public async Task DescribeInvocationAsync_ItemFound_NamesIt()
    {
        var key = Guid.NewGuid();
        _contentEditingServiceMock.Setup(x => x.GetAsync(key)).ReturnsAsync(Mock.Of<IContent>(c => c.Name == "Home"));

        var description = await _tool.DescribeInvocationAsync(new UnpublishUmbracoContentArgs(key));

        description.ShouldBe("Unpublish 'Home', taking it offline.");
    }

    [Fact]
    public async Task DescribeInvocationAsync_ItemNotFound_FallsBackToKey()
    {
        var key = Guid.NewGuid();
        _contentEditingServiceMock.Setup(x => x.GetAsync(key)).ReturnsAsync((IContent?)null);

        var description = await _tool.DescribeInvocationAsync(new UnpublishUmbracoContentArgs(key));

        description.ShouldNotBeNull();
        description.ShouldContain(key.ToString());
    }

    [Fact]
    public async Task ExecuteAsync_VariantItemWithoutCulture_ChecksEveryCultureTheItemHas()
    {
        var key = Guid.NewGuid();
        var contentMock = new Mock<IContent>();
        var contentTypeMock = new Mock<ISimpleContentType>();
        contentTypeMock.Setup(x => x.Variations).Returns(ContentVariation.Culture);
        contentMock.Setup(x => x.ContentType).Returns(contentTypeMock.Object);
        contentMock.Setup(x => x.AvailableCultures).Returns(["en-US", "sv-SE"]);
        _contentEditingServiceMock.Setup(x => x.GetAsync(key)).ReturnsAsync(contentMock.Object);
        _authorizerMock
            .Setup(x => x.AuthorizeContentAsync(ActionUnpublish.ActionLetter, key, It.Is<IEnumerable<string>>(c => c != null && c.Order().SequenceEqual(new[] { "en-US", "sv-SE" }))))
            .ReturnsAsync(UmbracoWriteAuthorizationResult.Denied("no access to sv-SE"));

        var result = await _tool.ExecuteAsync(new UnpublishUmbracoContentArgs(key), CancellationToken.None);

        var typed = result.ShouldBeOfType<UnpublishUmbracoContentResult>();
        typed.Success.ShouldBeFalse();
        typed.Message.ShouldBe("no access to sv-SE");
        _contentPublishingServiceMock.VerifyNoOtherCalls();
    }
}
