using System.Text.Json;

using Microsoft.Extensions.Configuration;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core;
using Umbraco.AI.Agent.Conversations.Core.Attachments;
using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.Contexts.ResourceTypes.BuiltIn;
using Umbraco.AI.Core.EditableModels;
using Umbraco.AI.Core.Tools.Umbraco;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Attachments;

/// <summary>
/// Feature: a user can attach to a chat or project only what they can use themselves.
/// </summary>
public class AIAttachmentAccessGuardTests
{
    private readonly Guid _allowed = Guid.NewGuid();
    private readonly Guid _denied = Guid.NewGuid();
    private readonly Guid _deleted = Guid.NewGuid();
    private readonly Mock<IAIContextService> _contexts = new();
    private readonly Mock<IUmbracoReadAuthorizer> _authorizer = new();
    private readonly Mock<IAIContextResourceType> _custom = ResourceType("custom", null);

    public AIAttachmentAccessGuardTests()
    {
        _authorizer.Setup(a => a.CanReadContentAsync(_allowed)).ReturnsAsync(true);
        _authorizer.Setup(a => a.CanReadMediaAsync(_allowed)).ReturnsAsync(true);
    }

    [Fact]
    public Task ContentTheUserCanRead_IsAccepted() => Should.NotThrowAsync(() => Vet(Content(_allowed)));

    [Fact]
    public Task ContentTheUserCannotRead_IsRefused() => Refused(Content(_denied));

    [Fact]
    public Task MediaTheUserCanRead_IsAccepted() => Should.NotThrowAsync(() => Vet(Media(_allowed)));

    [Fact]
    public Task MediaTheUserCannotRead_IsRefused() => Refused(Media(_denied));

    [Fact]
    public Task ContentSettingsThatCannotBeRead_AreRefused()
        => Refused(Resource("content", """{"contentId":"$Umbraco:AI:Variables:Missing"}"""));

    [Fact]
    public Task AnUnknownResourceType_IsRefused() => Refused(Resource("nope", "{}"));

    [Fact]
    public Task AnInternalResourceType_IsRefused() => Refused(Resource("internal", "{}"));

    [Fact]
    public Task AnotherTypeThatResolvesToNothingForTheUser_IsRefused() => Refused(Resource("custom", "{}"));

    [Fact]
    public async Task AnotherTypeThatResolves_IsAccepted()
    {
        _custom.Setup(t => t.ResolveDataAsync(It.IsAny<object?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new object());

        await Should.NotThrowAsync(() => Vet(Resource("custom", "{}")));
    }

    [Fact]
    public Task AContextThatDoesNotExist_IsRefused()
        => Should.ThrowAsync<AIAttachmentForbiddenException>(() => VetContext(Guid.NewGuid()));

    [Fact]
    public Task AContextHoldingContentTheUserCannotRead_IsRefused()
        => Should.ThrowAsync<AIAttachmentForbiddenException>(() => VetContext(ContextWithContent(_denied)));

    [Fact]
    public async Task AContextTheUserCanUse_IsAccepted()
    {
        Guid contextId = ContextWithContent(_allowed);

        AIVettedAttachments vetted = await VetContext(contextId);

        vetted.ContextIds.ShouldContain(contextId);
    }

    [Fact]
    public async Task AttachmentsAlreadyThere_AreNotChecked()
    {
        AIAttachedResource stored = Content(_denied);
        var contextId = Guid.NewGuid();
        var set = new AIAttachmentSet([contextId], new Dictionary<Guid, Guid>(), [stored]);

        await Should.NotThrowAsync(() => Guard().VetAsync(set, set));
    }

    [Fact]
    public async Task AnExistingResourcePointedElsewhere_IsChecked()
    {
        AIAttachedResource stored = Content(_allowed);
        AIAttachedResource changed = Content(_denied);
        changed.Id = stored.Id;

        await Should.ThrowAsync<AIAttachmentForbiddenException>(() => Guard().VetAsync(Set(stored), Set(changed)));
    }

    [Theory]
    [InlineData("""{"content":"a","content":"b"}""")]
    [InlineData("""{"content":{"a":1,"a":2}}""")]
    [InlineData("""{"content":[{"a":1,"a":2}]}""")]
    [InlineData("""{"content":"\ud800"}""")]
    public async Task SettingsThatCannotBeReadBack_AreRefused(string settings)
    {
        _custom.Setup(t => t.ResolveDataAsync(It.IsAny<object?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new object());

        await Refused(Resource("custom", settings));
    }

    [Fact]
    public async Task RepeatedKeysOnAnExistingResource_AreRefused()
    {
        AIAttachedResource stored = Resource("custom", """{"content":"a"}""");
        AIAttachedResource changed = Resource("custom", """{"content":"a","content":"b"}""");
        changed.Id = stored.Id;

        await Should.ThrowAsync<AIAttachmentForbiddenException>(() => Guard().VetAsync(Set(stored), Set(changed)));
    }

    // The CMS denies a key that names nothing to someone with limited start nodes.
    [Fact]
    public Task ContentThatNoLongerExists_IsIgnored() => Should.NotThrowAsync(() => Vet(Content(_deleted)));

    [Fact]
    public Task MediaThatNoLongerExists_IsIgnored() => Should.NotThrowAsync(() => Vet(Media(_deleted)));

    [Fact]
    public Task AContextHoldingADeletedPage_IsAccepted()
        => Should.NotThrowAsync(() => VetContext(ContextWithContent(_deleted)));

    private Task Refused(AIAttachedResource resource)
        => Should.ThrowAsync<AIAttachmentForbiddenException>(() => Vet(resource));

    private Task<AIVettedAttachments> Vet(AIAttachedResource resource)
        => Guard().VetAsync(AIAttachmentSet.Empty, Set(resource));

    private Task<AIVettedAttachments> VetContext(Guid contextId)
        => Guard().VetAsync(AIAttachmentSet.Empty, new AIAttachmentSet([contextId], new Dictionary<Guid, Guid>(), []));

    private static AIAttachmentSet Set(AIAttachedResource resource) => new([], new Dictionary<Guid, Guid>(), [resource]);

    private Guid ContextWithContent(Guid contentId)
    {
        var id = Guid.NewGuid();
        var context = new AIContext(id)
        {
            Alias = "c",
            Name = "C",
            Resources =
            [
                new AIContextResource
                {
                    ResourceTypeId = "content",
                    Name = "Page",
                    Settings = Content(contentId).Settings,
                },
            ],
        };
        _contexts.Setup(c => c.GetContextAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync(context);
        return id;
    }

    private AIAttachmentAccessGuard Guard()
    {
        Mock<IAIContextResourceType> content = ResourceType("content", typeof(ContentResourceSettings));
        Mock<IAIContextResourceType> media = ResourceType("media", typeof(MediaResourceSettings));
        Mock<IAIContextResourceType> hidden = ResourceType("internal", null);
        hidden.SetupGet(t => t.IsInternal).Returns(true);
        hidden.Setup(t => t.ResolveDataAsync(It.IsAny<object?>(), It.IsAny<CancellationToken>())).ReturnsAsync(new object());

        var resolver = new Mock<IAIEditableModelResolver>();
        resolver.Setup(r => r.ResolveModel<ContentResourceSettings>(It.IsAny<object?>(), null))
            .Returns((object? data, AIEditableModelSchema? _) => Read<ContentResourceSettings>(data));
        resolver.Setup(r => r.ResolveModel<MediaResourceSettings>(It.IsAny<object?>(), null))
            .Returns((object? data, AIEditableModelSchema? _) => Read<MediaResourceSettings>(data));

        IAIContextResourceType[] types = [content.Object, media.Object, hidden.Object, _custom.Object];
        return new AIAttachmentAccessGuard(
            _contexts.Object,
            new AIContextResourceTypeCollection(() => types),
            resolver.Object,
            _authorizer.Object,
            Mock.Of<IEntityService>(e => e.Exists(_allowed, It.IsAny<UmbracoObjectTypes>())
                && e.Exists(_denied, It.IsAny<UmbracoObjectTypes>())));
    }

    private static TModel? Read<TModel>(object? data)
        => ((JsonElement)data!).Deserialize<TModel>(JsonSerializerOptions.Web);

    private static Mock<IAIContextResourceType> ResourceType(string id, Type? settingsType)
    {
        var type = new Mock<IAIContextResourceType>();
        type.SetupGet(t => t.Id).Returns(id);
        type.SetupGet(t => t.SettingsType).Returns(settingsType);
        return type;
    }

    private static AIAttachedResource Content(Guid contentId)
        => Resource("content", $$"""{"contentId":"{{contentId}}"}""");

    private static AIAttachedResource Media(Guid mediaKey)
        => Resource("media", $$"""{"media":[{"mediaKey":"{{mediaKey}}"}]}""");

    private static AIAttachedResource Resource(string typeId, string settings) => new()
    {
        Id = Guid.NewGuid(),
        ResourceTypeId = typeId,
        Settings = JsonDocument.Parse(settings).RootElement.Clone(),
    };
}
