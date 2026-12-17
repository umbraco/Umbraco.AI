// MT3 — Big, damaged and scanned files fail safely (AC1-AC7)
using Umbraco.AI.Tests.Unit.Contexts.ResourceTypes;
using Umbraco.AI.Core.Media;

namespace Umbraco.AI.Tests.Unit.Media;

public class AIMediaTextFailureTests
{
    private const string Pdf = "application/pdf";

    public class GivenAFileOverTheSizeLimit
    {
        private readonly MediaTextHarness _harness;
        private readonly MediaTextHarness.CountingHandler _handler;

        public GivenAFileOverTheSizeLimit()
        {
            _harness = new MediaTextHarness();
            _harness.WithFile("/media/a/big.pdf", _harness.Options.MaxFileSizeBytes + 1, Pdf);
            _handler = _harness.WithHandler(Pdf, "never read");
        }

        [Fact(Skip = "Pending")]
        public async Task TheFileIsNotRead()
        {
            await _harness.GetTextAsync();

            _handler.ReadCount.ShouldBe(0);
        }

        [Fact(Skip = "Pending")]
        public async Task TheDetailsEndWithTheTooLargeLine()
            => (await new MediaResourceTypeHarness(_harness).ResolveFormattedAsync()).ShouldEndWith("This file is too large to read.");
    }

    public class GivenTextOverTheStoredLimit
    {
        [Fact(Skip = "Pending")]
        public async Task TheStoredTextStopsAtTheLimitAndEndsWithTheCutNote()
        {
            var harness = new MediaTextHarness().WithFile("/media/a/long.txt", 1000, "text/plain");
            harness.Options.MaxStoredCharacters = 2_000_000;
            harness.WithHandler("text/plain", new string('x', 2_500_000));

            var result = await harness.GetTextAsync();

            result.Text.ShouldEndWith("[Text cut at 2,000,000 characters.]");
        }

        [Fact(Skip = "Pending")]
        public async Task TheTextBeforeTheNoteIsExactlyTheLimit()
        {
            var harness = new MediaTextHarness().WithFile("/media/a/long.txt", 1000, "text/plain");
            harness.WithHandler("text/plain", new string('x', 2_500_000));

            var result = await harness.GetTextAsync();

            result.Text!.IndexOf("[Text cut at", StringComparison.Ordinal).ShouldBeInRange(2_000_000, 2_000_002);
        }
    }

    public class GivenADamagedOrPasswordProtectedPdf
    {
        private readonly MediaTextHarness _harness;

        public GivenADamagedOrPasswordProtectedPdf()
        {
            _harness = new MediaTextHarness().WithFile("/media/a/locked.pdf", 1000, Pdf);
            _harness.WithHandler(Pdf, "x").Throws = true;
        }

        [Fact(Skip = "Pending")]
        public async Task TheResourceSendsTheDetailsOnly()
            => (await new MediaResourceTypeHarness(_harness).ResolveFormattedAsync()).ShouldNotContain("## File content");

        [Fact(Skip = "Pending")]
        public async Task StatusFailedIsStored()
        {
            await _harness.GetTextAsync();

            _harness.Repository.Rows.Single().Status.ShouldBe(AIMediaTextStatus.Failed);
        }
    }

    public class GivenADamagedFileAlreadyStoredAsFailed
    {
        [Fact(Skip = "Pending")]
        public async Task ResolvingAgainWithTheSameFileLogsNoNewWarning()
        {
            var harness = new MediaTextHarness().WithFile("/media/a/locked.pdf", 1000, Pdf);
            harness.WithHandler(Pdf, "x").Throws = true;
            await harness.GetTextAsync();
            harness.Logger.Warnings.Clear();

            await harness.GetTextAsync();

            harness.Logger.Warnings.ShouldBeEmpty();
        }
    }

    public class GivenAPdfWithNoTextLayer
    {
        [Fact(Skip = "Pending")]
        public async Task TheDetailsEndWithTheNoTextLine()
        {
            var harness = new MediaTextHarness().WithFile("/media/a/scan.pdf", 1000, Pdf);
            harness.WithHandler(Pdf, string.Empty);

            (await new MediaResourceTypeHarness(harness).ResolveFormattedAsync()).ShouldEndWith("No text found in this file.");
        }
    }
}
