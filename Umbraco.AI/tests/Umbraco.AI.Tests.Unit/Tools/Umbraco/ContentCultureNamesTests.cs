using Moq;
using Shouldly;
using Umbraco.AI.Core.Tools.Umbraco;
using Umbraco.Cms.Core.PublishedCache;

namespace Umbraco.AI.Tests.Unit.Tools.Umbraco;

public class ContentCultureNamesTests
{
    private static readonly Dictionary<string, string> Names = new() { ["en-US"] = "Home", ["da-DK"] = "Forside" };

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("#")]
    public void ToUrlOrNull_MapsNoUrlAnswersToNull(string? url)
    {
        ContentCultureNames.ToUrlOrNull(url).ShouldBeNull();
    }

    [Fact]
    public void ToUrlOrNull_KeepsARealUrl()
    {
        ContentCultureNames.ToUrlOrNull("/da/forside/").ShouldBe("/da/forside/");
    }

    [Fact]
    public void GetUrl_ForACultureThePageIsNotPublishedIn_IsNullAndSkipsTheCache()
    {
        // Arrange: published in en-US only.
        var page = TestDocumentEntities.Create(
            Guid.NewGuid(), "Home", "-1,1100", published: true, cultureNames: Names, publishedCultures: ["en-US"]);
        var cache = new Mock<IPublishedContentCache>();

        // Act / Assert
        ContentCultureNames.IsPublished(page, "da-DK").ShouldBeFalse();
        ContentCultureNames.GetUrl(page, "da-DK", cache.Object).ShouldBeNull();
        cache.Verify(x => x.GetById(It.IsAny<Guid>()), Times.Never);
    }

    [Theory]
    [InlineData("en-US", true, true)]
    [InlineData("EN-us", true, true)]
    [InlineData("da-DK", true, false)]
    [InlineData("sv-SE", false, false)]
    public void PublishedState_FollowsTheResolvedCultureForAVariantPage(string culture, bool published, bool unpublishedChanges)
    {
        // Arrange: en-US and da-DK are published, only en-US has saved edits.
        var page = TestDocumentEntities.Create(
            Guid.NewGuid(),
            "Home",
            "-1,1100",
            published: true,
            cultureNames: Names,
            publishedCultures: ["en-US", "da-DK"],
            editedCultures: ["en-US"]);

        // Act / Assert
        ContentCultureNames.IsPublished(page, culture).ShouldBe(published);
        ContentCultureNames.HasUnpublishedChanges(page, culture).ShouldBe(unpublishedChanges);
    }

    [Fact]
    public void PublishedState_ForAnInvariantPage_IgnoresTheCulture()
    {
        // Arrange
        var page = TestDocumentEntities.Create(Guid.NewGuid(), "About", "-1,1101", published: true, edited: true);

        // Act / Assert
        ContentCultureNames.IsPublished(page, "da-DK").ShouldBeTrue();
        ContentCultureNames.HasUnpublishedChanges(page, "da-DK").ShouldBeTrue();
    }
}
