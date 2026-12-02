using System.ComponentModel;
using System.Text.Json;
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
/// Arguments for the SetUmbracoContentValue tool.
/// </summary>
public record SetUmbracoContentValueArgs(
    [property: Description("The unique key (GUID) of the content item to update.")]
    Guid Key,

    [property: Description("Path identifying the property to set, potentially nested inside a block. An array alternating property-alias segments and block-key segments, e.g. [{\"alias\":\"heroImage\"}] for a root property, or [{\"alias\":\"contentBlocks\"},{\"blockKey\":\"<guid>\"},{\"alias\":\"innerText\"}] for a property inside a block. To set a block's settings property, use the block's settingsKey (from get_umbraco_content) as the block-key segment. Must start and end with an alias segment.")]
    IReadOnlyList<UmbracoPropertyPathSegmentArg> Path,

    [property: Description("The value to set, in the shape get_content_type_schema/get_property_value_schema describes for this property.")]
    JsonElement Value,

    [property: Description("Optional culture code, as listed in the item's cultures. Omit for invariant content.")]
    string? Culture = null,

    [property: Description("Optional segment identifier when the content item is segmented.")]
    string? Segment = null);

/// <summary>
/// Tool that sets a content property's value directly (a full replacement), including properties
/// nested inside blocks. Unlike update_umbraco_content's PropertyValues, this works for structured
/// properties too — Block List, Block Grid, and rich text — by reusing the same value engine the
/// backoffice UI's own block-editing tools use.
/// </summary>
[AITool("set_umbraco_content_value", "Set Umbraco Content Value", ScopeId = ContentWriteScope.ScopeId, IsDestructive = true, RequiresApproval = false)]
public class SetUmbracoContentValueTool(
    IContentEditingService contentEditingService,
    IAIPropertyValueDispatcher dispatcher,
    IUmbracoWriteAuthorizer authorizer,
    PropertyEditorCollection propertyEditors,
    IJsonSerializer jsonSerializer,
    ITemplateService templateService,
    ILanguageService languageService,
    IOptionsMonitor<ContentSettings> contentSettings)
    : AIToolBase<SetUmbracoContentValueArgs>
{
    private readonly ContentEditorValueReader _valueReader = new(propertyEditors, jsonSerializer);

    /// <summary>
    /// Initializes a new instance of the <see cref="SetUmbracoContentValueTool"/> class.
    /// </summary>
    [Obsolete("Use the constructor that accepts an ILanguageService. Will be removed in v20.")]
    public SetUmbracoContentValueTool(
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
    /// Initializes a new instance of the <see cref="SetUmbracoContentValueTool"/> class.
    /// </summary>
    [Obsolete("Use the constructor that accepts a PropertyEditorCollection and an IJsonSerializer. Will be removed in v20")]
    public SetUmbracoContentValueTool(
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
    /// Initializes a new instance of the <see cref="SetUmbracoContentValueTool"/> class.
    /// </summary>
    [Obsolete("Use the constructor that accepts an ITemplateService. Will be removed in v20")]
    public SetUmbracoContentValueTool(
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
        "Sets a content property's value directly, including properties nested inside blocks (identify " +
        "the nesting via Path). Works for Block List, Block Grid, and rich text, unlike " +
        "update_umbraco_content's simple PropertyValues. Call get_content_type_schema first to see the " +
        "expected value shape. Persists immediately as a draft — call publish_umbraco_content afterward " +
        "to make the change live.";

    /// <inheritdoc />
    protected override async Task<object> ExecuteAsync(SetUmbracoContentValueArgs args, CancellationToken cancellationToken = default)
    {
        var dispatchArgs = new JsonObject { ["value"] = JsonNode.Parse(args.Value.GetRawText()) };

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
            AIPropertyOperation.SetValue,
            dispatchArgs,
            args.Culture,
            args.Segment,
            cancellationToken);

        return new SetUmbracoContentValueResult(outcome.Success, outcome.Message);
    }

    /// <inheritdoc />
    protected override string? DescribeInvocation(SetUmbracoContentValueArgs args)
    {
        var propertyAlias = args.Path.LastOrDefault()?.Alias;
        return propertyAlias is null ? null : $"Set '{propertyAlias}' to {FormatValuePreview(args.Value)}.";
    }

    private static string FormatValuePreview(JsonElement value)
    {
        var raw = value.ValueKind == JsonValueKind.String ? $"'{value.GetString()}'" : value.GetRawText();
        return raw.Length > 80 ? string.Concat(raw.AsSpan(0, 77), "...") : raw;
    }
}

/// <summary>
/// Result of the set Umbraco content value tool.
/// </summary>
public record SetUmbracoContentValueResult(
    bool Success,
    string? Message);
