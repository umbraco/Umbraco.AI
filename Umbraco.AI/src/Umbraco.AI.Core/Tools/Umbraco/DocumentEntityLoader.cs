using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Entities;
using Umbraco.Cms.Core.Services;
using Umbraco.Extensions;

namespace Umbraco.AI.Core.Tools.Umbraco;

/// <summary>
/// Loads lightweight document entities (drafts included) for a list of keys.
/// </summary>
internal static class DocumentEntityLoader
{
    /// <summary>
    /// Loads the documents for the keys, returned in the order of the keys. Keys with no document are skipped.
    /// </summary>
    /// <remarks>
    /// Keys are loaded in groups, as SQL Server allows only about 2100 parameters in one query, and a
    /// folder can have more children than that.
    /// </remarks>
    public static List<IDocumentEntitySlim> LoadInOrder(IEntityService entityService, IReadOnlyList<Guid> keys)
    {
        var byKey = new Dictionary<Guid, IDocumentEntitySlim>();
        foreach (var group in keys.InGroupsOf(Cms.Core.Constants.Sql.MaxParameterCount))
        {
            foreach (var entity in entityService.GetAll(UmbracoObjectTypes.Document, group.ToArray()).OfType<IDocumentEntitySlim>())
            {
                byKey[entity.Key] = entity;
            }
        }

        return keys.Where(byKey.ContainsKey).Select(k => byKey[k]).ToList();
    }
}
