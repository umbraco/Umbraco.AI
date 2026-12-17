using System.Text.Json;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.EntityAdapter;
using Umbraco.AI.Core.EntityAdapter.Adapters;
using Umbraco.AI.Core.Media;
using Umbraco.AI.Tests.Unit.Media;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Tests.Unit.EntityAdapter.Adapters;

public class MediaEntityAdapterTests
{
    private const string Csv = "text/csv";

    private readonly Mock<IHttpContextAccessor> _httpContextAccessorMock = new();
    private readonly Mock<IAIMediaTextService> _textServiceMock = new();

    public MediaEntityAdapterTests()
    {
        // Default to a live request; the no-HttpContext test overrides this to null.
        _httpContextAccessorMock.Setup(x => x.HttpContext).Returns(new DefaultHttpContext());
    }

    private MediaEntityAdapter CreateAdapter(IAIMediaTextService textService)
        => new(
            new Mock<IMediaTypeService>().Object,
            new Mock<IPublishedContentTypeCache>().Object,
            new Mock<IPropertyEditorSchemaService>().Object,
            textService,
            _httpContextAccessorMock.Object,
            Options.Create(new AIContextOptions()),
            NullLogger<MediaEntityAdapter>.Instance);

    private static AISerializedEntity CreateEntity(Guid key)
        => new()
        {
            EntityType = "media",
            Unique = key.ToString(),
            Name = "report.csv",
            Data = JsonDocument.Parse("{}").RootElement,
        };

    private static MediaTextHarness CsvHarness()
    {
        var harness = new MediaTextHarness().WithFile("/media/a/report.csv", 10, Csv);
        harness.WithHandler(Csv, "a,b\n1,2");
        return harness;
    }

    [Fact]
    public void FormatForLlm_WithTextExtractableMedia_AppendsExtractedContent()
    {
        var harness = CsvHarness();
        var entity = CreateEntity(harness.MediaKey);

        var result = CreateAdapter(harness.CreateService()).FormatForLlm(entity);

        result.ShouldContain("### File content"); // extracted text is delimited from the metadata
        result.ShouldContain("a,b\n1,2");
        result.ShouldContain(entity.Unique); // still includes the metadata line
    }

    [Fact]
    public void FormatForLlm_CalledThroughInterfaceType_StillAppendsExtractedContent()
    {
        // Production resolves adapters as IAIEntityAdapter and calls FormatForLlm through that reference.
        var harness = CsvHarness();
        IAIEntityAdapter adapter = CreateAdapter(harness.CreateService());

        adapter.FormatForLlm(CreateEntity(harness.MediaKey)).ShouldContain("a,b\n1,2");
    }

    [Fact]
    public void FormatForLlm_WhenMediaCannotBeResolved_FallsBackToMetadataOnly()
    {
        var harness = CsvHarness().WithUnloadableFile();

        CreateAdapter(harness.CreateService()).FormatForLlm(CreateEntity(harness.MediaKey))
            .ShouldNotContain("### File content");
    }

    [Fact]
    public void FormatForLlm_WhenNoHandlerMatchesMediaType_FallsBackToMetadataOnly()
    {
        // A real image: no text handler claims it.
        var harness = new MediaTextHarness().WithFile("/media/a/photo.png", 10, "image/png");

        CreateAdapter(harness.CreateService()).FormatForLlm(CreateEntity(harness.MediaKey))
            .ShouldNotContain("### File content");
    }

    [Fact]
    public void FormatForLlm_WithAudioMedia_NeverReadsTheFile()
    {
        // Audio transcription is a paid, per-turn side effect this always-on path must never trigger,
        // even with a handler that would claim the file.
        var harness = new MediaTextHarness().WithFile("/media/a/interview.mp3", 10, "audio/mpeg");
        var handler = harness.WithHandler("audio/mpeg", "transcript");

        var result = CreateAdapter(harness.CreateService()).FormatForLlm(CreateEntity(harness.MediaKey));

        result.ShouldNotContain("### File content");
        handler.ReadCount.ShouldBe(0);
    }

    [Fact]
    public void FormatForLlm_WhenTheFileCannotBeRead_FallsBackToMetadataOnly()
    {
        // A damaged file: the service reports Failed, so the turn carries metadata only.
        var harness = CsvHarness();
        ((MediaTextHarness.CountingHandler)harness.Handlers[0]).Throws = true;

        CreateAdapter(harness.CreateService()).FormatForLlm(CreateEntity(harness.MediaKey))
            .ShouldNotContain("### File content");
    }

    [Fact]
    public void FormatForLlm_WhenTheTextServiceThrows_FallsBackToMetadataOnly()
    {
        _textServiceMock
            .Setup(s => s.GetMediaTextAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Simulated failure."));

        CreateAdapter(_textServiceMock.Object).FormatForLlm(CreateEntity(Guid.NewGuid()))
            .ShouldNotContain("### File content");
    }

    [Fact]
    public void FormatForLlm_WithNoHttpContext_DoesNotCallTheTextService()
    {
        // Detached runs (e.g. Automate) have no request to absorb a blocked thread.
        _httpContextAccessorMock.Setup(x => x.HttpContext).Returns((HttpContext?)null);

        var result = CreateAdapter(_textServiceMock.Object).FormatForLlm(CreateEntity(Guid.NewGuid()));

        result.ShouldNotContain("### File content");
        _textServiceMock.Verify(
            s => s.GetMediaTextAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public void FormatForLlm_WithALimitOfZero_DoesNotCutTheText()
    {
        var harness = new MediaTextHarness().WithFile("/media/a/notes.txt", 100, "text/plain");
        harness.WithHandler("text/plain", new string('a', 50_000));
        var adapter = new MediaEntityAdapter(
            new Mock<IMediaTypeService>().Object,
            new Mock<IPublishedContentTypeCache>().Object,
            new Mock<IPropertyEditorSchemaService>().Object,
            harness.CreateService(),
            _httpContextAccessorMock.Object,
            Options.Create(new AIContextOptions { InjectedResourceMaxCharacters = 0 }),
            NullLogger<MediaEntityAdapter>.Instance);

        var result = adapter.FormatForLlm(CreateEntity(harness.MediaKey));

        result.ShouldNotContain("[Showing the first");
        result.ShouldContain(new string('a', 50_000));
    }
}
