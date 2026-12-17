// MT4 — PDF text keeps its pages (AC1-AC3), with MT1 AC2's PDF read through the real handler.
//
// PDFs are built in the test with PdfPig's PdfDocumentBuilder, so no binary fixture is checked in.
using System.Text;

using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

using Umbraco.AI.Core.FileProcessing;
using Umbraco.AI.Core.Tools.Context;

namespace Umbraco.AI.Tests.Unit.FileProcessing;

public class PdfFileProcessingHandlerTests
{
    private const string Pdf = "application/pdf";

    private static byte[] BuildPdf(params Action<PdfPageBuilder, PdfDocumentBuilder.AddedFont>[] pages)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        foreach (var write in pages)
        {
            write(builder.AddPage(PageSize.A4), font);
        }

        return builder.Build();
    }

    private static Action<PdfPageBuilder, PdfDocumentBuilder.AddedFont> PageWith(string text)
        => (page, font) => page.AddText(text, 12, new PdfPoint(50, 780), font);

    private static Task<AIFileProcessingResult> ReadAsync(byte[] pdf)
        => new PdfFileProcessingHandler().ProcessAsync(pdf, Pdf, "playbook.pdf");

    public class GivenAPageWithAHeadingParagraphsAndATwoColumnTable
    {
        private readonly Task<AIFileProcessingResult> _result = ReadAsync(BuildPdf((page, font) =>
        {
            page.AddText("Pricing", 18, new PdfPoint(50, 780), font);
            page.AddText("First paragraph of text.", 12, new PdfPoint(50, 750), font);
            page.AddText("Second paragraph of text.", 12, new PdfPoint(50, 730), font);
            page.AddText("Basic", 12, new PdfPoint(50, 690), font);
            page.AddText("10 EUR", 12, new PdfPoint(300, 690), font);
        }));

        private async Task<string[]> LinesAsync() => (await _result).Content.Split('\n', StringSplitOptions.TrimEntries);

        [Fact]
        public async Task TheHeadingIsItsOwnLine()
            => (await LinesAsync()).ShouldContain("Pricing");

        [Fact]
        public async Task EachParagraphLineIsItsOwnLine()
            => (await LinesAsync()).ShouldContain("Second paragraph of text.");

        [Fact]
        public async Task TableRowsStayOnOneLine()
            => (await LinesAsync()).Single(l => l.Contains("Basic")).ShouldContain("10 EUR");
    }

    public class GivenAThreePagePdf
    {
        private readonly byte[] _pdf = BuildPdf(PageWith("one"), PageWith("two"), PageWith("three"));

        [Fact]
        public async Task PageTwoStartsWithItsPageLine()
            => (await ReadAsync(_pdf)).Content.ShouldContain("--- Page 2 ---" + "\n" + "two");

        [Fact]
        public async Task PageThreeStartsWithItsPageLine()
            => (await ReadAsync(_pdf)).Content.ShouldContain("--- Page 3 ---" + "\n" + "three");

        [Fact]
        public async Task PageOneHasNoPageLine()
            => (await ReadAsync(_pdf)).Content.ShouldNotContain("--- Page 1 ---");

        [Fact]
        public async Task ThePageCountIsThree()
            => (await ReadAsync(_pdf)).PageCount.ShouldBe(3);
    }

    public class GivenAHundredPageTextPdf
    {
        // SPEC target 4: the first read of a 100-page text PDF takes under 5 seconds.
        [Fact]
        public async Task ItIsReadInUnderFiveSeconds()
        {
            var pages = Enumerable.Range(1, 100)
                .Select(n => (Action<PdfPageBuilder, PdfDocumentBuilder.AddedFont>)((page, font) =>
                {
                    for (var line = 0; line < 45; line++)
                    {
                        page.AddText($"Page {n} line {line}: the quick brown fox jumps over the lazy dog.", 10, new PdfPoint(50, 800 - (line * 16)), font);
                    }
                }))
                .ToArray();
            var pdf = BuildPdf(pages);

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            var result = await ReadAsync(pdf);
            stopwatch.Stop();

            Console.WriteLine($"100-page PDF text extraction: {stopwatch.ElapsedMilliseconds} ms");
            result.PageCount.ShouldBe(100);
            stopwatch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(5));
        }
    }

    /// <summary>A bookmark for the raw PDF writer: a title, the 1-based page it points at, and its children.</summary>
    private sealed record Mark(string Title, int Page, params Mark[] Children);

    // PdfDocumentBuilder cannot write an /Outlines tree, so bookmarked PDFs are written by hand.
    private static byte[] BuildBookmarkedPdf(string[] pageTexts, params Mark[] roots)
    {
        var objects = new List<string>(); // objects[i] is object i + 1
        int Add(string body) { objects.Add(body); return objects.Count; }

        Add(""); // 1 catalog, filled in below
        Add(""); // 2 pages
        Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"); // 3
        Add(""); // 4 outlines root

        var pageIds = new List<int>();
        foreach (var text in pageTexts)
        {
            var content = $"BT /F1 12 Tf 50 780 Td ({text}) Tj ET";
            var pageId = objects.Count + 1;
            Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 3 0 R >> >> /Contents {pageId + 1} 0 R >>");
            Add($"<< /Length {content.Length} >>\nstream\n{content}\nendstream");
            pageIds.Add(pageId);
        }

        int AddLevel(Mark[] marks, int parentId)
        {
            var ids = marks.Select(_ => Add("")).ToArray();
            for (var i = 0; i < marks.Length; i++)
            {
                var mark = marks[i];
                var body = new StringBuilder($"<< /Title ({mark.Title}) /Parent {parentId} 0 R /Dest [{(mark.Page <= pageIds.Count ? pageIds[mark.Page - 1] : 999)} 0 R /Fit]");
                if (i > 0) body.Append($" /Prev {ids[i - 1]} 0 R");
                if (i < marks.Length - 1) body.Append($" /Next {ids[i + 1]} 0 R");
                if (mark.Children.Length > 0)
                {
                    var childFirst = objects.Count + 1;
                    var childLast = AddLevel(mark.Children, ids[i]);
                    body.Append($" /First {childFirst} 0 R /Last {childLast} 0 R /Count {mark.Children.Length}");
                }

                body.Append(" >>");
                objects[ids[i] - 1] = body.ToString();
            }

            return ids[^1];
        }

        var first = objects.Count + 1;
        var last = AddLevel(roots, 4);
        objects[0] = "<< /Type /Catalog /Pages 2 0 R /Outlines 4 0 R >>";
        objects[1] = $"<< /Type /Pages /Count {pageIds.Count} /Kids [{string.Join(' ', pageIds.Select(id => id + " 0 R"))}] >>";
        objects[3] = $"<< /Type /Outlines /First {first} 0 R /Last {last} 0 R /Count {roots.Length} >>";

        var pdf = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        for (var i = 0; i < objects.Count; i++)
        {
            offsets.Add(pdf.Length);
            pdf.Append($"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }

        var xref = pdf.Length;
        pdf.Append($"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets)
        {
            pdf.Append($"{offset:D10} 00000 n \n");
        }

        pdf.Append($"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return Encoding.ASCII.GetBytes(pdf.ToString());
    }

    public class GivenABookmarkedPdf
    {
        // Page 1: Intro (level 1) with child Background (level 2); page 2: Details with two on one page;
        // page 3: a nested level 3; page 4 has none. An out-of-range page, a blank title and a two-line title are mixed in.
        private readonly byte[] _pdf = BuildBookmarkedPdf(
            ["alpha text", "beta text", "gamma text", "delta text"],
            new Mark("Intro", 1, new Mark("Background", 1)),
            new Mark("Details", 2, new Mark("Part A", 2, new Mark("Deep", 3)), new Mark("Ghost", 9), new Mark("   ", 2)),
            new Mark("Two\nLines", 3));

        private Task<AIFileProcessingResult> Read() => ReadAsync(_pdf);

        [Fact]
        public async Task PageOneHeadingsStartTheText()
            => (await Read()).Content.ShouldStartWith("# Intro\n## Background\nalpha text");

        [Fact]
        public async Task HeadingsFollowThePageMarker()
            => (await Read()).Content.ShouldContain("--- Page 2 ---\n# Details\n## Part A\nbeta text");

        [Fact]
        public async Task LevelsFollowTheNestingDepth()
            => (await Read()).Content.ShouldContain("--- Page 3 ---\n### Deep\n# Two Lines\ngamma text");

        [Fact]
        public async Task APageWithoutBookmarksIsUnchanged()
            => (await Read()).Content.ShouldEndWith("--- Page 4 ---\ndelta text");

        [Fact]
        public async Task OutOfRangeAndBlankBookmarksAreSkipped()
        {
            var content = (await Read()).Content;
            content.ShouldNotContain("Ghost");
            content.Split('\n').Count(l => l.StartsWith('#')).ShouldBe(6);
        }

        [Fact]
        public async Task TheSectionScannerFindsTheHeadings()
        {
            var content = (await Read()).Content;
            var sections = AIContextSectionScanner.Scan(content, 100);

            sections.Select(x => x.Title).ShouldBe(["Intro", "Background", "Details", "Part A", "Deep", "Two Lines"]);
            sections.Select(x => x.Level).ShouldBe([1, 2, 1, 2, 3, 1]);
            var details = sections.Single(x => x.Title == "Details");
            content.Substring(details.Offset, 9).ShouldBe("# Details");
        }
    }

    public class GivenAPdfWithABrokenOutline
    {
        // Same-length edits keep the xref offsets valid, so only the outline is damaged.
        private static byte[] Broken(string from, string to)
        {
            var text = Encoding.ASCII.GetString(BuildBookmarkedPdf(["one", "two"], new Mark("A", 1), new Mark("B", 2)));
            text.ShouldContain(from);
            return Encoding.ASCII.GetBytes(text.Replace(from, to));
        }

        [Fact]
        public async Task AFirstPointingAtAPageStillReadsThePageText()
            => (await ReadAsync(Broken("/First 9 0 R", "/First 7 0 R"))).Content.ShouldContain("--- Page 2 ---");

        [Fact]
        public async Task ACyclicNextStillReadsThePageText()
        {
            var content = (await ReadAsync(Broken("/Next 10 0 R", "/Next  9 0 R"))).Content;
            content.ShouldContain("one");
            content.ShouldContain("--- Page 2 ---");
            content.ShouldEndWith("two");
        }
    }

    public class GivenAPdfWithNoBookmarks
    {
        [Fact]
        public async Task ItReadsExactlyAsBefore()
        {
            var plain = await ReadAsync(BuildPdf(PageWith("one"), PageWith("two")));
            plain.Content.ShouldBe("one\n--- Page 2 ---\ntwo");
        }

        [Fact]
        public async Task AnEmptyOutlineAddsNothing()
        {
            var result = await ReadAsync(BuildBookmarkedPdf(["one", "two"], new Mark("Ghost", 7)));
            result.Content.ShouldBe("one\n--- Page 2 ---\ntwo");
        }
    }
}
