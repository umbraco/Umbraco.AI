using System.ComponentModel;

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
/// Arguments for the ClearUmbracoContentValue tool.
/// </summary>
public record ClearUmbracoContentValueArgs(
    [property: Description("The unique key (GUID) of the content item to update.")]
    Guid Key,

    [property: Description("Path identifying the property to clear, potentially nested inside a block. An array alternating property-alias segments and block-key segments. Must start and end with an alias segment.")]
    IReadOnlyList<UmbracoPropertyPathSegmentArg> Path,

    [property: Description("Optional culture code, as listed in the item's cultures. Omit for invariant content.")]
    string? Culture = null,

    [property: Description("Optional segment identifier when the content item is segmented.")]
    string? Segment = null);

/// <summary>
/// Tool that clears a content property's value back to the editor's empty/null state, including
/// properties nested inside blocks.
/// </summary>
[AITool("clear_umbraco_content_value", "Clear Umbraco Content Value", ScopeId = ContentWriteScope.ScopeId, IsDestructive = true, RequiresApproval = false)]
public class ClearUmbracoContentValueTool(
    IContentEditingService contentEditingService,
    IAIPropertyValueDispatcher dispatcher,
    IUmbracoWriteAuthorizer authorizer,
    PropertyEditorCollection propertyEditors,
    IJsonSerializer jsonSerializer,
    ITemplateService templateService,
    ILanguageService languageService,
    IOptionsMonitor<ContentSettings> contentSettings)
    : AIToolBase<ClearUmbracoContentValueArgs>
{
    private readonly ContentEditorValueReader _valueReader = new(propertyEditors, jsonSerializer);

    /// <summary>
    /// Initializes a new instance of the <see cref="ClearUmbracoContentValueTool"/> class.
    /// </summary>
    [Obsolete("Use the constructor that accepts an ILanguageService. Will be removed in v20.")]
    public ClearUmbracoContentValueTool(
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
    /// Initializes a new instance of the <see cref="ClearUmbracoContentValueTool"/> class.
    /// </summary>
    [Obsolete("Use the constructor that accepts a PropertyEditorCollection and an IJsonSerializer. Will be removed in v20")]
    public ClearUmbracoContentValueTool(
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
    /// Initializes a new instance of the <see cref="ClearUmbracoContentValueTool"/> class.
    /// </summary>
    [Obsolete("Use the constructor that accepts an ITemplateService. Will be removed in v20")]
    public ClearUmbracoContentValueTool(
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
        "Clears a content property's value back to the editor's empty/null state, including properties " +
        "nested inside blocks (identify the nesting via Path). Persists immediately as a draft — call " +
        "publish_umbraco_content afterward to make the change live.";

    /// <inheritdoc />
    protected override async Task<object> ExecuteAsync(ClearUmbracoContentValueArgs args, CancellationToken cancellationToken = default)
    {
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
            AIPropertyOperation.ClearValue,
            args: null,
            args.Culture,
            args.Segment,
            cancellationToken);

        return new ClearUmbracoContentValueResult(outcome.Success, outcome.Message);
    }

    /// <inheritdoc />
    protected override string? DescribeInvocation(ClearUmbracoContentValueArgs args)
    {
        var propertyAlias = args.Path.LastOrDefault()?.Alias;
        return propertyAlias is null ? null : $"Clear the '{propertyAlias}' property.";
    }
}

/// <summary>
/// Result of the clear Umbraco content value tool.
/// </summary>
public record ClearUmbracoContentValueResult(
    bool Success,
    string? Message);
