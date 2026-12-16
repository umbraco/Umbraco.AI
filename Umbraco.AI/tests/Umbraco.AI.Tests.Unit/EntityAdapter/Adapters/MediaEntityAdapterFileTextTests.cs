// MT7 — Copilot reads the open media file within the limit (AC1-AC3)
// MediaEntityAdapter reads the open media file through IAIMediaTextService, cut at the injected-resource limit
using System.Text.Json;
using System.Text.RegularExpressions;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.EntityAdapter;
using Umbraco.AI.Core.EntityAdapter.Adapters;
using Umbraco.AI.Tests.Unit.Media;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Tests.Unit.EntityAdapter.Adapters;

public class MediaEntityAdapterFileTextTests
{
    private const string Text = "text/plain";

    private static MediaEntityAdapter CreateAdapter(MediaTextHarness harness, bool withHttpContext = true)
    {
        var http = new Mock<IHttpContextAccessor>();
        http.Setup(x => x.HttpContext).Returns(withHttpContext ? new DefaultHttpContext() : null);
        return new MediaEntityAdapter(
            new Mock<IMediaTypeService>().Object,
            new Mock<IPublishedContentTypeCache>().Object,
            new Mock<IPropertyEditorSchemaService>().Object,
            harness.CreateService(),
            http.Object,
            Options.Create(new AIContextOptions()),
            NullLogger<MediaEntityAdapter>.Instance);
    }

    private static AISerializedEntity Entity(Guid key) => new()
    {
        EntityType = "media",
        Unique = key.ToString(),
        Name = "notes.txt",
        Data = JsonDocument.Parse("{}").RootElement,
    };

    public class GivenAnOpenMediaItemWhoseFileWasAlreadyRead
    {
        private readonly MediaTextHarness _harness = new();
        private readonly MediaTextHarness.CountingHandler _handler;

        public GivenAnOpenMediaItemWhoseFileWasAlreadyRead()
        {
            _harness.WithFile("/media/a/notes.txt", 100, Text);
            _handler = _harness.WithHandler(Text, "Stored text about brand voice");
            _harness.GetTextAsync().GetAwaiter().GetResult();
        }

        [Fact]
        public void ACopilotTurnFormatsTheTextFromTheStoredRow()
            => CreateAdapter(_harness).FormatForLlm(Entity(_harness.MediaKey)).ShouldContain("Stored text about brand voice");

        [Fact]
        public void ACopilotTurnReadsNoFile()
        {
            CreateAdapter(_harness).FormatForLlm(Entity(_harness.MediaKey));

            _handler.ReadCount.ShouldBe(1);
        }
    }

    public class GivenAnOpenMediaItemWith80000CharactersOfText
    {
        private readonly string _result;

        public GivenAnOpenMediaItemWith80000CharactersOfText()
        {
            var harness = new MediaTextHarness().WithFile("/media/a/notes.txt", 100, Text);
            harness.WithHandler(Text, string.Join('\n', Enumerable.Repeat(new string('a', 99), 810))[..80_000]);
            _result = CreateAdapter(harness).FormatForLlm(Entity(harness.MediaKey));
        }

        [Fact]
        public void TheFileContentEndsWithTheShowingNote()
            => _result.ShouldMatch(@"\[Showing the first \d+ of 80000 characters\.\]\s*$");

        [Fact]
        public void TheFileContentStopsAtTheLimit()
            => _result.Length.ShouldBeLessThan(21_000);

        [Fact]
        public void TheNoteReportsACutNoLongerThanTheLimit()
            => int.Parse(Regex.Match(_result, @"first (\d+) of").Groups[1].Value).ShouldBeLessThanOrEqualTo(20_000);
    }

    // Sad path

    public class GivenASerializedMediaEntityUsedOutsideAWebRequest
    {
        [Fact]
        public void OnlyTheDetailsAreSent()
        {
            var harness = new MediaTextHarness().WithFile("/media/a/notes.txt", 100, Text);
            harness.WithHandler(Text, "Stored text about brand voice");

            CreateAdapter(harness, withHttpContext: false).FormatForLlm(Entity(harness.MediaKey)).ShouldNotContain("Stored text about brand voice");
        }
    }
}
