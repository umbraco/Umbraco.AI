using System.Text.Json;

using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.Contexts.ResourceTypes.BuiltIn;
using Umbraco.AI.Core.EditableModels;
using Umbraco.AI.Core.Tools.Umbraco;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Conversations.Core.Attachments;

/// <summary>
/// Checks that the acting user can use what they are adding to a conversation or project, their own
/// included. What is already attached is left alone, so it keeps saving when access changes or the item
/// is deleted. Content or media that no longer exists is not refused.
/// </summary>
internal sealed class AIAttachmentAccessGuard
{
    private readonly IAIContextService _contextService;
    private readonly AIContextResourceTypeCollection _resourceTypes;
    private readonly IAIEditableModelResolver _modelResolver;
    private readonly IUmbracoReadAuthorizer _readAuthorizer;
    private readonly IEntityService _entityService;

    public AIAttachmentAccessGuard(
        IAIContextService contextService,
        AIContextResourceTypeCollection resourceTypes,
        IAIEditableModelResolver modelResolver,
        IUmbracoReadAuthorizer readAuthorizer,
        IEntityService entityService)
    {
        _contextService = contextService;
        _resourceTypes = resourceTypes;
        _modelResolver = modelResolver;
        _readAuthorizer = readAuthorizer;
        _entityService = entityService;
    }

    /// <summary>
    /// Checks every context and resource in <paramref name="requested"/> that is new, and every resource
    /// whose type or settings changed, against the acting user's access.
    /// </summary>
    /// <exception cref="AIAttachmentForbiddenException">The acting user can't use one of them.</exception>
    public async Task<AIVettedAttachments> VetAsync(
        AIAttachmentSet stored,
        AIAttachmentSet requested,
        CancellationToken cancellationToken = default)
    {
        // First: comparing or storing settings that can't be read back would break every later read of them.
        foreach (AIAttachedResource resource in requested.Resources)
        {
            EnsureReadable(resource.Settings);
        }

        var vetted = new AIVettedAttachments();

        foreach (Guid contextId in requested.ContextIds.Except(stored.ContextIds))
        {
            AIContext context = await _contextService.GetContextAsync(contextId, cancellationToken)
                ?? throw AIAttachmentForbiddenException.NotUsable();

            foreach (AIContextResource resource in context.Resources)
            {
                await EnsureUsableAsync(resource.ResourceTypeId, resource.Settings, cancellationToken);
            }

            vetted.ContextIds.Add(contextId);
        }

        var storedResources = stored.Resources.ToDictionary(r => r.Id);

        foreach (AIAttachedResource resource in requested.Resources)
        {
            if (storedResources.TryGetValue(resource.Id, out AIAttachedResource? existing)
                && AIAttachmentReconciler.HasSameSource(existing, resource))
            {
                continue;
            }

            await EnsureUsableAsync(resource.ResourceTypeId, resource.Settings, cancellationToken);
            vetted.Resources.Add(resource);
        }

        return vetted;
    }

    // The CMS denies a key that names nothing to users with limited start nodes. There is nothing to protect
    // then, so it is let through. A recycled item still exists.
    private bool IsGone(Guid key, UmbracoObjectTypes objectType) => !_entityService.Exists(key, objectType);

    private static bool HasBlankContentId(object settings)
    {
        JsonElement element = JsonSerializer.SerializeToElement(settings, JsonSerializerOptions.Web);
        return element.ValueKind == JsonValueKind.Object
            && element.EnumerateObject().Any(p =>
                string.Equals(p.Name, nameof(ContentResourceSettings.ContentId), StringComparison.OrdinalIgnoreCase)
                && p.Value.ValueKind == JsonValueKind.String
                && string.IsNullOrWhiteSpace(p.Value.GetString()));
    }

    private static void EnsureReadable(object? settings)
    {
        bool readable;
        try
        {
            readable = settings is null || IsReadable(JsonSerializer.SerializeToElement(settings, JsonSerializerOptions.Web));
        }
        catch (Exception ex) when (ex is InvalidOperationException or JsonException or ArgumentException)
        {
            throw AIAttachmentForbiddenException.NotUsable(ex);
        }

        if (!readable)
        {
            throw AIAttachmentForbiddenException.NotUsable();
        }
    }

    // A repeated key parses but throws when the object is next walked. Reading a string that isn't valid
    // text throws here.
    private static bool IsReadable(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                var names = new HashSet<string>(StringComparer.Ordinal);
                return element.EnumerateObject().All(p => names.Add(p.Name) && IsReadable(p.Value));
            case JsonValueKind.Array:
                return element.EnumerateArray().All(IsReadable);
            case JsonValueKind.String:
                return element.GetString() is not null;
            default:
                return true;
        }
    }

    private async Task EnsureUsableAsync(string resourceTypeId, object? settings, CancellationToken cancellationToken)
    {
        IAIContextResourceType? resourceType = _resourceTypes.GetById(resourceTypeId);
        if (resourceType is null || resourceType.IsInternal)
        {
            throw AIAttachmentForbiddenException.NotUsable();
        }

        // Settings that name nothing read nothing.
        if (settings is null)
        {
            return;
        }

        bool usable;
        try
        {
            usable = await CanUseAsync(resourceType, settings, cancellationToken);
        }
        catch (Exception ex) when (ex is InvalidOperationException or JsonException)
        {
            throw AIAttachmentForbiddenException.NotUsable(ex);
        }

        if (!usable)
        {
            throw AIAttachmentForbiddenException.NotUsable();
        }
    }

    private async Task<bool> CanUseAsync(IAIContextResourceType resourceType, object settings, CancellationToken cancellationToken)
    {
        // The built-in content and media types are checked for permission alone, so an unpublished item
        // the user can read is still allowed.
        if (resourceType.SettingsType == typeof(ContentResourceSettings))
        {
            // The document picker leaves an empty string once its pick is removed.
            if (HasBlankContentId(settings))
            {
                return true;
            }

            var contentId = _modelResolver.ResolveModel<ContentResourceSettings>(settings)?.ContentId;
            return contentId is null
                || await _readAuthorizer.CanReadContentAsync(contentId.Value)
                || IsGone(contentId.Value, UmbracoObjectTypes.Document);
        }

        if (resourceType.SettingsType == typeof(MediaResourceSettings))
        {
            foreach (var picked in _modelResolver.ResolveModel<MediaResourceSettings>(settings)?.Media ?? [])
            {
                if (picked.MediaKey is { } mediaKey
                    && !await _readAuthorizer.CanReadMediaAsync(mediaKey)
                    && !IsGone(mediaKey, UmbracoObjectTypes.Media))
                {
                    return false;
                }
            }

            return true;
        }

        // Any other type applies its own per-user checks when it resolves, and gives nothing when denied.
        return await resourceType.ResolveDataAsync(settings, cancellationToken) is not null;
    }
}
