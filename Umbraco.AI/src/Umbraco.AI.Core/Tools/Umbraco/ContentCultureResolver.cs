using Umbraco.Cms.Core.Actions;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Core.Tools.Umbraco;

/// <summary>
/// Outcome of resolving the culture a content write targets.
/// </summary>
/// <param name="Success">Whether the write may go ahead.</param>
/// <param name="Culture">The culture to write to, spelled as the item or the site language spells it. Null for invariant writes.</param>
/// <param name="IsNewCulture">True when the item has no version in <see cref="Culture"/> yet and the write would create it.</param>
/// <param name="Error">Why the write was refused.</param>
internal sealed record ContentCultureResolution(bool Success, string? Culture, bool IsNewCulture, string? Error)
{
    public static ContentCultureResolution Resolved(string? culture, bool isNew = false) => new(true, culture, isNew, null);

    public static ContentCultureResolution Refused(string error) => new(false, null, false, error);
}

/// <summary>
/// Decides which culture a content write lands in, so a wrong guess never quietly creates a new
/// language version. A culture the item already has is matched case-insensitively. A culture it lacks
/// is only accepted when <c>update_umbraco_content</c> adds it with a name, it is a configured language,
/// the type varies by culture and the user may edit that language — otherwise the write is refused and
/// the error lists the item's cultures and the ones the user could add. Whatever culture it settles on, it
/// also checks the user may edit that language, so callers need no access check of their own.
/// </summary>
internal static class ContentCultureResolver
{
    public static async Task<ContentCultureResolution> ResolveAsync(
        IContent content,
        Guid contentKey,
        string? culture,
        bool allowNewCulture,
        IUmbracoWriteAuthorizer authorizer,
        ILanguageService languageService)
    {
        var resolution = await ResolveCultureAsync(content, contentKey, culture, allowNewCulture, authorizer, languageService);
        if (!resolution.Success || resolution.Culture is null || resolution.IsNewCulture)
        {
            // A new culture was already access-checked while being accepted.
            return resolution;
        }

        // The language the write lands in is only known now. Check the user may edit it, like the
        // backoffice does; otherwise the CMS quietly drops the change and the save looks successful.
        var access = await authorizer.AuthorizeContentAsync(ActionUpdate.ActionLetter, contentKey, [resolution.Culture]);
        return access.IsAuthorized ? resolution : ContentCultureResolution.Refused(access.Message!);
    }

    /// <summary>
    /// The cultures a publish or unpublish touches, for the user's language access check. When a culture
    /// is given, that one. Otherwise, for an item that varies by culture, every culture the item has, as the
    /// CMS acts on all of them. Null for invariant items (no language to check).
    /// </summary>
    public static async Task<IReadOnlyCollection<string>?> GetAffectedCulturesAsync(
        IContentEditingService contentEditingService, Guid key, string? culture)
    {
        if (!string.IsNullOrWhiteSpace(culture))
        {
            return [culture];
        }

        var content = await contentEditingService.GetAsync(key);
        if (content is null || !content.ContentType.Variations.HasFlag(ContentVariation.Culture))
        {
            return null;
        }

        return content.AvailableCultures.ToArray();
    }

    private static async Task<ContentCultureResolution> ResolveCultureAsync(
        IContent content,
        Guid contentKey,
        string? culture,
        bool allowNewCulture,
        IUmbracoWriteAuthorizer authorizer,
        ILanguageService languageService)
    {
        var variesByCulture = content.ContentType.Variations.HasFlag(ContentVariation.Culture);
        var requested = string.IsNullOrWhiteSpace(culture) ? null : culture.Trim();

        // The CMS expects no culture for invariant content, so a culture passed for it is ignored.
        if (!variesByCulture)
        {
            return ContentCultureResolution.Resolved(null);
        }

        var itemCultures = content.AvailableCultures.ToArray();

        if (requested is null)
        {
            // A missing culture reads every culture-variant property as empty, which surfaces as
            // misleading errors further down (e.g. "Block was not found"), so use the item's only
            // culture when there is one, and otherwise ask for it, listing the options.
            return itemCultures.Length switch
            {
                1 => ContentCultureResolution.Resolved(itemCultures[0]),
                0 => ContentCultureResolution.Refused("This content item varies by culture, so a Culture is required."),
                _ => ContentCultureResolution.Refused(
                    $"This content item varies by culture, so a Culture is required. Available cultures: {string.Join(", ", itemCultures)}."),
            };
        }

        var existing = itemCultures.FirstOrDefault(c => string.Equals(c, requested, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            return ContentCultureResolution.Resolved(existing);
        }

        // The item has no version in this language.
        var languages = (await languageService.GetAllAsync()).Select(l => l.IsoCode).ToArray();
        var configured = languages.FirstOrDefault(c => string.Equals(c, requested, StringComparison.OrdinalIgnoreCase));

        if (allowNewCulture
            && configured is not null
            && (await authorizer.AuthorizeContentAsync(ActionUpdate.ActionLetter, contentKey, [configured])).IsAuthorized)
        {
            return ContentCultureResolution.Resolved(configured, isNew: true);
        }

        var addable = new List<string>();
        foreach (var language in languages.Where(l => !itemCultures.Contains(l, StringComparer.OrdinalIgnoreCase)))
        {
            if ((await authorizer.AuthorizeContentAsync(ActionUpdate.ActionLetter, contentKey, [language])).IsAuthorized)
            {
                addable.Add(language);
            }
        }

        var message = $"This content item has no '{requested}' version. " +
            (itemCultures.Length == 0
                ? "It has no cultures yet. "
                : $"Its cultures: {string.Join(", ", itemCultures)}. ") +
            (addable.Count == 0
                ? "You may not add any other cultures. "
                : $"Cultures you may add: {string.Join(", ", addable)}. ") +
            "To add a translation, use update_umbraco_content with both Culture and Name.";
        return ContentCultureResolution.Refused(message);
    }
}
