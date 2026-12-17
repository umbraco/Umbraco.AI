// MT2 — Stored text stays in step with the file (AC1-AC5; the sad path is MT1 AC7, covered there)
using Umbraco.AI.Core.Media;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;

namespace Umbraco.AI.Tests.Unit.Media;

public class AIMediaTextFreshnessTests
{
    private const string Docx = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    private static async Task<(MediaTextHarness Harness, MediaTextHarness.CountingHandler Handler)> ArrangeReadOnceAsync()
    {
        var harness = new MediaTextHarness().WithFile("/media/a/playbook.docx", 1000, Docx);
        var handler = harness.WithHandler(Docx, "Old playbook text");
        await harness.GetTextAsync();
        return (harness, handler);
    }

    public class GivenAFileWasReadAndStoredAndNothingChanged
    {
        [Fact(Skip = "Pending")]
        public async Task ResolvingAgainReadsNoFile()
        {
            var (harness, handler) = await ArrangeReadOnceAsync();

            await harness.GetTextAsync();

            handler.ReadCount.ShouldBe(1);
        }
    }

    public class GivenTheMediaItemsFilePathChanged
    {
        private MediaTextHarness _harness = null!;
        private AIMediaText _result = null!;

        private async Task ActAsync()
        {
            var (harness, handler) = await ArrangeReadOnceAsync();
            _harness = harness;
            handler.Text = "New playbook text";
            harness.ChangeFile("/media/b/playbook.docx", 1000);
            _result = await harness.GetTextAsync();
        }

        [Fact(Skip = "Pending")]
        public async Task TheNewFileIsReadAndItsTextReplacesTheStoredText()
        {
            await ActAsync();

            _harness.Repository.Rows.Single().Text.ShouldBe("New playbook text");
        }

        [Fact(Skip = "Pending")]
        public async Task TheResultCarriesTheNewText()
        {
            await ActAsync();

            _result.Text.ShouldBe("New playbook text");
        }
    }

    public class GivenTheMediaItemsByteSizeChangedAtTheSamePath
    {
        [Fact(Skip = "Pending")]
        public async Task TheFileIsReadAgain()
        {
            var (harness, handler) = await ArrangeReadOnceAsync();
            harness.ChangeFile("/media/a/playbook.docx", 2000);

            await harness.GetTextAsync();

            handler.ReadCount.ShouldBe(2);
        }
    }

    public class GivenARowStoredByAnOlderExtractorVersion
    {
        private MediaTextHarness _harness = null!;
        private MediaTextHarness.CountingHandler _handler = null!;

        private async Task ActAsync()
        {
            (_harness, _handler) = await ArrangeReadOnceAsync();
            var row = _harness.Repository.Rows.Single();
            row.ExtractorVersion = AIMediaTextService.ExtractorVersion - 1;
            await _harness.GetTextAsync();
        }

        [Fact(Skip = "Pending")]
        public async Task TheFileIsReadAgain()
        {
            await ActAsync();

            _handler.ReadCount.ShouldBe(2);
        }

        [Fact(Skip = "Pending")]
        public async Task TheRowCarriesTheCurrentVersion()
        {
            await ActAsync();

            _harness.Repository.Rows.Single().ExtractorVersion.ShouldBe(AIMediaTextService.ExtractorVersion);
        }
    }

    public class GivenAFileWasReadAndStoredAndTheMediaItemIsDeleted
    {
        [Fact(Skip = "Pending")]
        public async Task ItsStoredRowIsRemoved()
        {
            var (harness, _) = await ArrangeReadOnceAsync();
            var handler = new AIMediaTextDeletedHandler(harness.Repository);
            var deleted = new MediaDeletedNotification(
                [Mock.Of<Umbraco.Cms.Core.Models.IMedia>(m => m.Key == harness.MediaKey)],
                new EventMessages());

            await handler.HandleAsync(deleted, CancellationToken.None);

            harness.Repository.Rows.ShouldBeEmpty();
        }
    }
}
