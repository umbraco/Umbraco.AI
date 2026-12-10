using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Entities;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Extensions;

namespace Umbraco.AI.Core.Tools.Umbraco;

/// <summary>
/// Picks the culture a find tool reports names and URLs in, and reads a draft-aware page's name in it.
/// </summary>
internal static class ContentCultureNames
{
    /// <summary>
    /// The culture to report in: the requested one, else the ambient variation context's (what
    /// <c>IPublishedContent.Name</c> reads). Null when neither is set, which means the default language.
    /// </summary>
    public static string? ResolveCulture(string? requested, IVariationContextAccessor variationContextAccessor)
    {
        if (!string.IsNullOrWhiteSpace(requested))
        {
            return requested.Trim();
        }

        var ambient = variationContextAccessor.VariationContext?.Culture;
        return string.IsNullOrWhiteSpace(ambient) ? null : ambient;
    }

    /// <summary>
    /// The page's name in the culture, from the slim entity's per-culture names (drafts included, no full
    /// content load). Falls back to the default-language name when the page has no name in that culture.
    /// </summary>
    public static string GetName(IDocumentEntitySlim entity, string? culture)
    {
        if (culture is not null)
        {
            foreach (var (isoCode, name) in entity.CultureNames)
            {
                if (string.Equals(isoCode, culture, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(name))
                {
                    return name;
                }
            }
        }

        return entity.Name ?? string.Empty;
    }

    /// <summary>
    /// Whether the page is published. For a page that varies by culture and a resolved culture, whether that
    /// culture is published, so this agrees with <see cref="GetUrl"/>.
    /// </summary>
    public static bool IsPublished(IDocumentEntitySlim entity, string? culture)
        => VariesByResolvedCulture(entity, culture)
            ? Contains(entity.PublishedCultures, culture!)
            : entity.Published;

    /// <summary>
    /// Whether the page is published and has saved changes that are not published yet, in the resolved
    /// culture for a page that varies by culture.
    /// </summary>
    public static bool HasUnpublishedChanges(IDocumentEntitySlim entity, string? culture)
        => IsPublished(entity, culture)
            && (VariesByResolvedCulture(entity, culture) ? Contains(entity.EditedCultures, culture!) : entity.Edited);

    /// <summary>
    /// The page's public URL in the culture, or null when it has none: it is not published (in that culture),
    /// is not in the published cache, or is unroutable (the CMS answers "#").
    /// </summary>
    public static string? GetUrl(IDocumentEntitySlim entity, string? culture, IPublishedContentCache? contentCache)
    {
        if (!IsPublished(entity, culture))
        {
            return null;
        }

        return ToUrlOrNull(contentCache?.GetById(entity.Key)?.Url(culture));
    }

    /// <summary>
    /// Maps the CMS's "no URL" answers (empty, or "#" for an unroutable or unpublished page) to null.
    /// </summary>
    public static string? ToUrlOrNull(string? url)
        => string.IsNullOrWhiteSpace(url) || url == global::Umbraco.Cms.Core.Constants.Routing.Unroutable ? null : url;

    private static bool VariesByResolvedCulture(IDocumentEntitySlim entity, string? culture)
        => culture is not null && entity.Variations.HasFlag(ContentVariation.Culture);

    private static bool Contains(IEnumerable<string> cultures, string culture)
        => cultures.Any(c => string.Equals(c, culture, StringComparison.OrdinalIgnoreCase));
}
