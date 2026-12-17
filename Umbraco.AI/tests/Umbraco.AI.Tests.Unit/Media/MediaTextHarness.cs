// Shared arrange for the media text specs (MT1-MT4, MT7). Not a spec file: it holds no tests.
//
// Every guessed shape of the media text service's collaborators lives here, so the builder of T4
// adjusts one file when the real constructor or repository interface differs from these guesses:
// - AIMediaTextService(IAIMediaTextRepository, IMediaService, IAIUmbracoMediaResolver,
//   AIFileProcessingHandlerCollection, IOptions<AIMediaTextOptions>, ILogger<AIMediaTextService>)
// - IAIMediaTextRepository: GetByMediaKeyAsync, UpsertAsync, DeleteByMediaKeysAsync, over the AIMediaText
//   model (Status, Text, CharacterCount, MediaType, FileName, PageCount, SourcePath, SourceBytes,
//   ExtractorVersion)
// - AIMediaTextService.ExtractorVersion (internal const int)
// - the item's umbracoFile and umbracoBytes are read from IMedia through IMediaService.GetById
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Umbraco.AI.Core.FileProcessing;
using Umbraco.AI.Core.Media;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Tests.Unit.Media;

internal sealed class MediaTextHarness
{
    public Guid MediaKey { get; } = Guid.NewGuid();

    public AIMediaTextOptions Options { get; } = new();

    public InMemoryMediaTextRepository Repository { get; } = new();

    public CapturingLogger<AIMediaTextService> Logger { get; } = new();

    public Mock<IAIUmbracoMediaResolver> Resolver { get; } = new();

    public Mock<IMediaService> MediaService { get; } = new();

    public List<IAIFileProcessingHandler> Handlers { get; } = [];

    private Mock<IMedia> _media = new();

    /// <summary>Points the media item at a file. Path and size are what the freshness check compares.</summary>
    public MediaTextHarness WithFile(string path, long? bytes, string mimeType, byte[]? data = null)
    {
        _media = new Mock<IMedia>();
        _media.SetupGet(m => m.Key).Returns(MediaKey);
        _media.SetupGet(m => m.Name).Returns(Path.GetFileName(path));
        _media
            .Setup(m => m.GetValue("umbracoFile", It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<bool>()))
            .Returns(path);
        _media
            .Setup(m => m.GetValue("umbracoBytes", It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<bool>()))
            .Returns(bytes is null ? null : (object)bytes);
        MediaService.Setup(s => s.GetById(MediaKey)).Returns(_media.Object);
        Resolver.Setup(r => r.GetMediaType(It.IsAny<object>())).Returns(mimeType);
        Resolver
            .Setup(r => r.ResolveAsync(It.IsAny<object>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIMediaContent { Data = data ?? [1, 2, 3], MediaType = mimeType, MediaKey = MediaKey });
        return this;
    }

    /// <summary>The file can't be loaded from storage, so the resolver returns nothing.</summary>
    public MediaTextHarness WithUnloadableFile()
    {
        Resolver
            .Setup(r => r.ResolveAsync(It.IsAny<object>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AIMediaContent?)null);
        return this;
    }

    /// <summary>The same item after its file was replaced or changed in size.</summary>
    public MediaTextHarness ChangeFile(string path, long bytes)
        => WithFile(path, bytes, Resolver.Object.GetMediaType(new object())!);

    public CountingHandler WithHandler(string mimeType, string text, int? pageCount = null)
    {
        var handler = new CountingHandler(mimeType, text, pageCount);
        Handlers.Add(handler);
        return handler;
    }

    public AIMediaTextService CreateService()
        => new(
            Repository,
            MediaService.Object,
            Resolver.Object,
            new AIFileProcessingHandlerCollection(() => Handlers),
            Microsoft.Extensions.Options.Options.Create(Options),
            Logger);

    public Task<AIMediaText> GetTextAsync() => CreateService().GetMediaTextAsync(MediaKey, CancellationToken.None);

    internal sealed class CountingHandler(string mimeType, string text, int? pageCount) : IAIFileProcessingHandler
    {
        public int ReadCount { get; private set; }

        public bool Throws { get; set; }

        public string Text { get; set; } = text;

        public Task<bool> CanHandleAsync(string mime, CancellationToken cancellationToken = default)
            => Task.FromResult(string.Equals(mime, mimeType, StringComparison.OrdinalIgnoreCase));

        public Task<AIFileProcessingResult> ProcessAsync(
            ReadOnlyMemory<byte> data, string mime, string? filename, CancellationToken cancellationToken = default)
        {
            ReadCount++;
            if (Throws)
            {
                throw new InvalidOperationException("The file is damaged.");
            }

            return Task.FromResult(new AIFileProcessingResult(Text, false) { PageCount = pageCount });
        }
    }

    internal sealed class InMemoryMediaTextRepository : IAIMediaTextRepository
    {
        private readonly Dictionary<Guid, AIMediaText> _rows = [];

        public IReadOnlyCollection<AIMediaText> Rows => _rows.Values;

        public Task<AIMediaText?> GetByMediaKeyAsync(Guid mediaKey, CancellationToken cancellationToken = default)
            => Task.FromResult(_rows.GetValueOrDefault(mediaKey));

        public Task UpsertAsync(AIMediaText row, CancellationToken cancellationToken = default)
        {
            _rows[row.MediaKey] = row;
            return Task.CompletedTask;
        }

        public Task DeleteByMediaKeysAsync(IEnumerable<Guid> mediaKeys, CancellationToken cancellationToken = default)
        {
            foreach (var key in mediaKeys)
            {
                _rows.Remove(key);
            }

            return Task.CompletedTask;
        }
    }

    internal sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<string> Warnings { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
            {
                Warnings.Add(formatter(state, exception));
            }
        }
    }
}
