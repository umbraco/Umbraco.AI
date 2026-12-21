using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.FileProcessing;
using Umbraco.AI.Core.Media;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Core.EntityAdapter.Adapters;

/// <summary>
/// Adapter for Umbraco CMS media entities.
/// Delegates formatting to the same CMS property-based logic as documents.
/// Provides media type sub-types.
/// </summary>
internal sealed class MediaEntityAdapter : AIEntityAdapterBase
{
    private readonly IMediaTypeService _mediaTypeService;
    private readonly IPublishedContentTypeCache _publishedContentTypeCache;
    private readonly IPropertyEditorSchemaService _propertyEditorSchemaService;
    private readonly IAIMediaTextService _mediaTextService;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly AIContextOptions _options;
    private readonly ILogger<MediaEntityAdapter> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="MediaEntityAdapter"/> class.
    /// </summary>
    public MediaEntityAdapter(
        IMediaTypeService mediaTypeService,
        IPublishedContentTypeCache publishedContentTypeCache,
        IPropertyEditorSchemaService propertyEditorSchemaService,
        IAIMediaTextService mediaTextService,
        IHttpContextAccessor httpContextAccessor,
        IOptions<AIContextOptions> options,
        ILogger<MediaEntityAdapter> logger)
    {
        _mediaTypeService = mediaTypeService;
        _publishedContentTypeCache = publishedContentTypeCache;
        _propertyEditorSchemaService = propertyEditorSchemaService;
        _mediaTextService = mediaTextService;
        _httpContextAccessor = httpContextAccessor;
        _options = options.Value;
        _logger = logger;
    }

    /// <inheritdoc />
    public override string? EntityType => "media";

    /// <inheritdoc />
    public override string Name => "Media";

    /// <inheritdoc />
    public override string? Icon => "icon-picture";

    /// <inheritdoc />
    public override bool HasSubTypes => true;

    /// <summary>
    /// Formats a media entity for LLM consumption, appending the text of its file when one can be
    /// read, taken from <see cref="IAIMediaTextService"/> (which reuses stored text until the file
    /// changes). The text is cut at <see cref="AIContextOptions.InjectedResourceMaxCharacters"/>.
    /// Falls back to the metadata-only format when there is no text or it can't be read.
    /// </summary>
    /// <remarks>
    /// <see cref="IAIMediaTextService"/> is async, but <see cref="IAIEntityAdapter.FormatForLlm"/>
    /// is sync and this is the one adapter that needs it, so the call is blocked on here rather than
    /// threading an async overload through every runtime-context call site. Safe in this host:
    /// ASP.NET Core / Kestrel requests don't run under a capturing <see cref="SynchronizationContext"/>,
    /// so this can't deadlock; it occupies a thread pool thread while a file that has no stored text
    /// is read. Audio is never transcribed: the text service reports audio as unsupported.
    /// </remarks>
    public override string FormatForLlm(AISerializedEntity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        var baseline = CmsEntityFormatHelper.FormatCmsEntity(
            entity,
            _publishedContentTypeCache,
            _propertyEditorSchemaService,
            PublishedItemType.Media);

        // The runtime context pipeline that calls in here can also run detached from any request
        // (for example Umbraco.Automate's headless runs), where blocking would stall a dispatch loop
        // rather than cost one request thread. Return the metadata-only baseline in that case.
        if (_httpContextAccessor.HttpContext is null || !Guid.TryParse(entity.Unique, out var mediaKey))
        {
            return baseline;
        }

        try
        {
            var mediaText = _mediaTextService.GetMediaTextAsync(mediaKey).GetAwaiter().GetResult();
            if (mediaText.Status != AIMediaTextStatus.Extracted || string.IsNullOrWhiteSpace(mediaText.Text))
            {
                return baseline;
            }

            return $"{baseline}\n\n### {AIFileProcessingConstants.FileContentLabel}\n\n{CutText(mediaText.Text)}";
        }
        catch (Exception ex)
        {
            // Always-on path that repeats every turn while this media item is the active context:
            // a bad file must not fail the request.
            _logger.LogWarning(ex, "Failed to read file text for media entity {EntityUnique}; falling back to metadata-only context", entity.Unique);
            return baseline;
        }
    }

    private string CutText(string text)
    {
        if (AIInjectedTextCut.GetCutLength(text, _options.InjectedResourceMaxCharacters) is not { } cutLength)
        {
            return text;
        }

        return text[..cutLength]
            + Environment.NewLine
            + $"[Showing the first {cutLength} of {text.Length} characters.]";
    }

    /// <inheritdoc />
    public override Task<IEnumerable<AIEntitySubType>> GetEntitySubTypesAsync(CancellationToken cancellationToken = default)
    {
        var mediaTypes = _mediaTypeService.GetAll()
            .Where(x => !x.IsElement)
            .Select(mt => new AIEntitySubType
            {
                Alias = mt.Alias,
                Name = mt.Name ?? mt.Alias,
                Icon = mt.Icon,
                Description = mt.Description,
                Unique = mt.Key.ToString()
            })
            .OrderBy(mt => mt.Name);

        return Task.FromResult<IEnumerable<AIEntitySubType>>(mediaTypes);
    }
}
