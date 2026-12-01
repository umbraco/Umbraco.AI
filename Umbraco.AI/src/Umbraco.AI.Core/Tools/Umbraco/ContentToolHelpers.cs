using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using Umbraco.Cms.Core.Web;
using Umbraco.Extensions;

namespace Umbraco.AI.Core.Tools.Umbraco;

/// <summary>
/// Shared helper methods for content tools.
/// </summary>
internal static class ContentToolHelpers
{
    /// <summary>
    /// Builds a breadcrumb path string for a content item (e.g., "Home > About > Team").
    /// </summary>
    /// <param name="content">The published content item.</param>
    /// <returns>A breadcrumb path string.</returns>
    public static string GetContentPath(IPublishedContent content)
    {
        var ancestors = content.Ancestors();
        var pathParts = ancestors.Reverse().Select(a => a.Name).ToList();
        pathParts.Add(content.Name);
        return string.Join(" > ", pathParts);
    }

    /// <summary>
    /// Builds an <see cref="UmbracoContentItem"/> from a published content item in the ambient
    /// variation context, extracting all properties and parent info.
    /// </summary>
    /// <param name="content">The published content item.</param>
    /// <returns>A fully populated content item.</returns>
    public static UmbracoContentItem BuildContentItem(IPublishedContent content)
        => BuildContentItem(content, null, null);

    /// <summary>
    /// Builds an <see cref="UmbracoContentItem"/> from a published content item,
    /// extracting all properties and parent info. When a culture is given, the ambient variation
    /// context is set to it while the item is built, because property value converters, the name,
    /// the URL and the breadcrumb read the culture from the context rather than from an argument.
    /// </summary>
    /// <param name="content">The published content item.</param>
    /// <param name="variationContextAccessor">Accessor for the ambient variation context.</param>
    /// <param name="culture">Optional culture for variant content.</param>
    /// <returns>A fully populated content item.</returns>
    public static UmbracoContentItem BuildContentItem(
        IPublishedContent content,
        IVariationContextAccessor? variationContextAccessor,
        string? culture)
    {
        var original = variationContextAccessor?.VariationContext;
        var setCulture = variationContextAccessor is not null && !string.IsNullOrWhiteSpace(culture);
        if (setCulture)
        {
            variationContextAccessor!.VariationContext = new VariationContext(culture!, original?.Segment);
        }

        try
        {
            var properties = PropertyValueFormatter.ExtractProperties(content, culture);

            var parentInfo = content.Parent() is { } parent
                ? new ContentParentItem(parent.Key, parent.Name)
                : null;

            return new UmbracoContentItem(
                content.Key,
                content.Name,
                content.ContentType.Alias,
                content.Url(),
                content.CreateDate,
                content.UpdateDate,
                content.Level,
                GetContentPath(content),
                parentInfo,
                properties)
            {
                Cultures = BuildCultures(content),
            };
        }
        finally
        {
            if (setCulture)
            {
                variationContextAccessor!.VariationContext = original;
            }
        }
    }

    /// <summary>
    /// Builds an <see cref="UmbracoContentItem"/> from a draft/business-layer content item — the shape
    /// returned by <c>IContentEditingService.CreateAsync</c>/<c>UpdateAsync</c>, which may not be
    /// published yet. Unlike the <see cref="IPublishedContent"/> overload, this never has a resolvable
    /// URL, and its <c>Path</c> is the raw comma-separated id path (e.g. <c>"-1,1063,1064"</c>) rather
    /// than a friendly breadcrumb — resolving ancestor names would need extra content-service lookups
    /// this static helper has no way to make, and the confirmation payload a write tool returns doesn't
    /// need it. Parent info is omitted (the caller already knows the parent key it just passed in). Use
    /// <see cref="BuildEnrichedContentItem"/> instead for an ad-hoc lookup that doesn't already know these.
    /// </summary>
    /// <param name="content">The draft content item.</param>
    /// <param name="culture">Optional culture for variant content.</param>
    /// <param name="defaultCulture">The site's default culture code, to flag it in the item's cultures.</param>
    /// <returns>A content item populated from the draft/business-layer model.</returns>
    public static UmbracoContentItem BuildContentItem(IContent content, string? culture = null, string? defaultCulture = null)
    {
        var properties = ExtractDraftProperties(content, culture);

        return new UmbracoContentItem(
            content.Key,
            content.GetCultureName(culture) ?? content.Name ?? string.Empty,
            content.ContentType.Alias,
            null,
            content.CreateDate,
            content.UpdateDate,
            content.Level,
            content.Path,
            null,
            properties)
        {
            Cultures = BuildCultures(content, defaultCulture),
        };
    }

    /// <summary>
    /// Lists the cultures a draft item has a version in, or null when it doesn't vary by culture.
    /// </summary>
    internal static IReadOnlyList<ContentCultureItem>? BuildCultures(IContent content, string? defaultCulture)
    {
        if (!content.ContentType.Variations.HasFlag(ContentVariation.Culture))
        {
            return null;
        }

        return content.AvailableCultures
            .Select(c => new ContentCultureItem(
                c,
                content.GetCultureName(c),
                content.IsCulturePublished(c),
                defaultCulture is null ? null : string.Equals(c, defaultCulture, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    /// <summary>
    /// Lists the cultures a published item has a version in, or null when it doesn't vary by culture.
    /// A published item's cultures are all published.
    /// </summary>
    private static IReadOnlyList<ContentCultureItem>? BuildCultures(IPublishedContent content)
    {
        if (!content.ContentType.VariesByCulture() || content.Cultures.Count == 0)
        {
            return null;
        }

        return content.Cultures
            .Select(c => new ContentCultureItem(c.Key, c.Value.Name, true, null))
            .ToList();
    }

    /// <summary>
    /// Builds an <see cref="UmbracoContentItem"/> from a draft/business-layer content item for an ad-hoc
    /// lookup (e.g. <c>get_umbraco_content</c>), where — unlike a write tool — the caller doesn't already
    /// know the item's parent or location, and where consistency with <see cref="BuildContentItem(IPublishedContent, IVariationContextAccessor?, string?)"/>
    /// matters: a model calling <c>get_content_by_route</c> and <c>get_umbraco_content</c> for the same
    /// item should see the same property representation either way.
    /// </summary>
    /// <remarks>
    /// Fetches the item from the published cache in <b>preview</b> mode
    /// (<c>IPublishedCache.GetById(bool preview, Guid contentId)</c> with <c>preview: true</c>), which resolves the
    /// same friendly, nested property values (media/content pickers, blocks) as the non-preview overload
    /// — and, unlike the non-preview default, is populated for any saved content regardless of publish
    /// state (Umbraco's nucache covers drafts too). <see cref="UmbracoContentItem.Url"/> is still nulled
    /// out unless the item (and requested culture) is actually published, since preview-fetching alone
    /// doesn't mean there's a live URL. Falls back to raw stored property values, with a breadcrumb/parent
    /// resolved via <see cref="IContentService.GetAncestors(IContent)"/> instead, only for the rare case
    /// where the item isn't in the nucache at all yet.
    /// </remarks>
    /// <param name="content">The draft content item.</param>
    /// <param name="contentService">Used to resolve ancestors for the breadcrumb/parent info in the fallback path.</param>
    /// <param name="umbracoContextFactory">Used to resolve the item from the published cache in preview mode.</param>
    /// <param name="variationContextAccessor">Sets the requested culture as the ambient variation context while the published item is built.</param>
    /// <param name="culture">Optional culture for variant content.</param>
    /// <param name="defaultCulture">The site's default culture code, to flag it in the item's cultures.</param>
    /// <returns>A fully populated content item, enriched with breadcrumb/parent/URL where resolvable.</returns>
    public static UmbracoContentItem BuildEnrichedContentItem(
        IContent content,
        IContentService contentService,
        IUmbracoContextFactory umbracoContextFactory,
        IVariationContextAccessor variationContextAccessor,
        string? culture = null,
        string? defaultCulture = null)
    {
        // Ensure UmbracoContext exists — not automatically created for backoffice API requests, and
        // never created at all when this is invoked from Umbraco.Automate's background dispatcher. A
        // no-op if a context is already ambient.
        using var contextReference = umbracoContextFactory.EnsureUmbracoContext();
        IPublishedContent? previewContent = contextReference.UmbracoContext.Content?.GetById(true, content.Key);

        if (previewContent is not null)
        {
            var isPublished = culture is null ? content.Published : content.IsCulturePublished(culture);
            var item = BuildContentItem(previewContent, variationContextAccessor, culture) with
            {
                // The draft's own cultures, including ones that exist but aren't published yet.
                Cultures = BuildCultures(content, defaultCulture),
            };
            return isPublished ? item : item with { Url = null };
        }

        // Fallback: the item isn't in the nucache yet (e.g. created moments ago and the cache hasn't
        // caught up). Raw stored values, but the breadcrumb/parent still come from the business layer
        // rather than being omitted, since IContentService.GetAncestors doesn't depend on the cache.
        var properties = ExtractDraftProperties(content, culture);

        var ancestors = contentService.GetAncestors(content).OrderBy(a => a.Level).ToList();

        var parentInfo = ancestors.Count > 0
            ? new ContentParentItem(ancestors[^1].Key, ancestors[^1].GetCultureName(culture) ?? ancestors[^1].Name ?? string.Empty)
            : null;

        var pathParts = ancestors.Select(a => a.GetCultureName(culture) ?? a.Name ?? string.Empty).ToList();
        pathParts.Add(content.GetCultureName(culture) ?? content.Name ?? string.Empty);
        var breadcrumb = string.Join(" > ", pathParts);

        return new UmbracoContentItem(
            content.Key,
            content.GetCultureName(culture) ?? content.Name ?? string.Empty,
            content.ContentType.Alias,
            null,
            content.CreateDate,
            content.UpdateDate,
            content.Level,
            breadcrumb,
            parentInfo,
            properties)
        {
            Cultures = BuildCultures(content, defaultCulture),
        };
    }

    /// <summary>
    /// Builds an <see cref="UmbracoMediaItem"/> from a media business-layer model — the shape returned
    /// by <c>IMediaEditingService.CreateAsync</c>/<c>UpdateAsync</c>. Media has no culture/publish
    /// concept, so this is simpler than the content overloads.
    /// </summary>
    /// <param name="media">The media item.</param>
    /// <returns>A media item populated from the business-layer model.</returns>
    public static UmbracoMediaItem BuildMediaItem(IMedia media)
    {
        var properties = ExtractDraftProperties(media, culture: null);

        return new UmbracoMediaItem(
            media.Key,
            media.Name ?? string.Empty,
            media.ContentType.Alias,
            media.CreateDate,
            media.UpdateDate,
            properties);
    }

    /// <summary>
    /// Extracts raw property values from a draft/business-layer content or media item. Unlike
    /// <see cref="PropertyValueFormatter.ExtractProperties(IPublishedContent, string?)"/>, this does
    /// not resolve media pickers/content pickers/blocks into friendly nested shapes — those resolutions
    /// depend on the published cache, which a draft item may never have been through. Values are
    /// returned as stored (e.g. a block property's raw JSON envelope, a media picker's raw UDI list).
    /// </summary>
    private static IReadOnlyList<ContentPropertyItem> ExtractDraftProperties(IContentBase content, string? culture)
    {
        var properties = new List<ContentPropertyItem>();

        foreach (var property in content.Properties)
        {
            properties.Add(new ContentPropertyItem(
                property.Alias,
                property.PropertyType.PropertyEditorAlias,
                property.GetValue(culture)));
        }

        return properties;
    }

    /// <summary>
    /// Gets the item's current name for the edited culture, to send back on a save that isn't renaming it.
    /// On a culture-variant item <see cref="IContentBase.Name"/> holds the default language's name, so
    /// sending that for another culture would rename it. A culture with no name yet falls back to the
    /// default language's name, since the CMS needs one to create the variant.
    /// </summary>
    public static string GetCurrentName(IContentBase item, string? culture)
        => (culture is null ? item.Name : item.GetCultureName(culture) ?? item.Name) ?? string.Empty;

    /// <summary>
    /// The cultures a publish or unpublish touches, for the user's language access check. When a culture
    /// is given, that one. When it isn't and <paramref name="expandToAllCultures"/> is set (unpublish) and the
    /// item varies by culture, every culture the item has, as the CMS acts on all of them. Null for invariant items (no language to check).
    /// </summary>
    public static async Task<IReadOnlyCollection<string>?> GetAffectedCulturesAsync(
        IContentEditingService contentEditingService, Guid key, string? culture, bool expandToAllCultures = true)
    {
        if (!string.IsNullOrWhiteSpace(culture))
        {
            return [culture];
        }

        if (!expandToAllCultures)
        {
            return null;
        }

        var content = await contentEditingService.GetAsync(key);
        if (content is null || !content.ContentType.Variations.HasFlag(ContentVariation.Culture))
        {
            return null;
        }

        return content.AvailableCultures.ToArray();
    }

    /// <summary>
    /// Gets the key of the content item's current template. ContentEditingService treats a null
    /// <see cref="Umbraco.Cms.Core.Models.ContentEditing.ContentUpdateModel.TemplateKey"/> as "no template"
    /// and clears it on every save, so an update that leaves it out silently unassigns the template and
    /// the page stops rendering.
    /// </summary>
    public static async Task<Guid?> GetTemplateKeyAsync(ITemplateService templateService, IContent content)
        => content.TemplateId is { } templateId
            ? (await templateService.GetAsync(templateId))?.Key
            : null;

    /// <summary>
    /// Maps a content/media editing failure status to a human-readable message for a tool result.
    /// </summary>
    public static string ToMessage(this ContentEditingOperationStatus status) => status switch
    {
        ContentEditingOperationStatus.ContentTypeNotFound => "The specified content type was not found.",
        ContentEditingOperationStatus.ParentNotFound => "The specified parent item was not found.",
        ContentEditingOperationStatus.ParentInvalid => "The specified parent is not valid for this operation.",
        ContentEditingOperationStatus.NotFound => "The specified item was not found.",
        ContentEditingOperationStatus.NotAllowed => "This operation is not allowed here (permission or structural constraint).",
        ContentEditingOperationStatus.PropertyTypeNotFound => "One of the supplied property aliases does not exist on this content type.",
        ContentEditingOperationStatus.PropertyValidationError => "One or more property values failed validation.",
        ContentEditingOperationStatus.InvalidCulture => "The specified culture is invalid or not configured.",
        ContentEditingOperationStatus.InTrash => "This item is in the recycle bin and cannot be edited.",
        ContentEditingOperationStatus.NotInTrash => "This item is not in the recycle bin.",
        ContentEditingOperationStatus.DuplicateKey => "An item with the same key already exists.",
        ContentEditingOperationStatus.DuplicateName => "An item with the same name already exists at this level.",
        ContentEditingOperationStatus.CannotDeleteWhenReferenced => "This item cannot be deleted because it is referenced by other items.",
        ContentEditingOperationStatus.CannotMoveToRecycleBinWhenReferenced => "This item cannot be deleted because it is referenced by other items.",
        ContentEditingOperationStatus.CancelledByNotification => "The operation was cancelled by a notification handler.",
        ContentEditingOperationStatus.TemplateNotFound => "This item's template no longer exists.",
        ContentEditingOperationStatus.TemplateNotAllowed => "This item's template is no longer allowed on its content type. An editor must pick an allowed template before changes can be saved.",
        _ => $"Operation failed: {status}.",
    };

    /// <summary>
    /// Maps a content publishing failure status to a human-readable message for a tool result.
    /// </summary>
    public static string ToMessage(this ContentPublishingOperationStatus status) => status switch
    {
        ContentPublishingOperationStatus.ContentNotFound => "The specified content item was not found.",
        ContentPublishingOperationStatus.ContentInvalid => "This content item is invalid and cannot be published.",
        ContentPublishingOperationStatus.NothingToPublish => "There is nothing to publish for this content item.",
        ContentPublishingOperationStatus.MandatoryCultureMissing => "A mandatory culture is missing from this content item.",
        ContentPublishingOperationStatus.InvalidCulture => "The specified culture is invalid or not configured.",
        ContentPublishingOperationStatus.CultureMissing => "The specified culture is missing from this content item.",
        ContentPublishingOperationStatus.InTrash => "This item is in the recycle bin and cannot be published.",
        ContentPublishingOperationStatus.PathNotPublished => "The parent content must be published before this item can be published.",
        ContentPublishingOperationStatus.UnsavedChanges => "This item has unsaved changes that must be saved before publishing.",
        ContentPublishingOperationStatus.CannotUnpublishWhenReferenced => "This item cannot be unpublished because it is referenced by other items.",
        ContentPublishingOperationStatus.CancelledByEvent => "The operation was cancelled by an event handler.",
        _ => $"Operation failed: {status}.",
    };
}

/// <summary>
/// A media item, as returned by the media write tools.
/// </summary>
/// <param name="Key">The unique key of the media item.</param>
/// <param name="Name">The name of the media item.</param>
/// <param name="MediaType">The media type alias.</param>
/// <param name="CreateDate">The creation date.</param>
/// <param name="UpdateDate">The last update date.</param>
/// <param name="Properties">The media item's properties with their raw stored values.</param>
public record UmbracoMediaItem(
    Guid Key,
    string Name,
    string MediaType,
    DateTime CreateDate,
    DateTime UpdateDate,
    IReadOnlyList<ContentPropertyItem> Properties);
