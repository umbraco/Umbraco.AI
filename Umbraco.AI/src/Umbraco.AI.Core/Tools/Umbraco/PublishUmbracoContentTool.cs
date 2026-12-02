using System.ComponentModel;

using Umbraco.AI.Core.Tools.Scopes;
using Umbraco.Cms.Core.Actions;
using Umbraco.Cms.Core.Models.ContentPublishing;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Core.Tools.Umbraco;

/// <summary>
/// Arguments for the PublishUmbracoContent tool.
/// </summary>
public record PublishUmbracoContentArgs(
    [property: Description("The unique key (GUID) of the content item to publish.")]
    Guid Key,

    [property: Description("Optional culture code to publish, as listed in the item's cultures. Omit for invariant content.")]
    string? Culture = null);

/// <summary>
/// Tool that publishes a content item, making it live immediately.
/// </summary>
[AITool("publish_umbraco_content", "Publish Umbraco Content", ScopeId = ContentWriteScope.ScopeId, IsDestructive = true)]
public class PublishUmbracoContentTool(
    IContentPublishingService contentPublishingService,
    IContentEditingService contentEditingService,
    IUmbracoWriteAuthorizer authorizer)
    : AIToolBase<PublishUmbracoContentArgs>
{
    /// <inheritdoc />
    public override string Description =>
        "Publishes a draft Umbraco content item, making it live immediately. " +
        "Omit Culture for invariant content, or specify a culture code to publish that variant.";

    /// <inheritdoc />
    protected override async Task<object> ExecuteAsync(PublishUmbracoContentArgs args, CancellationToken cancellationToken = default)
    {
        if (args.Key == Guid.Empty)
        {
            return new PublishUmbracoContentResult(false, "Content key cannot be empty.");
        }

        // Check the user's language access for every culture the publish touches, like the backoffice
        // does and like unpublish. Without a culture, that's every culture a variant item has.
        var cultures = await ContentCultureResolver.GetAffectedCulturesAsync(contentEditingService, args.Key, args.Culture);
        var authResult = await authorizer.AuthorizeContentAsync(ActionPublish.ActionLetter, args.Key, cultures);
        if (!authResult.IsAuthorized)
        {
            return new PublishUmbracoContentResult(false, authResult.Message);
        }

        var schedule = new CulturePublishScheduleModel { Culture = args.Culture, Schedule = null };
        var attempt = await contentPublishingService.PublishAsync(args.Key, [schedule], authResult.UserKey!.Value);

        return attempt.Success
            ? new PublishUmbracoContentResult(true, null)
            : new PublishUmbracoContentResult(false, attempt.Status.ToMessage());
    }

    /// <inheritdoc />
    protected override async Task<string?> DescribeInvocationAsync(PublishUmbracoContentArgs args)
    {
        var target = (await contentEditingService.GetAsync(args.Key))?.Name is { } name
            ? $"'{name}'"
            : $"content item {args.Key}";
        return args.Culture is null
            ? $"Publish {target}, making it live."
            : $"Publish the '{args.Culture}' culture of {target}, making it live.";
    }
}

/// <summary>
/// Result of the publish Umbraco content tool.
/// </summary>
public record PublishUmbracoContentResult(
    bool Success,
    string? Message);
