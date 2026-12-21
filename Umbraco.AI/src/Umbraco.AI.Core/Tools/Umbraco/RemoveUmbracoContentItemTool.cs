using System.ComponentModel;
using System.Text.Json.Nodes;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Umbraco.AI.Core.PropertyValueOperations;
using Umbraco.AI.Core.Tools.Scopes;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Core.Tools.Umbraco;

/// <summary>
/// Arguments for the RemoveUmbracoContentItem tool.
/// </summary>
public record RemoveUmbracoContentItemArgs(
    [property: Description("The unique key (GUID) of the content item to update.")]
    Guid Key,

    [property: Description("Path identifying the collection-shaped property (Block List, Block Grid, etc.) the item lives in, potentially nested inside another block. Must start and end with an alias segment.")]
    IReadOnlyList<UmbracoPropertyPathSegmentArg> Path,

    [property: Description("The key of the block/item to remove, as returned by add_umbraco_content_item or seen in the property's current value.")]
    Guid BlockKey,

    [property: Description("Optional culture code, as listed in the item's cultures. Omit for invariant content.")]
    string? Culture = null,

    [property: Description("Optional segment identifier when the content item is segmented.")]
    string? Segment = null);

/// <summary>
/// Tool that removes an item from a collection-shaped content property (Block List, Block Grid, etc.)
/// by its key.
/// </summary>
[AITool("remove_umbraco_content_item", "Remove Umbraco Content Item", ScopeId = ContentWriteScope.ScopeId, IsDestructive = true, RequiresApproval = false)]
public class RemoveUmbracoContentItemTool(
    IContentEditingService contentEditingService,
    IAIPropertyValueDispatcher dispatcher,
    IUmbracoWriteAuthorizer authorizer,
    PropertyEditorCollection propertyEditors,
    IJsonSerializer jsonSerializer,
    ITemplateService templateService,
    ILanguageService languageService,
    IOptionsMonitor<ContentSettings> contentSettings)
    : AIToolBase<RemoveUmbracoContentItemArgs>
{
    private readonly ContentEditorValueReader _valueReader = new(propertyEditors, jsonSerializer);

    /// <summary>
    /// Initializes a new instance of the <see cref="RemoveUmbracoContentItemTool"/> class.
    /// </summary>
    [Obsolete("Use the constructor that accepts an ILanguageService. Will be removed in v20.")]
    public RemoveUmbracoContentItemTool(
        IContentEditingService contentEditingService,
        IAIPropertyValueDispatcher dispatcher,
        IUmbracoWriteAuthorizer authorizer,
        PropertyEditorCollection propertyEditors,
        IJsonSerializer jsonSerializer,
        ITemplateService templateService)
        : this(
            contentEditingService,
            dispatcher,
            authorizer,
            propertyEditors,
            jsonSerializer,
            templateService,
            StaticServiceProvider.Instance.GetRequiredService<ILanguageService>(),
            StaticServiceProvider.Instance.GetRequiredService<IOptionsMonitor<ContentSettings>>())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="RemoveUmbracoContentItemTool"/> class.
    /// </summary>
    [Obsolete("Use the constructor that accepts a PropertyEditorCollection and an IJsonSerializer. Will be removed in v20")]
    public RemoveUmbracoContentItemTool(
        IContentEditingService contentEditingService,
        IAIPropertyValueDispatcher dispatcher,
        IUmbracoWriteAuthorizer authorizer)
        : this(
            contentEditingService,
            dispatcher,
            authorizer,
            StaticServiceProvider.Instance.GetRequiredService<PropertyEditorCollection>(),
            StaticServiceProvider.Instance.GetRequiredService<IJsonSerializer>(),
            StaticServiceProvider.Instance.GetRequiredService<ITemplateService>())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="RemoveUmbracoContentItemTool"/> class.
    /// </summary>
    [Obsolete("Use the constructor that accepts an ITemplateService. Will be removed in v20")]
    public RemoveUmbracoContentItemTool(
        IContentEditingService contentEditingService,
        IAIPropertyValueDispatcher dispatcher,
        IUmbracoWriteAuthorizer authorizer,
        PropertyEditorCollection propertyEditors,
        IJsonSerializer jsonSerializer)
        : this(
            contentEditingService,
            dispatcher,
            authorizer,
            propertyEditors,
            jsonSerializer,
            StaticServiceProvider.Instance.GetRequiredService<ITemplateService>())
    {
    }

    /// <inheritdoc />
    public override string Description =>
        "Removes an item from a collection-shaped content property (Block List, Block Grid, etc.) by its " +
        "key. Persists immediately as a draft — call publish_umbraco_content afterward to make the change live.";

    /// <inheritdoc />
    protected override async Task<object> ExecuteAsync(RemoveUmbracoContentItemArgs args, CancellationToken cancellationToken = default)
    {
        var dispatchArgs = new JsonObject { ["blockKey"] = args.BlockKey.ToString() };

        var outcome = await ContentPropertyValueOperationHelper.ExecuteAsync(
            authorizer,
            contentEditingService,
            dispatcher,
            _valueReader,
            templateService,
            languageService,
            contentSettings,
            args.Key,
            args.Path,
            AIPropertyOperation.RemoveItem,
            dispatchArgs,
            args.Culture,
            args.Segment,
            cancellationToken);

        return new RemoveUmbracoContentItemResult(outcome.Success, outcome.Message);
    }

    /// <inheritdoc />
    protected override string? DescribeInvocation(RemoveUmbracoContentItemArgs args)
    {
        var propertyAlias = args.Path.LastOrDefault()?.Alias;
        return propertyAlias is null ? null : $"Remove an item from '{propertyAlias}'.";
    }
}

/// <summary>
/// Result of the remove Umbraco content item tool.
/// </summary>
public record RemoveUmbracoContentItemResult(
    bool Success,
    string? Message);
