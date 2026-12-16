// MT1 — A Media resource sends the file's text (AC1-AC7)
using Umbraco.AI.Tests.Unit.Api.Management;
using Umbraco.AI.Tests.Unit.Media;

namespace Umbraco.AI.Tests.Unit.Contexts.ResourceTypes;

public class MediaResourceTypeFileContentTests
{
    private const string Docx = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    private static MediaResourceTypeHarness Arrange(string path, string mime, string text)
    {
        var text0 = new MediaTextHarness().WithFile(path, 2048, mime);
        text0.WithHandler(mime, text);
        return new MediaResourceTypeHarness(text0);
    }

    [Collection(nameof(StaticServiceProviderTestCollection))]
    public class GivenAPublishedWordFileTheUserCanRead
    {
        private readonly Task<string?> _formatted = Arrange("/media/abc/playbook.docx", Docx, "Our brand voice is warm.").ResolveFormattedAsync();

        [Fact]
        public async Task SendsTheDetailsThenAFileContentSectionWithTheDocumentText()
            => (await _formatted).ShouldNotBeNull().ShouldMatch(@"(?s)Marketing playbook.*## File content\s+Our brand voice is warm\.");
    }

    [Collection(nameof(StaticServiceProviderTestCollection))]
    public class GivenAPublishedPdfWithATextLayer
    {
        private readonly Task<string?> _formatted = Arrange("/media/abc/playbook.pdf", "application/pdf", "Page one text").ResolveFormattedAsync();

        [Fact]
        public async Task TheFileContentSectionHoldsThePdfText()
            => (await _formatted).ShouldNotBeNull().ShouldMatch(@"(?s)## File content\s+Page one text");
    }

    [Collection(nameof(StaticServiceProviderTestCollection))]
    public class GivenAPlainTextMarkdownOrCsvFile
    {
        [Theory]
        [InlineData("/media/abc/notes.txt", "text/plain")]
        [InlineData("/media/abc/notes.md", "text/markdown")]
        [InlineData("/media/abc/notes.csv", "text/csv")]
        public async Task TheFileContentSectionHoldsTheFileText(string path, string mime)
            => (await Arrange(path, mime, "a,b,c").ResolveFormattedAsync()).ShouldNotBeNull().ShouldMatch(@"(?s)## File content\s+a,b,c");
    }

    [Collection(nameof(StaticServiceProviderTestCollection))]
    public class GivenAPackageRegisteredAHandlerForACustomType
    {
        private readonly Task<string?> _formatted = Arrange("/media/abc/data.custom", "application/x-custom", "Custom handler text").ResolveFormattedAsync();

        [Fact]
        public async Task TheFileContentSectionHoldsThatHandlersText()
            => (await _formatted).ShouldNotBeNull().ShouldMatch(@"(?s)## File content\s+Custom handler text");
    }

    // Sad path

    [Collection(nameof(StaticServiceProviderTestCollection))]
    public class GivenTheActingUserCannotReadTheMediaItem
    {
        [Fact]
        public async Task ResolvesToNothing()
            => (await Arrange("/media/abc/playbook.docx", Docx, "secret").DenyRead().ResolveFormattedAsync()).ShouldBeNull();
    }

    [Collection(nameof(StaticServiceProviderTestCollection))]
    public class GivenAnAudioFile
    {
        [Fact]
        public async Task SendsTheDetailsWithNoFileContentSection()
            => (await Arrange("/media/abc/call.mp3", "audio/mpeg", "transcript").ResolveFormattedAsync()).ShouldNotBeNull().ShouldNotContain("## File content");
    }

    [Collection(nameof(StaticServiceProviderTestCollection))]
    public class GivenATypeWithNoHandler
    {
        [Fact]
        public async Task SendsTheDetailsWithNoFileContentSection()
        {
            var harness = new MediaResourceTypeHarness(new MediaTextHarness().WithFile("/media/abc/pack.zip", 2048, "application/zip"));

            (await harness.ResolveFormattedAsync()).ShouldNotBeNull().ShouldNotContain("## File content");
        }
    }
}
