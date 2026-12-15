using Shouldly;

using Umbraco.AI.Prompt.Web.Api.Management.Utils.Controllers;

using Xunit;

namespace Umbraco.AI.Prompt.Tests.Unit.Api.Management.Utils;

public class AliasLookupRankingTests
{
    [Fact]
    public void RankAliases_ExactMatchSortsAfterManyLongerMatches_IsReturnedFirst()
    {
        // umbraco/Umbraco.AI#873: "text" sorted A to Z behind every alias containing it, so the limit cut it.
        var aliases = Enumerable.Range(0, 30).Select(i => $"a{i:D2}Text").Append("text").ToList();

        var result = AliasLookupController.RankAliases(aliases, "text").ToList();

        result.Count.ShouldBe(AliasLookupController.MaxResults);
        result[0].ShouldBe("text");
    }

    [Fact]
    public void RankAliases_OrdersExactThenPrefixThenContains()
    {
        var result = AliasLookupController.RankAliases(["altText", "textBlock", "Text", "buttonText", "title"], "text");

        result.ShouldBe(["Text", "textBlock", "altText", "buttonText"]);
    }
}
