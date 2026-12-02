using Moq;

using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Entities;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Tests.Unit.Tools.Umbraco;

/// <summary>
/// Builds the lightweight document entities and entity service the tree tools read, drafts included.
/// </summary>
internal static class TestDocumentEntities
{
    public static IDocumentEntitySlim Create(
        Guid key,
        string name,
        string path,
        bool published = false,
        bool edited = true,
        string contentTypeAlias = "page",
        int sortOrder = 0,
        int id = 0,
        IReadOnlyDictionary<string, string>? cultureNames = null,
        string[]? publishedCultures = null,
        string[]? editedCultures = null)
    {
        var mock = new Mock<IDocumentEntitySlim>();
        mock.SetupGet(x => x.Id).Returns(id);
        mock.SetupGet(x => x.Key).Returns(key);
        mock.SetupGet(x => x.CultureNames).Returns(cultureNames ?? new Dictionary<string, string>());
        // A page with per-culture names varies by culture; its published and edited cultures are explicit.
        mock.SetupGet(x => x.Variations).Returns(cultureNames is { Count: > 0 } ? ContentVariation.Culture : ContentVariation.Nothing);
        mock.SetupGet(x => x.PublishedCultures).Returns(publishedCultures ?? []);
        mock.SetupGet(x => x.EditedCultures).Returns(editedCultures ?? []);
        mock.SetupGet(x => x.Name).Returns(name);
        mock.SetupGet(x => x.Path).Returns(path);
        mock.SetupGet(x => x.Level).Returns(path.Split(',').Length - 1);
        mock.SetupGet(x => x.Published).Returns(published);
        mock.SetupGet(x => x.Edited).Returns(edited);
        mock.SetupGet(x => x.ContentTypeAlias).Returns(contentTypeAlias);
        mock.SetupGet(x => x.SortOrder).Returns(sortOrder);
        mock.SetupGet(x => x.UpdateDate).Returns(new DateTime(2026, 12, 2));
        return mock.Object;
    }

    /// <summary>
    /// Makes the entity service return the given entities by key, one query for a list of keys.
    /// </summary>
    public static void Register(this Mock<IEntityService> entityService, params IDocumentEntitySlim[] entities)
    {
        foreach (var entity in entities)
        {
            entityService.Setup(x => x.Get(entity.Key, UmbracoObjectTypes.Document)).Returns(entity);
        }

        entityService
            .Setup(x => x.GetAll(UmbracoObjectTypes.Document, It.IsAny<Guid[]>()))
            .Returns((UmbracoObjectTypes _, Guid[] keys) => entities.Where(e => keys.Contains(e.Key)));
    }
}
