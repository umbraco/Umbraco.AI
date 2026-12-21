// MT3 — Big, damaged and scanned files fail safely (AC1-AC7)
using Umbraco.AI.Core.Media;
using Umbraco.AI.Tests.Unit.Api.Management;
using Umbraco.AI.Tests.Unit.Contexts.ResourceTypes;

namespace Umbraco.AI.Tests.Unit.Media;

public class AIMediaTextFailureTests
{
    private const string Pdf = "application/pdf";

    [Collection(nameof(StaticServiceProviderTestCollection))]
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

        [Fact]
        public async Task TheFileIsNotRead()
        {
            await _harness.GetTextAsync();

            _handler.ReadCount.ShouldBe(0);
        }

        [Fact]
        public async Task TheDetailsEndWithTheTooLargeLine()
            => (await new MediaResourceTypeHarness(_harness).ResolveFormattedAsync()).ShouldEndWith("This file is too large to read.");
    }

    [Collection(nameof(StaticServiceProviderTestCollection))]
    public class GivenAFileWithNoRecordedByteSizeThatIsOverTheSizeLimit
    {
        private readonly MediaTextHarness _harness;
        private readonly MediaTextHarness.CountingHandler _handler;

        public GivenAFileWithNoRecordedByteSizeThatIsOverTheSizeLimit()
        {
            _harness = new MediaTextHarness();
            _harness.Options.MaxFileSizeBytes = 10;
            _harness.WithFile("/media/a/big.pdf", null, Pdf, new byte[11]);
            _handler = _harness.WithHandler(Pdf, "never read");
        }

        [Fact]
        public async Task TheHandlerIsNeverCalled()
        {
            await _harness.GetTextAsync();

            _handler.ReadCount.ShouldBe(0);
        }

        [Fact]
        public async Task StatusTooLargeIsStored()
        {
            await _harness.GetTextAsync();

            _harness.Repository.Rows.Single().Status.ShouldBe(AIMediaTextStatus.TooLarge);
        }
    }

    [Collection(nameof(StaticServiceProviderTestCollection))]
    public class GivenAFileThatCannotBeLoaded
    {
        private readonly MediaTextHarness _harness;

        public GivenAFileThatCannotBeLoaded()
        {
            _harness = new MediaTextHarness().WithFile("/media/a/missing.pdf", 1000, Pdf).WithUnloadableFile();
            _harness.WithHandler(Pdf, "x");
        }

        [Fact]
        public async Task NothingIsStored()
        {
            await _harness.GetTextAsync();

            _harness.Repository.Rows.ShouldBeEmpty();
        }

        [Fact]
        public async Task TheResultIsFailed()
        {
            var result = await _harness.GetTextAsync();

            result.Status.ShouldBe(AIMediaTextStatus.Failed);
        }
    }

    [Collection(nameof(StaticServiceProviderTestCollection))]
    public class GivenTextOverTheStoredLimit
    {
        [Fact]
        public async Task TheStoredTextStopsAtTheLimitAndEndsWithTheCutNote()
        {
            var harness = new MediaTextHarness().WithFile("/media/a/long.txt", 1000, "text/plain");
            harness.Options.MaxStoredCharacters = 2_000_000;
            harness.WithHandler("text/plain", new string('x', 2_500_000));

            var result = await harness.GetTextAsync();

            result.Text.ShouldEndWith("[Text cut at 2,000,000 characters.]");
        }

        [Fact]
        public async Task TheTextBeforeTheNoteIsExactlyTheLimit()
        {
            var harness = new MediaTextHarness().WithFile("/media/a/long.txt", 1000, "text/plain");
            harness.WithHandler("text/plain", new string('x', 2_500_000));

            var result = await harness.GetTextAsync();

            result.Text!.IndexOf("[Text cut at", StringComparison.Ordinal).ShouldBeInRange(2_000_000, 2_000_002);
        }
    }

    [Collection(nameof(StaticServiceProviderTestCollection))]
    public class GivenADamagedOrPasswordProtectedPdf
    {
        private readonly MediaTextHarness _harness;

        public GivenADamagedOrPasswordProtectedPdf()
        {
            _harness = new MediaTextHarness().WithFile("/media/a/locked.pdf", 1000, Pdf);
            _harness.WithHandler(Pdf, "x").Throws = true;
        }


        [Fact]
        public async Task TheResourceSendsTheDetailsOnly()
            => (await new MediaResourceTypeHarness(_harness).ResolveFormattedAsync()).ShouldNotBeNull().ShouldNotContain("## File content");

        [Fact]
        public async Task StatusFailedIsStored()
        {
            await _harness.GetTextAsync();

            _harness.Repository.Rows.Single().Status.ShouldBe(AIMediaTextStatus.Failed);
        }

        [Fact]
        public async Task TheFailureIsLoggedOnce()
        {
            await _harness.GetTextAsync();

            _harness.Logger.Warnings.Count.ShouldBe(1);
        }
    }

    [Collection(nameof(StaticServiceProviderTestCollection))]
    public class GivenADamagedFileAlreadyStoredAsFailed
    {
        [Fact]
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

    [Collection(nameof(StaticServiceProviderTestCollection))]
    public class GivenAPdfWithNoTextLayer
    {
        [Fact]
        public async Task TheDetailsEndWithTheNoTextLine()
        {
            var harness = new MediaTextHarness().WithFile("/media/a/scan.pdf", 1000, Pdf);
            harness.WithHandler(Pdf, string.Empty);

            (await new MediaResourceTypeHarness(harness).ResolveFormattedAsync()).ShouldEndWith("No text found in this file.");
        }
    }
}
