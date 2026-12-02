using Microsoft.Extensions.Options;

using Umbraco.Cms.Core.Actions;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Core.Tools.Umbraco;

/// <summary>
/// Refuses a write to a shared property (one that doesn't vary by culture) on a culture-variant item
/// when the CMS would silently drop it. Mirrors <c>ContentEditingServiceBase.EnsureOnlyAllowedFieldsAreUpdated</c>:
/// <c>AllowEditInvariantFromNonDefault</c> is off and the user may not edit the default language. The
/// backoffice shows such a property as read-only; without this check the save reports success while the
/// old value is kept.
/// </summary>
internal static class SharedPropertyEditGuard
{
    internal const string RefusalMessage =
        "Shared properties can only be edited in the default language. This user cannot edit the default language, " +
        "so this change cannot be made by them. Tell the user to ask someone with access to the default language.";

    /// <summary>
    /// Checks the given property aliases of an item.
    /// </summary>
    /// <returns>The refusal message when a shared property would be dropped; otherwise <c>null</c>.</returns>
    public static async Task<string?> CheckAsync(
        IContent content,
        IEnumerable<string> propertyAliases,
        IOptionsMonitor<ContentSettings> contentSettings,
        IUmbracoWriteAuthorizer authorizer,
        ILanguageService languageService)
    {
        if (contentSettings.CurrentValue.AllowEditInvariantFromNonDefault
            || !content.ContentType.Variations.HasFlag(ContentVariation.Culture))
        {
            return null;
        }

        var aliases = propertyAliases.ToHashSet();
        var touchesSharedProperty = content.Properties.Any(p =>
            aliases.Contains(p.Alias) && !p.PropertyType.Variations.HasFlag(ContentVariation.Culture));
        if (!touchesSharedProperty)
        {
            return null;
        }

        var defaultIsoCode = await languageService.GetDefaultIsoCodeAsync();
        if (string.IsNullOrEmpty(defaultIsoCode))
        {
            return null;
        }

        var access = await authorizer.AuthorizeContentAsync(ActionUpdate.ActionLetter, content.Key, [defaultIsoCode]);
        return access.IsAuthorized ? null : RefusalMessage;
    }
}
