// MT4 — PDF text keeps its pages (AC1-AC3), with MT1 AC2's PDF read through the real handler.
//
// PDFs are built in the test with PdfPig's PdfDocumentBuilder, so no binary fixture is checked in.
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

using Umbraco.AI.Core.FileProcessing;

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
}
