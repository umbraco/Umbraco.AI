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
/// Arguments for the AddUmbracoContentItem tool.
/// </summary>
public record AddUmbracoContentItemArgs(
    [property: Description("The unique key (GUID) of the content item to update.")]
    Guid Key,

    [property: Description("Path identifying the collection-shaped property (Block List, Block Grid, etc.) to add the item to, potentially nested inside another block. Must start and end with an alias segment.")]
    IReadOnlyList<UmbracoPropertyPathSegmentArg> Path,

    [property: Description("The element type alias or key identifying the kind of item to add (required for Block List/Block Grid, which can allow multiple element types — see x-allowedElementTypes from get_content_type_schema). Ignored for editors with a single shape.")]
    string? ElementType,

    [property: Description("Initial values for the new item's own properties, keyed by property alias. Call get_content_type_schema with the element type to see valid aliases and value shapes. Properties not supplied are left empty (there is currently no automatic default-value filling).")]
    Dictionary<string, JsonElement>? Values,

    [property: Description("Initial values for the new item's settings element (Block List/Block Grid only), keyed by property alias. Only allowed when the block has a settings element type configured on this property; omit it otherwise.")]
    Dictionary<string, JsonElement>? SettingsValues,

    [property: Description("Optional zero-based insertion position. Omit to append to the end of the collection.")]
    int? Position,

    [property: Description("Optional culture code, as listed in the item's cultures. Omit for invariant content.")]
    string? Culture = null,

    [property: Description("Optional segment identifier when the content item is segmented.")]
    string? Segment = null);

/// <summary>
/// Tool that adds a new item to a collection-shaped content property (Block List, Block Grid, etc.),
/// including nested inside another block. Returns the new item's key, which can be used as a
/// BlockKey path segment in a follow-up call to populate a nested property inside it, or to
/// remove_umbraco_content_item / move_umbraco_content_item it later.
/// </summary>
[AITool("add_umbraco_content_item", "Add Umbraco Content Item", ScopeId = ContentWriteScope.ScopeId, IsDestructive = true, RequiresApproval = false)]
public class AddUmbracoContentItemTool(
    IContentEditingService contentEditingService,
    IAIPropertyValueDispatcher dispatcher,
    IUmbracoWriteAuthorizer authorizer,
    PropertyEditorCollection propertyEditors,
    IJsonSerializer jsonSerializer,
    ITemplateService templateService,
    ILanguageService languageService,
    IOptionsMonitor<ContentSettings> contentSettings)
    : AIToolBase<AddUmbracoContentItemArgs>
{
    private readonly ContentEditorValueReader _valueReader = new(propertyEditors, jsonSerializer);

    /// <summary>
    /// Initializes a new instance of the <see cref="AddUmbracoContentItemTool"/> class.
    /// </summary>
    [Obsolete("Use the constructor that accepts an ILanguageService. Will be removed in v20.")]
    public AddUmbracoContentItemTool(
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
    /// Initializes a new instance of the <see cref="AddUmbracoContentItemTool"/> class.
    /// </summary>
    [Obsolete("Use the constructor that accepts a PropertyEditorCollection and an IJsonSerializer. Will be removed in v20")]
    public AddUmbracoContentItemTool(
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
    /// Initializes a new instance of the <see cref="AddUmbracoContentItemTool"/> class.
    /// </summary>
    [Obsolete("Use the constructor that accepts an ITemplateService. Will be removed in v20")]
    public AddUmbracoContentItemTool(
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

    private static readonly JsonSerializerOptions AddItemArgsSerializerOptions = new(JsonSerializerDefaults.Web);

    /// <inheritdoc />
    public override string Description =>
        "Adds a new item to a collection-shaped content property (Block List, Block Grid, etc.), " +
        "including nested inside another block — for a Block List inside a block, chain calls: first " +
        "add_umbraco_content_item on the outer property, then a second call whose Path descends into the " +
        "returned BlockKey. NOTE: rich text properties reject this operation — embed a block into rich " +
        "text by set_umbraco_content_value-ing a markup placeholder first, then targeting the embedded " +
        "block's properties via Path. Call get_content_type_schema first to discover valid element types " +
        "and property shapes. Persists immediately as a draft — call publish_umbraco_content afterward to " +
        "make the change live.";

    /// <inheritdoc />
    protected override async Task<object> ExecuteAsync(AddUmbracoContentItemArgs args, CancellationToken cancellationToken = default)
    {
        var addItemArgs = new AIAddItemArgs(
            ElementType: args.ElementType,
            Values: ToJsonObject(args.Values),
            SettingsValues: ToJsonObject(args.SettingsValues),
            Position: args.Position);
        var dispatchArgs = JsonSerializer.SerializeToNode(addItemArgs, AddItemArgsSerializerOptions);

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
            AIPropertyOperation.AddItem,
            dispatchArgs,
            args.Culture,
            args.Segment,
            cancellationToken);

        return new AddUmbracoContentItemResult(outcome.Success, outcome.BlockKey, outcome.Message);
    }

    /// <inheritdoc />
    protected override string? DescribeInvocation(AddUmbracoContentItemArgs args)
    {
        var propertyAlias = args.Path.LastOrDefault()?.Alias;
        if (propertyAlias is null)
        {
            return null;
        }

        return args.ElementType is { Length: > 0 }
            ? $"Add a new '{args.ElementType}' item to '{propertyAlias}'."
            : $"Add a new item to '{propertyAlias}'.";
    }

    private static JsonObject? ToJsonObject(Dictionary<string, JsonElement>? values)
    {
        if (values is null)
        {
            return null;
        }

        var obj = new JsonObject();
        foreach (var (key, value) in values)
        {
            obj[key] = JsonNode.Parse(value.GetRawText());
        }

        return obj;
    }
}

/// <summary>
/// Result of the add Umbraco content item tool.
/// </summary>
public record AddUmbracoContentItemResult(
    bool Success,
    Guid? BlockKey,
    string? Message);
