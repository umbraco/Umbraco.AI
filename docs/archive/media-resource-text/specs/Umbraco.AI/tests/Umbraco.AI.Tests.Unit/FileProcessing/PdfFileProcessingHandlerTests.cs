// MT4 — PDF text keeps its pages (AC1-AC3), with MT1 AC2's PDF read through the real handler.
//
// PDFs are built in the test with PdfPig's PdfDocumentBuilder, so no binary fixture is checked in.
// Guessed: PdfFileProcessingHandler has a parameterless constructor.
using Umbraco.AI.Core.FileProcessing;
using Umbraco.AI.Core.Media;
using Umbraco.AI.Tests.Unit.Media;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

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

        [Fact(Skip = "Pending")]
        public async Task TheHeadingIsItsOwnLine()
            => (await LinesAsync()).ShouldContain("Pricing");

        [Fact(Skip = "Pending")]
        public async Task EachParagraphLineIsItsOwnLine()
            => (await LinesAsync()).ShouldContain("Second paragraph of text.");

        [Fact(Skip = "Pending")]
        public async Task TableRowsStayOnOneLine()
            => (await LinesAsync()).Single(l => l.Contains("Basic")).ShouldContain("10 EUR");
    }

    public class GivenAThreePagePdf
    {
        private readonly byte[] _pdf = BuildPdf(PageWith("one"), PageWith("two"), PageWith("three"));

        [Fact(Skip = "Pending")]
        public async Task PageTwoStartsWithItsPageLine()
            => (await ReadAsync(_pdf)).Content.ShouldContain("--- Page 2 ---" + "\n" + "two");

        [Fact(Skip = "Pending")]
        public async Task PageThreeStartsWithItsPageLine()
            => (await ReadAsync(_pdf)).Content.ShouldContain("--- Page 3 ---" + "\n" + "three");

        [Fact(Skip = "Pending")]
        public async Task PageOneHasNoPageLine()
            => (await ReadAsync(_pdf)).Content.ShouldNotContain("--- Page 1 ---");

        [Fact(Skip = "Pending")]
        public async Task TheStoredRowsPageCountIsThree()
        {
            var harness = new MediaTextHarness().WithFile("/media/a/three.pdf", _pdf.Length, Pdf, _pdf);
            harness.Handlers.Add(new PdfFileProcessingHandler());

            await harness.GetTextAsync();

            harness.Repository.Rows.Single().PageCount.ShouldBe(3);
        }
    }
}
