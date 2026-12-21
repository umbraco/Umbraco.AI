using Microsoft.Extensions.AI;

using Umbraco.AI.Automate.Helpers;
using Umbraco.AI.Core.Media;
using Umbraco.Automate.Core.Actions;
using Umbraco.Automate.Core.Security;
using Umbraco.Automate.Core.StepTypes;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Automate.Media;

/// <summary>
/// Resolves an action setting's media references into <see cref="DataContent"/> for an AI request.
/// </summary>
/// <remarks>
/// Attachments are passed through as-is; the chat pipeline's file processing middleware
/// converts supported documents and audio to text, and images reach the model directly.
/// Any reference that can't be parsed, resolved, or that the service account can't access
/// fails the step: running the request without the media would leave it guessing at
/// content it was meant to see.
/// </remarks>
internal sealed class AIMediaAttachmentResolver
{
    /// <summary>The maximum number of media items in one request.</summary>
    public const int MaxFiles = 10;

    /// <summary>
    /// The maximum combined size, in bytes, of the media in one request.
    /// Images are already downscaled by the media resolver; this bounds everything else
    /// (documents, audio) so a single run can't send an unbounded request to the provider.
    /// </summary>
    public const long MaxTotalBytes = 20 * 1024 * 1024;

    private readonly IMediaService _mediaService;
    private readonly IAIUmbracoMediaResolver _mediaResolver;
    private readonly IAutomationActionAuthorizer _authorizer;

    public AIMediaAttachmentResolver(
        IMediaService mediaService,
        IAIUmbracoMediaResolver mediaResolver,
        IAutomationActionAuthorizer authorizer)
    {
        _mediaService = mediaService;
        _mediaResolver = mediaResolver;
        _authorizer = authorizer;
    }

    /// <summary>
    /// Resolves the references. With <paramref name="imagesOnly"/>, media that isn't an <c>image/*</c> file fails the step.
    /// </summary>
    public async Task<(IReadOnlyList<AIContent> Attachments, ActionResult? Failure)> ResolveAsync(
        string? references,
        bool imagesOnly,
        CancellationToken cancellationToken)
    {
        var noun = imagesOnly ? "images" : "attachments";

        if (!MediaReferenceParser.TryParse(references, out var mediaKeys, out var invalidReference))
        {
            return ([], ActionResult.Failed(
                new ArgumentException($"'{invalidReference}' is not a valid media reference. Use a media key, a media UDI, or a media picker value."),
                StepRunErrorCategory.Validation));
        }

        if (mediaKeys.Count > MaxFiles)
        {
            return ([], ActionResult.Failed(
                new ArgumentException($"{mediaKeys.Count} {noun} were supplied; the maximum is {MaxFiles}."),
                StepRunErrorCategory.Validation));
        }

        var attachments = new List<AIContent>(mediaKeys.Count);
        long totalBytes = 0;

        foreach (var mediaKey in mediaKeys)
        {
            if (await _authorizer.AuthorizeMediaOrFailAsync(mediaKey, cancellationToken) is { } failure)
            {
                return ([], failure);
            }

            AIMediaContent? media = await _mediaResolver.ResolveAsync(mediaKey, cancellationToken: cancellationToken);
            if (media is null)
            {
                return ([], ActionResult.Failed(
                    new InvalidOperationException(
                        $"Could not resolve a file from media '{mediaKey}'. It may not exist, have no file, or be an unsupported file type."),
                    StepRunErrorCategory.Validation));
            }

            if (imagesOnly && !media.MediaType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            {
                return ([], ActionResult.Failed(
                    new InvalidOperationException($"Media '{mediaKey}' is not an image ({media.MediaType})."),
                    StepRunErrorCategory.Validation));
            }

            totalBytes += media.Data.Length;
            if (totalBytes > MaxTotalBytes)
            {
                return ([], ActionResult.Failed(
                    new InvalidOperationException(
                        $"{(imagesOnly ? "Images" : "Attachments")} exceed the maximum combined size of {MaxTotalBytes / (1024 * 1024)} MB."),
                    StepRunErrorCategory.Validation));
            }

            attachments.Add(new DataContent(media.Data, media.MediaType)
            {
                Name = _mediaService.GetById(mediaKey)?.Name,
            });
        }

        return (attachments, null);
    }
}
