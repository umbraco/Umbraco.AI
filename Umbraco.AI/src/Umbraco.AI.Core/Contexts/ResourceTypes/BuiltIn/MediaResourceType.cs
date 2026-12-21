using System.Text;
using System.Text.Json;

using Microsoft.Extensions.DependencyInjection;

using Umbraco.AI.Core.FileProcessing;
using Umbraco.AI.Core.Media;
using Umbraco.AI.Core.Tools.Umbraco;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Security.Authorization;
using Umbraco.Cms.Core.Web;

namespace Umbraco.AI.Core.Contexts.ResourceTypes.BuiltIn;

/// <summary>
/// Resource type that grounds the AI with the current values of a live (published) CMS media item (its
/// name, file URL, and property values), fetched at resolve time. Access is gated by the acting
/// backoffice user's read permission on the item, so the AI never surfaces media the user could not
/// otherwise read (decision #6). The item is serialized via <see cref="ContentToolHelpers.BuildContentItem"/>
/// — the same path the content tools use — so we don't duplicate serialization. The text of the file
/// itself comes from <see cref="IAIMediaTextService"/> and is added as a "File content" section.
/// </summary>
[AIContextResourceType("media", "Media",
    Description = "Grounds the AI with a media item's details (respecting the user's read permissions)",
    Icon = "icon-picture",
    DefaultInjectionMode = AIContextResourceInjectionMode.OnDemand)]
public sealed class MediaResourceType : AIContextResourceTypeBase<MediaResourceSettings, MediaResourceData>
{
    private readonly IUmbracoContextAccessor _umbracoContextAccessor;
    private readonly IMediaPermissionAuthorizer _mediaPermissionAuthorizer;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly IAIMediaTextService _mediaTextService;

    /// <summary>
    /// Initializes a new instance of the <see cref="MediaResourceType"/> class.
    /// </summary>
    [Obsolete("Use the constructor that accepts an IAIMediaTextService. Will be removed in v21.")]
    public MediaResourceType(
        IAIContextResourceTypeInfrastructure infrastructure,
        IUmbracoContextAccessor umbracoContextAccessor,
        IMediaPermissionAuthorizer mediaPermissionAuthorizer,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
        : this(
            infrastructure,
            umbracoContextAccessor,
            mediaPermissionAuthorizer,
            backOfficeSecurityAccessor,
            StaticServiceProvider.Instance.GetRequiredService<IAIMediaTextService>())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MediaResourceType"/> class.
    /// </summary>
    [ActivatorUtilitiesConstructor]
    public MediaResourceType(
        IAIContextResourceTypeInfrastructure infrastructure,
        IUmbracoContextAccessor umbracoContextAccessor,
        IMediaPermissionAuthorizer mediaPermissionAuthorizer,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        IAIMediaTextService mediaTextService)
        : base(infrastructure)
    {
        _umbracoContextAccessor = umbracoContextAccessor;
        _mediaPermissionAuthorizer = mediaPermissionAuthorizer;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _mediaTextService = mediaTextService;
    }

    /// <inheritdoc />
    public override async Task<MediaResourceData?> ResolveDataAsync(
        MediaResourceSettings settings,
        CancellationToken cancellationToken = default)
    {
        if (settings.Media?.FirstOrDefault()?.MediaKey is not { } mediaKey)
        {
            return null;
        }

        // Require an authenticated acting user — never resolve live media without one, and never bypass
        // the user's own read permissions (indirect-exfiltration guard, decision #6 / F-SEC).
        var user = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
        if (user is null)
        {
            return null;
        }

        // Media reads need one of the sections that open the media tree, as the CMS's pickers do.
        // This is the same rule IUmbracoReadAuthorizer applies. It can't be taken as a dependency here without a
        // second public constructor, which DI can't choose between, so switch over when the constructor changes.
        if (!UmbracoSectionAccess.CanBrowseTree(user)
            || await _mediaPermissionAuthorizer.IsDeniedAsync(user, mediaKey))
        {
            return null;
        }

        if (!_umbracoContextAccessor.TryGetUmbracoContext(out var umbracoContext))
        {
            return null;
        }

        var media = umbracoContext.Media?.GetById(mediaKey);
        if (media is null)
        {
            return null;
        }

        var item = ContentToolHelpers.BuildContentItem(media);
        var fileText = await _mediaTextService.GetMediaTextAsync(mediaKey, cancellationToken);

        return new MediaResourceData
        {
            Name = media.Name,
            Json = JsonSerializer.Serialize(item, Constants.DefaultJsonSerializerOptions),
            FileText = fileText.Status == AIMediaTextStatus.Extracted ? fileText.Text : null,
            FileStatus = fileText.Status,
            FileName = fileText.FileName ?? media.Name,
            FilePageCount = fileText.PageCount,
        };
    }

    /// <inheritdoc />
    protected override string FormatDataForLlm(MediaResourceData data)
    {
        var sb = new StringBuilder();
        if (!string.IsNullOrWhiteSpace(data.Name))
        {
            sb.Append("# ").AppendLine(data.Name);
        }

        if (!string.IsNullOrWhiteSpace(data.Json))
        {
            sb.AppendLine(data.Json);
        }

        if (!string.IsNullOrEmpty(data.FileText))
        {
            sb.AppendLine().AppendLine($"## {AIFileProcessingConstants.FileContentLabel}").AppendLine().AppendLine(data.FileText);
        }
        else if (data.FileStatus == AIMediaTextStatus.TooLarge)
        {
            sb.AppendLine().AppendLine("This file is too large to read.");
        }
        else if (data.FileStatus == AIMediaTextStatus.Empty)
        {
            sb.AppendLine().AppendLine("No text found in this file.");
        }

        return sb.ToString().Trim();
    }

    /// <inheritdoc />
    public override async Task<AIContextResourceMeasurement> MeasureAsync(
        object? settings,
        CancellationToken cancellationToken = default)
    {
        if (await ResolveDataAsync(settings, cancellationToken) is not MediaResourceData data)
        {
            return AIContextResourceMeasurement.WithoutCounts(AIContextResourceMeasurementStatus.Unavailable);
        }

        // Count the formatted resource; what the file read returned decides the status and the line
        // shown beside the count.
        var measurement = AIContextResourceMeasurement.FromText(FormatDataForLlm(data));
        if (data.FileStatus is not { } fileStatus)
        {
            return measurement;
        }

        var fileName = data.FileName ?? data.Name;
        (measurement.Status, measurement.Detail) = fileStatus switch
        {
            AIMediaTextStatus.Extracted => (
                AIContextResourceMeasurementStatus.Ok,
                data.FilePageCount is { } pages
                    ? $"Read from {fileName}, {pages} {(pages == 1 ? "page" : "pages")}."
                    : $"Read from {fileName}."),
            AIMediaTextStatus.Empty => (AIContextResourceMeasurementStatus.Empty, $"No text found in {fileName}."),
            AIMediaTextStatus.TooLarge => (AIContextResourceMeasurementStatus.TooLarge, $"{fileName} is too large to read."),
            AIMediaTextStatus.Unsupported => (AIContextResourceMeasurementStatus.Unsupported, $"Can't read text from {fileName}."),
            _ => (AIContextResourceMeasurementStatus.Failed, $"Couldn't read {fileName}."),
        };

        return measurement;
    }
}
