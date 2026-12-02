using System.Text.Json;

using Microsoft.Extensions.Options;

using Moq;

using Shouldly;

using Umbraco.AI.Core.PropertyValueOperations;
using Umbraco.AI.Core.Tools;
using Umbraco.AI.Core.Tools.Umbraco;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Actions;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.ContentEditing;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using Umbraco.Extensions;

namespace Umbraco.AI.Tests.Unit.Tools.Umbraco;

public class UpdateUmbracoContentToolTests
{
    private readonly Mock<IContentEditingService> _contentEditingServiceMock;
    private readonly Mock<IUmbracoWriteAuthorizer> _authorizerMock;
    private readonly Mock<ITemplateService> _templateServiceMock;
    private readonly Mock<IAIPropertyValueDispatcher> _dispatcherMock;
    private readonly Mock<ILanguageService> _languageServiceMock = new();
    private readonly ContentSettings _contentSettings = new();
    private readonly IAITool _tool;

    public UpdateUmbracoContentToolTests()
    {
        _contentEditingServiceMock = new Mock<IContentEditingService>();
        _authorizerMock = new Mock<IUmbracoWriteAuthorizer>();
        _templateServiceMock = new Mock<ITemplateService>();
        _dispatcherMock = new Mock<IAIPropertyValueDispatcher>();
        _dispatcherMock
            .Setup(x => x.DispatchAsync(It.IsAny<AIPropertyValueDispatchRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(AIPropertyValueDispatchResult.Ok(null));
        _tool = new UpdateUmbracoContentTool(_contentEditingServiceMock.Object, _authorizerMock.Object, new PropertyEditorCollection(new DataEditorCollection(() => [])), Mock.Of<IJsonSerializer>(), _templateServiceMock.Object, _dispatcherMock.Object, _languageServiceMock.Object, Mock.Of<IOptionsMonitor<ContentSettings>>(m => m.CurrentValue == _contentSettings));
    }

    private static Mock<IContent> CreateContentMock(Guid key, string name, string contentTypeAlias, IEnumerable<IProperty>? properties = null)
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
        contentMock.Setup(x => x.Level).Returns(1);
        contentMock.Setup(x => x.Path).Returns("-1,1234");
        contentMock.Setup(x => x.Properties).Returns(new PropertyCollection(properties ?? []));
        return contentMock;
    }

    private static Mock<IContent> CreateVariantContentMock(Guid key, string name, params string[] cultures)
    {
        var contentMock = CreateContentMock(key, name, "blogPost");
        Mock.Get(contentMock.Object.ContentType).Setup(x => x.Variations).Returns(ContentVariation.Culture);
        contentMock.Setup(x => x.AvailableCultures).Returns(cultures);
        foreach (var culture in cultures)
        {
            contentMock.Setup(x => x.GetCultureName(culture)).Returns($"{name} ({culture})");
        }

        return contentMock;
    }

    private static ILanguage CreateLanguage(string isoCode)
    {
        var language = new Mock<ILanguage>();
        language.Setup(x => x.IsoCode).Returns(isoCode);
        return language.Object;
    }

    private void SetupUser(Guid key, Guid userKey, params string[] deniedCultures)
    {
        _authorizerMock
            .Setup(x => x.AuthorizeContentAsync(ActionUpdate.ActionLetter, key, null))
            .ReturnsAsync(UmbracoWriteAuthorizationResult.Allowed(userKey));
        _authorizerMock
            .Setup(x => x.AuthorizeContentAsync(ActionUpdate.ActionLetter, key, It.Is<IEnumerable<string>>(c => c != null && c.Any())))
            .ReturnsAsync((string a, Guid? k, IEnumerable<string>? c) => deniedCultures.Contains(c!.Single())
                ? UmbracoWriteAuthorizationResult.Denied($"no access to {c!.Single()}")
                : UmbracoWriteAuthorizationResult.Allowed(userKey));
    }

    private void SetupLanguages(params string[] isoCodes)
        => _languageServiceMock
            .Setup(x => x.GetAllAsync())
            .ReturnsAsync(isoCodes.Select(CreateLanguage).ToArray());

    private static Mock<IProperty> CreatePropertyMock(string alias, object? value, bool variesByCulture = false, bool variesBySegment = false)
    {
        var variations = ContentVariation.Nothing;
        if (variesByCulture)
        {
            variations |= ContentVariation.Culture;
        }

        if (variesBySegment)
        {
            variations |= ContentVariation.Segment;
        }

        // VariesByCulture()/VariesBySegment() are extension methods over Variations, not overridable
        // interface members, so Moq can't Setup() them directly — the underlying Variations property is
        // the real, mockable seam.
        var propertyTypeMock = new Mock<IPropertyType>();
        propertyTypeMock.Setup(x => x.Alias).Returns(alias);
        propertyTypeMock.Setup(x => x.Variations).Returns(variations);

        var propertyMock = new Mock<IProperty>();
        propertyMock.Setup(x => x.Alias).Returns(alias);
        propertyMock.Setup(x => x.PropertyType).Returns(propertyTypeMock.Object);
        propertyMock.Setup(x => x.GetValue(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<bool>())).Returns(value);
        return propertyMock;
    }

    [Fact]
    public async Task ExecuteAsync_WithEmptyKey_ReturnsError()
    {
        var args = new UpdateUmbracoContentArgs(Guid.Empty, "New Name", null);

        var result = await _tool.ExecuteAsync(args, CancellationToken.None);

        var typed = result.ShouldBeOfType<UpdateUmbracoContentResult>();
        typed.Success.ShouldBeFalse();
        typed.Message.ShouldContain("empty");
        _authorizerMock.Verify(x => x.AuthorizeContentAsync(It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<IEnumerable<string>?>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_AuthorizationDenied_ReturnsErrorWithoutCallingService()
    {
        var key = Guid.NewGuid();
        var args = new UpdateUmbracoContentArgs(key, "New Name", null);
        _authorizerMock
            .Setup(x => x.AuthorizeContentAsync(ActionUpdate.ActionLetter, key, null))
            .ReturnsAsync(UmbracoWriteAuthorizationResult.Denied("no permission"));

        var result = await _tool.ExecuteAsync(args, CancellationToken.None);

        var typed = result.ShouldBeOfType<UpdateUmbracoContentResult>();
        typed.Success.ShouldBeFalse();
        typed.Message.ShouldBe("no permission");
        _contentEditingServiceMock.Verify(
            x => x.UpdateAsync(It.IsAny<Guid>(), It.IsAny<ContentUpdateModel>(), It.IsAny<Guid>()),
            Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_VariantContentWithoutCultureAndSeveralCultures_AsksForCulture()
    {
        var key = Guid.NewGuid();
        _authorizerMock
            .Setup(x => x.AuthorizeContentAsync(ActionUpdate.ActionLetter, key, null))
            .ReturnsAsync(UmbracoWriteAuthorizationResult.Allowed(Guid.NewGuid()));
        var contentMock = CreateContentMock(key, "Home", "homePage");
        Mock.Get(contentMock.Object.ContentType).Setup(x => x.Variations).Returns(ContentVariation.Culture);
        contentMock.Setup(x => x.AvailableCultures).Returns(["en-US", "da-DK"]);
        _contentEditingServiceMock.Setup(x => x.GetAsync(key)).ReturnsAsync(contentMock.Object);

        var result = await _tool.ExecuteAsync(new UpdateUmbracoContentArgs(key, "New Name", null), CancellationToken.None);

        var typed = result.ShouldBeOfType<UpdateUmbracoContentResult>();
        typed.Success.ShouldBeFalse();
        typed.Message.ShouldContain("en-US, da-DK");
        _contentEditingServiceMock.Verify(
            x => x.UpdateAsync(It.IsAny<Guid>(), It.IsAny<ContentUpdateModel>(), It.IsAny<Guid>()),
            Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_UpdateFails_ReturnsMappedMessage()
    {
        var userKey = Guid.NewGuid();
        var key = Guid.NewGuid();
        // A name is supplied here so the call reaches UpdateAsync directly — this test targets the
        // ToMessage() mapping on a failed UpdateAsync, not the no-name current-name lookup (covered below).
        var args = new UpdateUmbracoContentArgs(key, "Some Name", null);
        _authorizerMock
            .Setup(x => x.AuthorizeContentAsync(ActionUpdate.ActionLetter, key, null))
            .ReturnsAsync(UmbracoWriteAuthorizationResult.Allowed(userKey));
        _contentEditingServiceMock
            .Setup(x => x.GetAsync(key))
            .ReturnsAsync(CreateContentMock(key, "Some Name", "blogPost").Object);
        _contentEditingServiceMock
            .Setup(x => x.UpdateAsync(key, It.IsAny<ContentUpdateModel>(), userKey))
            .ReturnsAsync(Attempt<ContentUpdateResult, ContentEditingOperationStatus>.Fail(
                ContentEditingOperationStatus.NotFound, new ContentUpdateResult()));

        var result = await _tool.ExecuteAsync(args, CancellationToken.None);

        var typed = result.ShouldBeOfType<UpdateUmbracoContentResult>();
        typed.Success.ShouldBeFalse();
        typed.Message.ShouldContain("not found");
    }

    [Fact]
    public async Task ExecuteAsync_HappyPath_UpdatesWithResolvedUserKeyAndReturnsContent()
    {
        var userKey = Guid.NewGuid();
        var key = Guid.NewGuid();
        var propertyValues = new Dictionary<string, JsonElement>
        {
            ["summary"] = JsonDocument.Parse("\"Updated\"").RootElement,
        };
        var args = new UpdateUmbracoContentArgs(key, "New Name", propertyValues, "en-US");

        _authorizerMock
            .Setup(x => x.AuthorizeContentAsync(ActionUpdate.ActionLetter, key, null))
            .ReturnsAsync(UmbracoWriteAuthorizationResult.Allowed(userKey));
        _authorizerMock
            .Setup(x => x.AuthorizeContentAsync(ActionUpdate.ActionLetter, key, It.Is<IEnumerable<string>>(c => c != null && c.Any())))
            .ReturnsAsync(UmbracoWriteAuthorizationResult.Allowed(userKey));
        _contentEditingServiceMock
            .Setup(x => x.GetAsync(key))
            .ReturnsAsync(CreateVariantContentMock(key, "Existing Name", "en-US").Object);

        var updatedContentMock = CreateContentMock(key, "New Name", "blogPost");

        ContentUpdateModel? capturedModel = null;
        _contentEditingServiceMock
            .Setup(x => x.UpdateAsync(key, It.IsAny<ContentUpdateModel>(), userKey))
            .Callback<Guid, ContentUpdateModel, Guid>((_, model, _) => capturedModel = model)
            .ReturnsAsync(Attempt<ContentUpdateResult, ContentEditingOperationStatus>.Succeed(
                ContentEditingOperationStatus.Success, new ContentUpdateResult { Content = updatedContentMock.Object }));

        var result = await _tool.ExecuteAsync(args, CancellationToken.None);

        var typed = result.ShouldBeOfType<UpdateUmbracoContentResult>();
        typed.Success.ShouldBeTrue();
        typed.Content.ShouldNotBeNull();
        typed.Content!.Key.ShouldBe(key);

        capturedModel.ShouldNotBeNull();
        capturedModel!.Variants.Single().Name.ShouldBe("New Name");
        capturedModel.Variants.Single().Culture.ShouldBe("en-US");
        capturedModel.Properties.Single().Alias.ShouldBe("summary");
    }

    private void SetupSharedPropertyPage(Guid key, Guid userKey, string defaultIso, params string[] deniedCultures)
    {
        SetupUser(key, userKey, deniedCultures);
        _languageServiceMock.Setup(x => x.GetDefaultIsoCodeAsync()).ReturnsAsync(defaultIso);
        var contentMock = CreateVariantContentMock(key, "Home", "en-US", "da-DK");
        contentMock.Setup(x => x.Properties).Returns(new PropertyCollection(
        [
            CreatePropertyMock("sharedText", "old").Object,
            CreatePropertyMock("variantText", "old", variesByCulture: true).Object,
        ]));
        _contentEditingServiceMock.Setup(x => x.GetAsync(key)).ReturnsAsync(contentMock.Object);
    }

    private void SetupUpdateCapture(Guid key, Guid userKey, out Func<ContentUpdateModel?> captured)
    {
        ContentUpdateModel? model = null;
        _contentEditingServiceMock
            .Setup(x => x.UpdateAsync(key, It.IsAny<ContentUpdateModel>(), userKey))
            .Callback<Guid, ContentUpdateModel, Guid>((_, m, _) => model = m)
            .ReturnsAsync(Attempt<ContentUpdateResult, ContentEditingOperationStatus>.Succeed(
                ContentEditingOperationStatus.Success, new ContentUpdateResult { Content = CreateContentMock(key, "Home", "blogPost").Object }));
        captured = () => model;
    }

    private static Dictionary<string, JsonElement> Values(params string[] aliases)
        => aliases.ToDictionary(a => a, _ => JsonDocument.Parse("\"new\"").RootElement);

    [Fact]
    public async Task ExecuteAsync_SharedPropertyWithoutDefaultLanguageAccess_IsRefusedAndNothingSaved()
    {
        var key = Guid.NewGuid();
        var userKey = Guid.NewGuid();
        SetupSharedPropertyPage(key, userKey, "en-US", deniedCultures: "en-US");

        var result = await _tool.ExecuteAsync(new UpdateUmbracoContentArgs(key, null, Values("sharedText"), "da-DK"), CancellationToken.None);

        var typed = result.ShouldBeOfType<UpdateUmbracoContentResult>();
        typed.Success.ShouldBeFalse();
        typed.Message.ShouldStartWith("Shared properties can only be edited in the default language", Case.Sensitive);
        _contentEditingServiceMock.Verify(
            x => x.UpdateAsync(It.IsAny<Guid>(), It.IsAny<ContentUpdateModel>(), It.IsAny<Guid>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_SharedPropertyWithSettingOn_IsAllowed()
    {
        var key = Guid.NewGuid();
        var userKey = Guid.NewGuid();
        _contentSettings.AllowEditInvariantFromNonDefault = true;
        SetupSharedPropertyPage(key, userKey, "en-US", deniedCultures: "en-US");
        SetupUpdateCapture(key, userKey, out _);

        var result = await _tool.ExecuteAsync(new UpdateUmbracoContentArgs(key, null, Values("sharedText"), "da-DK"), CancellationToken.None);

        result.ShouldBeOfType<UpdateUmbracoContentResult>().Success.ShouldBeTrue();
    }

    [Fact]
    public async Task ExecuteAsync_SharedPropertyWithDefaultLanguageAccess_IsAllowed()
    {
        var key = Guid.NewGuid();
        var userKey = Guid.NewGuid();
        SetupSharedPropertyPage(key, userKey, "en-US");
        SetupUpdateCapture(key, userKey, out _);

        var result = await _tool.ExecuteAsync(new UpdateUmbracoContentArgs(key, null, Values("sharedText"), "da-DK"), CancellationToken.None);

        result.ShouldBeOfType<UpdateUmbracoContentResult>().Success.ShouldBeTrue();
    }

    [Fact]
    public async Task ExecuteAsync_CultureVariantPropertyWithoutDefaultLanguageAccess_IsAllowed()
    {
        var key = Guid.NewGuid();
        var userKey = Guid.NewGuid();
        SetupSharedPropertyPage(key, userKey, "en-US", deniedCultures: "en-US");
        SetupUpdateCapture(key, userKey, out _);

        var result = await _tool.ExecuteAsync(new UpdateUmbracoContentArgs(key, null, Values("variantText"), "da-DK"), CancellationToken.None);

        result.ShouldBeOfType<UpdateUmbracoContentResult>().Success.ShouldBeTrue();
    }

    [Fact]
    public async Task ExecuteAsync_SharedAndVariantProperties_SendsSharedWithNoCultureAndVariantWithCulture()
    {
        var key = Guid.NewGuid();
        var userKey = Guid.NewGuid();
        SetupSharedPropertyPage(key, userKey, "en-US");
        SetupUpdateCapture(key, userKey, out var captured);

        await _tool.ExecuteAsync(new UpdateUmbracoContentArgs(key, null, Values("sharedText", "variantText"), "da-DK"), CancellationToken.None);

        var properties = captured()!.Properties.ToList();
        properties.Single(p => p.Alias == "sharedText").Culture.ShouldBeNull();
        properties.Single(p => p.Alias == "sharedText").Segment.ShouldBeNull();
        properties.Single(p => p.Alias == "variantText").Culture.ShouldBe("da-DK");
    }

    [Fact]
    public async Task ExecuteAsync_ContentHasTemplate_KeepsItSoThePageStillRenders()
    {
        var userKey = Guid.NewGuid();
        var key = Guid.NewGuid();
        var templateKey = Guid.NewGuid();
        _authorizerMock
            .Setup(x => x.AuthorizeContentAsync(ActionUpdate.ActionLetter, key, null))
            .ReturnsAsync(UmbracoWriteAuthorizationResult.Allowed(userKey));
        var existingMock = CreateContentMock(key, "Home", "homePage");
        existingMock.Setup(x => x.TemplateId).Returns(1234);
        _contentEditingServiceMock.Setup(x => x.GetAsync(key)).ReturnsAsync(existingMock.Object);
        var templateMock = new Mock<ITemplate>();
        templateMock.Setup(x => x.Key).Returns(templateKey);
        _templateServiceMock.Setup(x => x.GetAsync(1234)).ReturnsAsync(templateMock.Object);

        ContentUpdateModel? capturedModel = null;
        _contentEditingServiceMock
            .Setup(x => x.UpdateAsync(key, It.IsAny<ContentUpdateModel>(), userKey))
            .Callback<Guid, ContentUpdateModel, Guid>((_, model, _) => capturedModel = model)
            .ReturnsAsync(Attempt<ContentUpdateResult, ContentEditingOperationStatus>.Succeed(
                ContentEditingOperationStatus.Success, new ContentUpdateResult { Content = existingMock.Object }));

        await _tool.ExecuteAsync(new UpdateUmbracoContentArgs(key, "New Name", null), CancellationToken.None);

        capturedModel.ShouldNotBeNull();
        capturedModel!.TemplateKey.ShouldBe(templateKey);
    }

    [Fact]
    public async Task ExecuteAsync_BooleanPropertyValue_NormalizesToClrBoolNotJsonElement()
    {
        // Reproduces umbraco/Umbraco.AI#408: { "propertyValues": { "excludeFromBreadcrumb": true } } on a
        // Umbraco.TrueFalse property reported success:true while silently coercing the stored value back
        // to false, because FromEditor's bool/int/string switch never matches a raw JsonElement.
        var userKey = Guid.NewGuid();
        var key = Guid.NewGuid();
        var propertyValues = new Dictionary<string, JsonElement>
        {
            ["excludeFromBreadcrumb"] = JsonDocument.Parse("true").RootElement,
        };
        var args = new UpdateUmbracoContentArgs(key, null, propertyValues);

        _authorizerMock
            .Setup(x => x.AuthorizeContentAsync(ActionUpdate.ActionLetter, key, null))
            .ReturnsAsync(UmbracoWriteAuthorizationResult.Allowed(userKey));
        _contentEditingServiceMock
            .Setup(x => x.GetAsync(key))
            .ReturnsAsync(CreateContentMock(key, "Existing Name", "personPage").Object);

        ContentUpdateModel? capturedModel = null;
        var updatedContentMock = CreateContentMock(key, "Existing Name", "personPage");
        _contentEditingServiceMock
            .Setup(x => x.UpdateAsync(key, It.IsAny<ContentUpdateModel>(), userKey))
            .Callback<Guid, ContentUpdateModel, Guid>((_, model, _) => capturedModel = model)
            .ReturnsAsync(Attempt<ContentUpdateResult, ContentEditingOperationStatus>.Succeed(
                ContentEditingOperationStatus.Success, new ContentUpdateResult { Content = updatedContentMock.Object }));

        var result = await _tool.ExecuteAsync(args, CancellationToken.None);

        result.ShouldBeOfType<UpdateUmbracoContentResult>().Success.ShouldBeTrue();
        capturedModel.ShouldNotBeNull();
        var property = capturedModel!.Properties.Single(p => p.Alias == "excludeFromBreadcrumb");
        property.Value.ShouldBeOfType<bool>();
        property.Value.ShouldBe(true);
    }

    [Fact]
    public async Task ExecuteAsync_PropertyValueRejectedByItsHandler_ReturnsErrorWithoutSaving()
    {
        // umbraco/Umbraco.AI#767: a Multi URL Picker link with no target was saved pointing nowhere,
        // because this tool skipped the set_value check set_umbraco_content_value runs.
        var key = Guid.NewGuid();
        var args = new UpdateUmbracoContentArgs(key, null, new Dictionary<string, JsonElement>
        {
            ["links"] = JsonDocument.Parse("""[{"type":"internal","url":"/features/"}]""").RootElement,
        });

        _authorizerMock
            .Setup(x => x.AuthorizeContentAsync(ActionUpdate.ActionLetter, key, null))
            .ReturnsAsync(UmbracoWriteAuthorizationResult.Allowed(Guid.NewGuid()));
        _contentEditingServiceMock
            .Setup(x => x.GetAsync(key))
            .ReturnsAsync(CreateContentMock(key, "Existing Name", "page").Object);
        _dispatcherMock
            .Setup(x => x.DispatchAsync(
                It.Is<AIPropertyValueDispatchRequest>(r => r.Operation == AIPropertyOperation.SetValue),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(AIPropertyValueDispatchResult.Fail(new AIPropertyValueOperationError(
                AIPropertyValueOperationError.Codes.SchemaMismatch, "Link 0 has type 'internal'.")));

        var result = await _tool.ExecuteAsync(args, CancellationToken.None);

        var typed = result.ShouldBeOfType<UpdateUmbracoContentResult>();
        typed.Success.ShouldBeFalse();
        typed.Message.ShouldBe("The value for 'links' was not saved: Link 0 has type 'internal'.");
        _contentEditingServiceMock.Verify(
            x => x.UpdateAsync(It.IsAny<Guid>(), It.IsAny<ContentUpdateModel>(), It.IsAny<Guid>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_PropertyNotOnContentType_LeavesTheErrorToTheCms()
    {
        var userKey = Guid.NewGuid();
        var key = Guid.NewGuid();
        var args = new UpdateUmbracoContentArgs(key, null, new Dictionary<string, JsonElement>
        {
            ["noSuchProperty"] = JsonDocument.Parse("\"x\"").RootElement,
        });

        _authorizerMock
            .Setup(x => x.AuthorizeContentAsync(ActionUpdate.ActionLetter, key, null))
            .ReturnsAsync(UmbracoWriteAuthorizationResult.Allowed(userKey));
        _contentEditingServiceMock
            .Setup(x => x.GetAsync(key))
            .ReturnsAsync(CreateContentMock(key, "Existing Name", "page").Object);
        _dispatcherMock
            .Setup(x => x.DispatchAsync(It.IsAny<AIPropertyValueDispatchRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(AIPropertyValueDispatchResult.Fail(new AIPropertyValueOperationError(
                AIPropertyValueOperationError.Codes.PropertyNotFound, "Could not resolve.")));
        _contentEditingServiceMock
            .Setup(x => x.UpdateAsync(key, It.IsAny<ContentUpdateModel>(), userKey))
            .ReturnsAsync(Attempt<ContentUpdateResult, ContentEditingOperationStatus>.Fail(
                ContentEditingOperationStatus.PropertyTypeNotFound, new ContentUpdateResult()));

        var result = await _tool.ExecuteAsync(args, CancellationToken.None);

        result.ShouldBeOfType<UpdateUmbracoContentResult>().Success.ShouldBeFalse();
        _contentEditingServiceMock.Verify(x => x.UpdateAsync(key, It.IsAny<ContentUpdateModel>(), userKey), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_PropertyValuesOmitsExistingProperty_ResubmitsItsCurrentValueSoItSurvives()
    {
        // ContentEditingServiceBase.RemoveMissingProperties wipes any property alias not present in the
        // submitted set on every save. update_umbraco_content is documented as a patch — only the aliases
        // named in PropertyValues should change — so an untouched property like "bodyText" here must come
        // back out in the captured model with its current value, not be silently dropped.
        var userKey = Guid.NewGuid();
        var key = Guid.NewGuid();
        var propertyValues = new Dictionary<string, JsonElement>
        {
            ["summary"] = JsonDocument.Parse("\"Updated Summary\"").RootElement,
        };
        var args = new UpdateUmbracoContentArgs(key, null, propertyValues);

        _authorizerMock
            .Setup(x => x.AuthorizeContentAsync(ActionUpdate.ActionLetter, key, null))
            .ReturnsAsync(UmbracoWriteAuthorizationResult.Allowed(userKey));

        var existingProperties = new List<IProperty>
        {
            CreatePropertyMock("summary", "Old Summary").Object,
            CreatePropertyMock("bodyText", "Old Body").Object,
        };
        _contentEditingServiceMock
            .Setup(x => x.GetAsync(key))
            .ReturnsAsync(CreateContentMock(key, "Existing Name", "blogPost", existingProperties).Object);

        ContentUpdateModel? capturedModel = null;
        var updatedContentMock = CreateContentMock(key, "Existing Name", "blogPost", existingProperties);
        _contentEditingServiceMock
            .Setup(x => x.UpdateAsync(key, It.IsAny<ContentUpdateModel>(), userKey))
            .Callback<Guid, ContentUpdateModel, Guid>((_, model, _) => capturedModel = model)
            .ReturnsAsync(Attempt<ContentUpdateResult, ContentEditingOperationStatus>.Succeed(
                ContentEditingOperationStatus.Success, new ContentUpdateResult { Content = updatedContentMock.Object }));

        var result = await _tool.ExecuteAsync(args, CancellationToken.None);

        result.ShouldBeOfType<UpdateUmbracoContentResult>().Success.ShouldBeTrue();
        capturedModel.ShouldNotBeNull();
        capturedModel!.Properties.Count().ShouldBe(2);

        // Normalized via NormalizeIncomingValue (umbraco/Umbraco.AI#408) -- a JSON string arrives as a
        // plain CLR string, not a JsonElement, matching what the real backoffice save path produces.
        var summary = capturedModel.Properties.Single(p => p.Alias == "summary");
        summary.Value.ShouldBe("Updated Summary");

        var bodyText = capturedModel.Properties.Single(p => p.Alias == "bodyText");
        bodyText.Value.ShouldBe("Old Body");
    }

    [Fact]
    public async Task ExecuteAsync_UntouchedPropertyVariesBySegment_IsSentForTheDefaultSegmentSoItSurvives()
    {
        // Leaving a segment-varying alias out of the update makes the CMS clear every value of it, in every
        // culture and segment. Sending its default-segment value keeps the alias in the update; the CMS only
        // sets the culture/segment pairs it's given, so the other segments stay as they are.
        var userKey = Guid.NewGuid();
        var key = Guid.NewGuid();
        var propertyValues = new Dictionary<string, JsonElement>
        {
            ["summary"] = JsonDocument.Parse("\"Updated Summary\"").RootElement,
        };
        var args = new UpdateUmbracoContentArgs(key, null, propertyValues);

        _authorizerMock
            .Setup(x => x.AuthorizeContentAsync(ActionUpdate.ActionLetter, key, null))
            .ReturnsAsync(UmbracoWriteAuthorizationResult.Allowed(userKey));

        var existingProperties = new List<IProperty>
        {
            CreatePropertyMock("summary", "Old Summary").Object,
            CreatePropertyMock("regionalNote", "Old Note", variesBySegment: true).Object,
        };
        _contentEditingServiceMock
            .Setup(x => x.GetAsync(key))
            .ReturnsAsync(CreateContentMock(key, "Existing Name", "blogPost", existingProperties).Object);

        ContentUpdateModel? capturedModel = null;
        var updatedContentMock = CreateContentMock(key, "Existing Name", "blogPost", existingProperties);
        _contentEditingServiceMock
            .Setup(x => x.UpdateAsync(key, It.IsAny<ContentUpdateModel>(), userKey))
            .Callback<Guid, ContentUpdateModel, Guid>((_, model, _) => capturedModel = model)
            .ReturnsAsync(Attempt<ContentUpdateResult, ContentEditingOperationStatus>.Succeed(
                ContentEditingOperationStatus.Success, new ContentUpdateResult { Content = updatedContentMock.Object }));

        var result = await _tool.ExecuteAsync(args, CancellationToken.None);

        result.ShouldBeOfType<UpdateUmbracoContentResult>().Success.ShouldBeTrue();
        capturedModel.ShouldNotBeNull();
        capturedModel!.Properties.Select(p => p.Alias).ShouldBe(new[] { "summary", "regionalNote" });
        capturedModel.Properties.Single(p => p.Alias == "regionalNote").Segment.ShouldBeNull();
    }

    [Fact]
    public async Task ExecuteAsync_NoNameOnANonDefaultCulture_KeepsThatCulturesOwnName()
    {
        // IContentBase.Name is the default language's name on a culture-variant item, so sending it back
        // for another culture would rename that culture.
        var userKey = Guid.NewGuid();
        var key = Guid.NewGuid();
        _authorizerMock
            .Setup(x => x.AuthorizeContentAsync(ActionUpdate.ActionLetter, key, null))
            .ReturnsAsync(UmbracoWriteAuthorizationResult.Allowed(userKey));
        _authorizerMock
            .Setup(x => x.AuthorizeContentAsync(ActionUpdate.ActionLetter, key, It.Is<IEnumerable<string>>(c => c != null && c.Any())))
            .ReturnsAsync(UmbracoWriteAuthorizationResult.Allowed(userKey));
        var existingMock = CreateContentMock(key, "English name", "blogPost");
        Mock.Get(existingMock.Object.ContentType).Setup(x => x.Variations).Returns(ContentVariation.Culture);
        existingMock.Setup(x => x.GetCultureName("da-DK")).Returns("Dansk navn");
        existingMock.Setup(x => x.AvailableCultures).Returns(["da-DK"]);
        _contentEditingServiceMock.Setup(x => x.GetAsync(key)).ReturnsAsync(existingMock.Object);

        ContentUpdateModel? capturedModel = null;
        _contentEditingServiceMock
            .Setup(x => x.UpdateAsync(key, It.IsAny<ContentUpdateModel>(), userKey))
            .Callback<Guid, ContentUpdateModel, Guid>((_, model, _) => capturedModel = model)
            .ReturnsAsync(Attempt<ContentUpdateResult, ContentEditingOperationStatus>.Succeed(
                ContentEditingOperationStatus.Success, new ContentUpdateResult { Content = existingMock.Object }));

        await _tool.ExecuteAsync(new UpdateUmbracoContentArgs(key, null, null, "da-DK"), CancellationToken.None);

        capturedModel.ShouldNotBeNull();
        capturedModel!.Variants.Single().Name.ShouldBe("Dansk navn");
    }

    [Fact]
    public async Task ExecuteAsync_NoNameChange_LoadsCurrentNameToAvoidCultureVarianceMismatch()
    {
        // ContentEditingServiceBase requires a Variants entry matching the content type's variance
        // regardless of what's being changed — an invariant type with an empty Variants list fails with
        // ContentTypeCultureVarianceMismatch even though nothing here is renaming the item. When no new
        // name is given, the tool must load the current one so a matching entry is still present.
        var userKey = Guid.NewGuid();
        var key = Guid.NewGuid();
        var propertyValues = new Dictionary<string, JsonElement>
        {
            ["summary"] = JsonDocument.Parse("\"Updated\"").RootElement,
        };
        var args = new UpdateUmbracoContentArgs(key, null, propertyValues);

        _authorizerMock
            .Setup(x => x.AuthorizeContentAsync(ActionUpdate.ActionLetter, key, null))
            .ReturnsAsync(UmbracoWriteAuthorizationResult.Allowed(userKey));
        _contentEditingServiceMock
            .Setup(x => x.GetAsync(key))
            .ReturnsAsync(CreateContentMock(key, "Existing Name", "blogPost").Object);

        ContentUpdateModel? capturedModel = null;
        var updatedContentMock = CreateContentMock(key, "Existing Name", "blogPost");
        _contentEditingServiceMock
            .Setup(x => x.UpdateAsync(key, It.IsAny<ContentUpdateModel>(), userKey))
            .Callback<Guid, ContentUpdateModel, Guid>((_, model, _) => capturedModel = model)
            .ReturnsAsync(Attempt<ContentUpdateResult, ContentEditingOperationStatus>.Succeed(
                ContentEditingOperationStatus.Success, new ContentUpdateResult { Content = updatedContentMock.Object }));

        var result = await _tool.ExecuteAsync(args, CancellationToken.None);

        var typed = result.ShouldBeOfType<UpdateUmbracoContentResult>();
        typed.Success.ShouldBeTrue();
        capturedModel.ShouldNotBeNull();
        var variant = capturedModel!.Variants.Single();
        variant.Name.ShouldBe("Existing Name");
        variant.Culture.ShouldBeNull();
    }

    [Fact]
    public async Task ExecuteAsync_NoNameChange_ContentNotFound_ReturnsErrorWithoutCallingUpdate()
    {
        var userKey = Guid.NewGuid();
        var key = Guid.NewGuid();
        var args = new UpdateUmbracoContentArgs(key, null, null);

        _authorizerMock
            .Setup(x => x.AuthorizeContentAsync(ActionUpdate.ActionLetter, key, null))
            .ReturnsAsync(UmbracoWriteAuthorizationResult.Allowed(userKey));
        _contentEditingServiceMock.Setup(x => x.GetAsync(key)).ReturnsAsync((IContent?)null);

        var result = await _tool.ExecuteAsync(args, CancellationToken.None);

        var typed = result.ShouldBeOfType<UpdateUmbracoContentResult>();
        typed.Success.ShouldBeFalse();
        typed.Message.ShouldContain("not found");
        _contentEditingServiceMock.Verify(
            x => x.UpdateAsync(It.IsAny<Guid>(), It.IsAny<ContentUpdateModel>(), It.IsAny<Guid>()),
            Times.Never);
    }

    [Fact]
    public void Description_ReturnsNonEmptyString()
    {
        var description = _tool.Description;

        description.ShouldNotBeNullOrWhiteSpace();
        description.ShouldContain("draft");
    }

    [Fact]
    public async Task ExecuteAsync_UserMayNotEditTheCulture_RefusesWithoutSaving()
    {
        var key = Guid.NewGuid();
        _authorizerMock
            .Setup(x => x.AuthorizeContentAsync(ActionUpdate.ActionLetter, key, null))
            .ReturnsAsync(UmbracoWriteAuthorizationResult.Allowed(Guid.NewGuid()));
        _authorizerMock
            .Setup(x => x.AuthorizeContentAsync(ActionUpdate.ActionLetter, key, It.Is<IEnumerable<string>>(c => c != null && c.Single() == "sv-SE")))
            .ReturnsAsync(UmbracoWriteAuthorizationResult.Denied("no access to sv-SE"));
        var existingMock = CreateContentMock(key, "Hem", "homePage");
        Mock.Get(existingMock.Object.ContentType).Setup(x => x.Variations).Returns(ContentVariation.Culture);
        existingMock.Setup(x => x.AvailableCultures).Returns(["sv-SE"]);
        _contentEditingServiceMock.Setup(x => x.GetAsync(key)).ReturnsAsync(existingMock.Object);

        // Culture left out: resolved from the item's only culture, then checked.
        var result = await _tool.ExecuteAsync(new UpdateUmbracoContentArgs(key, "Nytt namn", null), CancellationToken.None);

        var typed = result.ShouldBeOfType<UpdateUmbracoContentResult>();
        typed.Success.ShouldBeFalse();
        typed.Message.ShouldBe("no access to sv-SE");
        _contentEditingServiceMock.Verify(
            x => x.UpdateAsync(It.IsAny<Guid>(), It.IsAny<ContentUpdateModel>(), It.IsAny<Guid>()),
            Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_CultureTheItemLacks_RefusesAndListsItsCulturesAndTheOnesThatCanBeAdded()
    {
        var key = Guid.NewGuid();
        SetupUser(key, Guid.NewGuid(), "fr-FR");
        SetupLanguages("sv-SE", "en-US", "da-DK", "fr-FR");
        _contentEditingServiceMock.Setup(x => x.GetAsync(key)).ReturnsAsync(CreateVariantContentMock(key, "Hem", "sv-SE").Object);

        var result = await _tool.ExecuteAsync(new UpdateUmbracoContentArgs(key, null, null, "en-US"), CancellationToken.None);

        var typed = result.ShouldBeOfType<UpdateUmbracoContentResult>();
        typed.Success.ShouldBeFalse();
        typed.Message.ShouldContain("Its cultures: sv-SE.", Case.Sensitive);
        typed.Message.ShouldContain("Cultures you may add: en-US, da-DK.", Case.Sensitive);
        typed.Message.ShouldNotContain("fr-FR");
        typed.Message.ShouldContain("update_umbraco_content with both Culture and Name");
        _contentEditingServiceMock.Verify(
            x => x.UpdateAsync(It.IsAny<Guid>(), It.IsAny<ContentUpdateModel>(), It.IsAny<Guid>()),
            Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_CultureWithDifferentCasing_UsesTheItemsOwnSpelling()
    {
        var key = Guid.NewGuid();
        var userKey = Guid.NewGuid();
        SetupUser(key, userKey);
        SetupLanguages("sv-SE");
        _contentEditingServiceMock.Setup(x => x.GetAsync(key)).ReturnsAsync(CreateVariantContentMock(key, "Hem", "sv-SE").Object);
        ContentUpdateModel? model = null;
        _contentEditingServiceMock
            .Setup(x => x.UpdateAsync(key, It.IsAny<ContentUpdateModel>(), userKey))
            .Callback<Guid, ContentUpdateModel, Guid>((_, m, _) => model = m)
            .ReturnsAsync(Attempt<ContentUpdateResult, ContentEditingOperationStatus>.Succeed(
                ContentEditingOperationStatus.Success, new ContentUpdateResult { Content = CreateContentMock(key, "x", "blogPost").Object }));

        await _tool.ExecuteAsync(new UpdateUmbracoContentArgs(key, null, null, "SV-se"), CancellationToken.None);

        model.ShouldNotBeNull();
        model!.Variants.Single().Culture.ShouldBe("sv-SE");
        model.Variants.Single().Name.ShouldBe("Hem (sv-SE)");
    }

    [Fact]
    public async Task ExecuteAsync_NewCultureWithName_CreatesTheVariantWithThatNameOnly()
    {
        var key = Guid.NewGuid();
        var userKey = Guid.NewGuid();
        SetupUser(key, userKey);
        SetupLanguages("sv-SE", "en-US");
        _contentEditingServiceMock.Setup(x => x.GetAsync(key)).ReturnsAsync(CreateVariantContentMock(key, "Hem", "sv-SE").Object);
        ContentUpdateModel? model = null;
        _contentEditingServiceMock
            .Setup(x => x.UpdateAsync(key, It.IsAny<ContentUpdateModel>(), userKey))
            .Callback<Guid, ContentUpdateModel, Guid>((_, m, _) => model = m)
            .ReturnsAsync(Attempt<ContentUpdateResult, ContentEditingOperationStatus>.Succeed(
                ContentEditingOperationStatus.Success, new ContentUpdateResult { Content = CreateContentMock(key, "x", "blogPost").Object }));

        var result = await _tool.ExecuteAsync(new UpdateUmbracoContentArgs(key, "Home", null, "en-us"), CancellationToken.None);

        result.ShouldBeOfType<UpdateUmbracoContentResult>().Success.ShouldBeTrue();
        model.ShouldNotBeNull();
        var variant = model!.Variants.Single();
        variant.Culture.ShouldBe("en-US");
        variant.Name.ShouldBe("Home");
    }

    [Fact]
    public async Task ExecuteAsync_NewCultureWithoutName_IsRefusedInsteadOfBorrowingAnotherName()
    {
        var key = Guid.NewGuid();
        SetupUser(key, Guid.NewGuid());
        SetupLanguages("sv-SE", "en-US");
        _contentEditingServiceMock.Setup(x => x.GetAsync(key)).ReturnsAsync(CreateVariantContentMock(key, "Hem", "sv-SE").Object);

        var result = await _tool.ExecuteAsync(new UpdateUmbracoContentArgs(key, null, null, "en-US"), CancellationToken.None);

        result.ShouldBeOfType<UpdateUmbracoContentResult>().Success.ShouldBeFalse();
        _contentEditingServiceMock.Verify(
            x => x.UpdateAsync(It.IsAny<Guid>(), It.IsAny<ContentUpdateModel>(), It.IsAny<Guid>()),
            Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_NewCultureThatIsNotAConfiguredLanguage_IsRefusedEvenWithName()
    {
        var key = Guid.NewGuid();
        SetupUser(key, Guid.NewGuid());
        SetupLanguages("sv-SE", "en-US");
        _contentEditingServiceMock.Setup(x => x.GetAsync(key)).ReturnsAsync(CreateVariantContentMock(key, "Hem", "sv-SE").Object);

        var result = await _tool.ExecuteAsync(new UpdateUmbracoContentArgs(key, "Maison", null, "fr-FR"), CancellationToken.None);

        var typed = result.ShouldBeOfType<UpdateUmbracoContentResult>();
        typed.Success.ShouldBeFalse();
        typed.Message.ShouldContain("Cultures you may add: en-US.", Case.Sensitive);
        _contentEditingServiceMock.Verify(
            x => x.UpdateAsync(It.IsAny<Guid>(), It.IsAny<ContentUpdateModel>(), It.IsAny<Guid>()),
            Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_NewCultureTheUserMayNotEdit_IsRefusedEvenWithName()
    {
        var key = Guid.NewGuid();
        SetupUser(key, Guid.NewGuid(), "en-US");
        SetupLanguages("sv-SE", "en-US");
        _contentEditingServiceMock.Setup(x => x.GetAsync(key)).ReturnsAsync(CreateVariantContentMock(key, "Hem", "sv-SE").Object);

        var result = await _tool.ExecuteAsync(new UpdateUmbracoContentArgs(key, "Home", null, "en-US"), CancellationToken.None);

        var typed = result.ShouldBeOfType<UpdateUmbracoContentResult>();
        typed.Success.ShouldBeFalse();
        typed.Message.ShouldContain("You may not add any other cultures.");
        _contentEditingServiceMock.Verify(
            x => x.UpdateAsync(It.IsAny<Guid>(), It.IsAny<ContentUpdateModel>(), It.IsAny<Guid>()),
            Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_CultureOnInvariantContent_IsIgnoredAndNeverReachesTheLanguageCheck()
    {
        var key = Guid.NewGuid();
        var userKey = Guid.NewGuid();
        // The user may not edit sv-SE; an invariant item must not be refused for it.
        SetupUser(key, userKey, "sv-SE");
        _contentEditingServiceMock.Setup(x => x.GetAsync(key)).ReturnsAsync(CreateContentMock(key, "Plain", "blogPost").Object);
        ContentUpdateModel? model = null;
        _contentEditingServiceMock
            .Setup(x => x.UpdateAsync(key, It.IsAny<ContentUpdateModel>(), userKey))
            .Callback<Guid, ContentUpdateModel, Guid>((_, m, _) => model = m)
            .ReturnsAsync(Attempt<ContentUpdateResult, ContentEditingOperationStatus>.Succeed(
                ContentEditingOperationStatus.Success, new ContentUpdateResult { Content = CreateContentMock(key, "x", "blogPost").Object }));

        var result = await _tool.ExecuteAsync(new UpdateUmbracoContentArgs(key, "Renamed", null, "sv-SE"), CancellationToken.None);

        result.ShouldBeOfType<UpdateUmbracoContentResult>().Success.ShouldBeTrue();
        model!.Variants.Single().Culture.ShouldBeNull();
        _authorizerMock.Verify(
            x => x.AuthorizeContentAsync(It.IsAny<string>(), It.IsAny<Guid?>(), It.Is<IEnumerable<string>>(c => c != null && c.Any())),
            Times.Never);
    }
}
