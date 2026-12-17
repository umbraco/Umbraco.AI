// MT15 — The section scanner finds Markdown heading lines in a resource's text (AC1, AC6)
using Umbraco.AI.Core.Tools.Context;

namespace Umbraco.AI.Tests.Unit.Tools.Context;

public class AIContextSectionScannerTests
{
    public class GivenATextWithHeadings
    {
        private const string Text = "# One\nbody\n## Two ##\nbody\n###### Six\n";

        [Fact]
        public void TheTitlesAreListedInOrder()
            => AIContextSectionScanner.Scan(Text, 100).Select(s => s.Title).ShouldBe(["One", "Two", "Six"]);

        [Fact]
        public void TheLevelsAreTheNumberOfHashes()
            => AIContextSectionScanner.Scan(Text, 100).Select(s => s.Level).ShouldBe([1, 2, 6]);

        [Fact]
        public void TheOffsetsAreTheStartOfEachHeadingLine()
            => AIContextSectionScanner.Scan(Text, 100).Select(s => s.Offset).ShouldBe([0, Text.IndexOf("## Two", StringComparison.Ordinal), Text.IndexOf("######", StringComparison.Ordinal)]);
    }

    public class GivenLookalikes
    {
        [Fact]
        public void AHashtagWithoutASpaceIsNotAHeading()
            => AIContextSectionScanner.Scan("#hashtag\n####### seven\n", 100).ShouldBeEmpty();

        [Fact]
        public void AHeadingInABacktickFenceIsSkipped()
            => AIContextSectionScanner.Scan("```\n# code\n```\n# Real\n", 100).Select(s => s.Title).ShouldBe(["Real"]);

        [Fact]
        public void AHeadingInATildeFenceIsSkipped()
            => AIContextSectionScanner.Scan("~~~\n# code\n~~~\n# Real\n", 100).Select(s => s.Title).ShouldBe(["Real"]);

        [Fact]
        public void AShorterFenceDoesNotCloseALongerOne()
            => AIContextSectionScanner.Scan("````\n```\n# code\n````\n# Real\n", 100).Select(s => s.Title).ShouldBe(["Real"]);

        [Fact]
        public void AnUnclosedFenceHidesTheRest()
            => AIContextSectionScanner.Scan("# Real\n```\n# code\n", 100).Select(s => s.Title).ShouldBe(["Real"]);

        [Fact]
        public void AnEmptyHeadingIsSkipped()
            => AIContextSectionScanner.Scan("#\n## \n", 100).ShouldBeEmpty();
    }

    public class GivenWindowsLineBreaks
    {
        private const string Text = "# One\r\nbody\r\n## Two\r\n";

        [Fact]
        public void TheTitleHasNoCarriageReturn()
            => AIContextSectionScanner.Scan(Text, 100)[1].Title.ShouldBe("Two");

        [Fact]
        public void TheOffsetCountsTheCarriageReturns()
            => AIContextSectionScanner.Scan(Text, 100)[1].Offset.ShouldBe(Text.IndexOf("## Two", StringComparison.Ordinal));
    }

    public class GivenMoreHeadingsThanTheCap
    {
        private static string Headings(int count, int level) => string.Concat(Enumerable.Range(0, count).Select(i => $"{new string('#', level)} H{i}\n"));

        [Fact]
        public void TheDeepestLevelsAreDroppedFirst()
            => AIContextSectionScanner.Scan(Headings(2, 1) + Headings(5, 2) + Headings(5, 3), 8).Select(s => s.Level).Max().ShouldBe(2);

        [Fact]
        public void AllLevelsThatFitAreKept()
            => AIContextSectionScanner.Scan(Headings(2, 1) + Headings(5, 2) + Headings(5, 3), 8).Count.ShouldBe(7);

        [Fact]
        public void WhenTheTopLevelAloneOverflows_ItIsCutToTheCap()
            => AIContextSectionScanner.Scan(Headings(10, 1), 4).Count.ShouldBe(4);

        [Fact]
        public void WhenTheTopLevelIsNotOneAndOverflows_ItIsStillCutToTheCap()
            => AIContextSectionScanner.Scan(Headings(10, 3), 4).Count.ShouldBe(4);
    }
}
