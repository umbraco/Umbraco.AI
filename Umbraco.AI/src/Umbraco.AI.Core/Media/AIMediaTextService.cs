using System.Globalization;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Umbraco.AI.Core.FileProcessing;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Core.Media;

internal sealed class AIMediaTextService : IAIMediaTextService, IAIMediaTextCleanup
{
    /// <summary>Raise when a change to the readers means stored text must be read again.</summary>
    internal const int ExtractorVersion = 2;

    private readonly IAIMediaTextRepository _repository;
    private readonly IMediaService _mediaService;
    private readonly IAIUmbracoMediaResolver _mediaResolver;
    private readonly AIFileProcessingHandlerCollection _handlers;
    private readonly AIMediaTextOptions _options;
    private readonly ILogger<AIMediaTextService> _logger;

    public AIMediaTextService(
        IAIMediaTextRepository repository,
        IMediaService mediaService,
        IAIUmbracoMediaResolver mediaResolver,
        AIFileProcessingHandlerCollection handlers,
        IOptions<AIMediaTextOptions> options,
        ILogger<AIMediaTextService> logger)
    {
        _repository = repository;
        _mediaService = mediaService;
        _mediaResolver = mediaResolver;
        _handlers = handlers;
        _options = options.Value;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<AIMediaText> GetMediaTextAsync(Guid mediaKey, CancellationToken cancellationToken = default)
    {
        var media = _mediaService.GetById(mediaKey);
        var umbracoFile = media?.GetValue("umbracoFile") as string;
        var sourcePath = string.IsNullOrEmpty(umbracoFile) ? null : AIUmbracoFileValue.ExtractFilePath(umbracoFile);
        if (media is null || string.IsNullOrEmpty(sourcePath))
        {
            return Unsupported(mediaKey, null, null);
        }

        var sourceBytes = ToBytes(media.GetValue("umbracoBytes"));

        var stored = await _repository.GetByMediaKeyAsync(mediaKey, cancellationToken);
        if (stored is not null
            && stored.ExtractorVersion >= ExtractorVersion
            && stored.SourceBytes == sourceBytes
            && string.Equals(stored.SourcePath, sourcePath, StringComparison.Ordinal))
        {
            return stored;
        }

        var mediaType = _mediaResolver.GetMediaType(mediaKey);
        if (string.IsNullOrEmpty(mediaType)
            || mediaType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase))
        {
            return Unsupported(mediaKey, mediaType, media.Name);
        }

        var handler = await FindHandlerAsync(mediaType, cancellationToken);
        if (handler is null)
        {
            return Unsupported(mediaKey, mediaType, media.Name);
        }

        var row = new AIMediaText
        {
            MediaKey = mediaKey,
            MediaType = mediaType,
            FileName = media.Name,
            SourcePath = sourcePath,
            SourceBytes = sourceBytes,
            ExtractorVersion = ExtractorVersion,
            ExtractedUtc = DateTime.UtcNow,
        };

        if (sourceBytes > _options.MaxFileSizeBytes)
        {
            return await StoreTooLargeAsync(row, cancellationToken);
        }

        var content = await _mediaResolver.ResolveAsync(mediaKey, null, cancellationToken);
        if (content is null)
        {
            // The file isn't there to read (for example not yet restored by a deploy). Not stored, so a later call retries.
            row.Status = AIMediaTextStatus.Failed;
            return row;
        }

        if (content.Data.Length > _options.MaxFileSizeBytes)
        {
            return await StoreTooLargeAsync(row, cancellationToken);
        }

        try
        {
            var result = await handler.ProcessAsync(content.Data, mediaType, media.Name, cancellationToken);

            var text = result.Content;
            row.PageCount = result.PageCount;
            if (string.IsNullOrWhiteSpace(text))
            {
                row.Status = AIMediaTextStatus.Empty;
            }
            else
            {
                row.Status = AIMediaTextStatus.Extracted;
                row.Text = Cut(text);
                row.CharacterCount = row.Text.Length;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Only reached when no stored Failed row matches this file, so the warning is logged once.
            _logger.LogWarning(ex, "Could not read the text of media {MediaKey} ({MediaType})", mediaKey, mediaType);
            row.Status = AIMediaTextStatus.Failed;
            row.Text = null;
            row.CharacterCount = 0;
        }

        await _repository.UpsertAsync(row, cancellationToken);
        return row;
    }

    /// <inheritdoc />
    public Task DeleteMediaTextAsync(IEnumerable<Guid> mediaKeys, CancellationToken cancellationToken = default)
        => _repository.DeleteByMediaKeysAsync(mediaKeys, cancellationToken);

    private async Task<AIMediaText> StoreTooLargeAsync(AIMediaText row, CancellationToken cancellationToken)
    {
        row.Status = AIMediaTextStatus.TooLarge;
        await _repository.UpsertAsync(row, cancellationToken);
        return row;
    }

    private string Cut(string text)
    {
        var max = _options.MaxStoredCharacters;
        if (text.Length <= max)
        {
            return text;
        }

        // Don't split a surrogate pair at the cut.
        var length = char.IsHighSurrogate(text[max - 1]) ? max - 1 : max;
        return string.Concat(
            text.AsSpan(0, length),
            string.Format(CultureInfo.InvariantCulture, "\n\n[Text cut at {0:N0} characters.]", max));
    }

    private async Task<IAIFileProcessingHandler?> FindHandlerAsync(string mediaType, CancellationToken cancellationToken)
    {
        foreach (var handler in _handlers)
        {
            if (await handler.CanHandleAsync(mediaType, cancellationToken))
            {
                return handler;
            }
        }

        return null;
    }

    private static AIMediaText Unsupported(Guid mediaKey, string? mediaType, string? fileName)
        => new()
        {
            MediaKey = mediaKey,
            Status = AIMediaTextStatus.Unsupported,
            MediaType = mediaType,
            FileName = fileName,
            ExtractorVersion = ExtractorVersion,
            ExtractedUtc = DateTime.UtcNow,
        };

    private static long? ToBytes(object? value)
        => value switch
        {
            long l => l,
            int i => i,
            string s when long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) => parsed,
            _ => null,
        };
}
