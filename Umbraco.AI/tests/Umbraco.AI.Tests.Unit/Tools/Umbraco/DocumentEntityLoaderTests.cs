using Moq;

using Shouldly;

using Umbraco.AI.Core.Tools.Umbraco;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Entities;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Tests.Unit.Tools.Umbraco;

public class DocumentEntityLoaderTests
{
    [Fact]
    public void LoadInOrder_With2500Keys_LoadsInGroupsOfAtMost2000AndKeepsKeyOrder()
    {
        // Arrange
        var keys = Enumerable.Range(0, 2500).Select(_ => Guid.NewGuid()).ToArray();
        var entitiesByKey = keys.ToDictionary(k => k, k => TestDocumentEntities.Create(k, "Page", "-1,1100"));
        var batchSizes = new List<int>();
        var entityService = new Mock<IEntityService>();
        entityService
            .Setup(x => x.GetAll(UmbracoObjectTypes.Document, It.IsAny<Guid[]>()))
            .Returns((UmbracoObjectTypes _, Guid[] batch) =>
            {
                batchSizes.Add(batch.Length);
                // Return in reverse, as the database makes no promise about order.
                return batch.Reverse().Select(k => (IEntitySlim)entitiesByKey[k]);
            });

        // Act
        var result = DocumentEntityLoader.LoadInOrder(entityService.Object, keys);

        // Assert
        batchSizes.ShouldBe([2000, 500]);
        result.Select(e => e.Key).ShouldBe(keys);
    }

    [Fact]
    public void LoadInOrder_WithNoKeys_DoesNotQuery()
    {
        // Arrange
        var entityService = new Mock<IEntityService>();

        // Act
        var result = DocumentEntityLoader.LoadInOrder(entityService.Object, []);

        // Assert
        result.ShouldBeEmpty();
        entityService.Verify(x => x.GetAll(It.IsAny<UmbracoObjectTypes>(), It.IsAny<Guid[]>()), Times.Never);
    }
}
