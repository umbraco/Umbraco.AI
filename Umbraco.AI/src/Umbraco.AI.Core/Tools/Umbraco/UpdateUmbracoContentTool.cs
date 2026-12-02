using System.ComponentModel;
using System.Text.Json;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Umbraco.AI.Core.PropertyValueOperations;
using Umbraco.AI.Core.Tools.Scopes;
using Umbraco.Cms.Core.Actions;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.ContentEditing;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Services;
using Umbraco.Extensions;

namespace Umbraco.AI.Core.Tools.Umbraco;

/// <summary>
/// Arguments for the UpdateUmbracoContent tool.
/// </summary>
public record UpdateUmbracoContentArgs(
    [property: Description("The unique key (GUID) of the content item to update.")]
    Guid Key,

    [property: Description("Optional new name for the content item. Omit to leave the name unchanged.")]
    string? Name,

    [property: Description("Optional simple/scalar property values to patch, keyed by property alias. Only the aliases listed here are changed — every other property on the content item keeps its current value. NOT suitable for Block List, Block Grid, or other structured properties — use set_umbraco_content_value/add_umbraco_content_item for those instead. Call get_content_type_schema first to see each property's expected value shape.")]
    Dictionary<string, JsonElement>? PropertyValues,

    [property: Description("Optional culture code, as listed in the item's cultures. Omit for invariant content. To add a translation the item doesn't have yet, pass a configured language you may edit together with Name.")]
    string? Culture = null);

/// <summary>
/// Tool that patches an existing Umbraco content item's name and/or simple property values — properties
/// not named in <see cref="UpdateUmbracoContentArgs.PropertyValues"/> keep their current value. Changes
/// are saved as a draft — call publish_umbraco_content afterward to make them live.
/// </summary>
[AITool("update_umbraco_content", "Update Umbraco Content", ScopeId = ContentWriteScope.ScopeId, IsDestructive = true, RequiresApproval = false)]
public class UpdateUmbracoContentTool(
    IContentEditingService contentEditingService,
    IUmbracoWriteAuthorizer authorizer,
    PropertyEditorCollection propertyEditors,
    IJsonSerializer jsonSerializer,
    ITemplateService templateService,
    IAIPropertyValueDispatcher dispatcher,
    ILanguageService languageService,
    IOptionsMonitor<ContentSettings> contentSettings)
    : AIToolBase<UpdateUmbracoContentArgs>
{
    private readonly ContentEditorValueReader _valueReader = new(propertyEditors, jsonSerializer);

    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateUmbracoContentTool"/> class.
    /// </summary>
    [Obsolete("Use the constructor that accepts an ILanguageService. Will be removed in v20.")]
    public UpdateUmbracoContentTool(
        IContentEditingService contentEditingService,
        IUmbracoWriteAuthorizer authorizer,
        PropertyEditorCollection propertyEditors,
        IJsonSerializer jsonSerializer,
        ITemplateService templateService,
        IAIPropertyValueDispatcher dispatcher)
        : this(
            contentEditingService,
            authorizer,
            propertyEditors,
            jsonSerializer,
            templateService,
            dispatcher,
            StaticServiceProvider.Instance.GetRequiredService<ILanguageService>(),
            StaticServiceProvider.Instance.GetRequiredService<IOptionsMonitor<ContentSettings>>())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateUmbracoContentTool"/> class.
    /// </summary>
    [Obsolete("Use the constructor that accepts an IAIPropertyValueDispatcher. Will be removed in v20")]
    public UpdateUmbracoContentTool(
        IContentEditingService contentEditingService,
        IUmbracoWriteAuthorizer authorizer,
        PropertyEditorCollection propertyEditors,
        IJsonSerializer jsonSerializer,
        ITemplateService templateService)
        : this(
            contentEditingService,
            authorizer,
            propertyEditors,
            jsonSerializer,
            templateService,
            StaticServiceProvider.Instance.GetRequiredService<IAIPropertyValueDispatcher>())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateUmbracoContentTool"/> class.
    /// </summary>
    [Obsolete("Use the constructor that accepts a PropertyEditorCollection and an IJsonSerializer. Will be removed in v20")]
    public UpdateUmbracoContentTool(
        IContentEditingService contentEditingService,
        IUmbracoWriteAuthorizer authorizer)
        : this(
            contentEditingService,
            authorizer,
            StaticServiceProvider.Instance.GetRequiredService<PropertyEditorCollection>(),
            StaticServiceProvider.Instance.GetRequiredService<IJsonSerializer>(),
            StaticServiceProvider.Instance.GetRequiredService<ITemplateService>())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateUmbracoContentTool"/> class.
    /// </summary>
    [Obsolete("Use the constructor that accepts an ITemplateService. Will be removed in v20")]
    public UpdateUmbracoContentTool(
        IContentEditingService contentEditingService,
        IUmbracoWriteAuthorizer authorizer,
        PropertyEditorCollection propertyEditors,
        IJsonSerializer jsonSerializer)
        : this(
            contentEditingService,
            authorizer,
            propertyEditors,
            jsonSerializer,
            StaticServiceProvider.Instance.GetRequiredService<ITemplateService>())
    {
    }

    /// <inheritdoc />
    public override string Description =>
        "Patches an existing Umbraco content item's name and/or simple property values, saving as a draft. " +
        "Only the fields you pass are changed — Name and PropertyValues are both optional, and any property " +
        "alias not included in PropertyValues keeps its current value. Call publish_umbraco_content afterward " +
        "to make the changes live. Call get_content_type_schema first to discover valid property aliases and " +
        "value shapes. Only simple/scalar property values can be set here — for Block List, Block Grid, or " +
        "other structured properties, use set_umbraco_content_value or add_umbraco_content_item instead.";

    /// <inheritdoc />
    protected override async Task<object> ExecuteAsync(UpdateUmbracoContentArgs args, CancellationToken cancellationToken = default)
    {
        if (args.Key == Guid.Empty)
        {
            return new UpdateUmbracoContentResult(false, null, "Content key cannot be empty.");
        }

        var authResult = await authorizer.AuthorizeContentAsync(ActionUpdate.ActionLetter, args.Key);
        if (!authResult.IsAuthorized)
        {
            return new UpdateUmbracoContentResult(false, null, authResult.Message);
        }

        var existing = await contentEditingService.GetAsync(args.Key);
        if (existing is null)
        {
            return new UpdateUmbracoContentResult(false, null, $"Content with key '{args.Key}' was not found.");
        }

        // Adding a translation is the one way to bring a new language version into being, and it needs a
        // Name for it. Everything else for a language the item lacks is refused.
        var cultureResolution = await ContentCultureResolver.ResolveAsync(
            existing, args.Key, args.Culture, allowNewCulture: !string.IsNullOrWhiteSpace(args.Name), authorizer, languageService);
        if (!cultureResolution.Success)
        {
            return new UpdateUmbracoContentResult(false, null, cultureResolution.Error);
        }

        var culture = cultureResolution.Culture;

        // The CMS drops writes to shared properties for a user without default-language access (when
        // AllowEditInvariantFromNonDefault is off) yet reports success, so refuse them up front.
        var sharedRefusal = await SharedPropertyEditGuard.CheckAsync(
            existing, (args.PropertyValues ?? []).Keys, contentSettings, authorizer, languageService);
        if (sharedRefusal is not null)
        {
            return new UpdateUmbracoContentResult(false, null, sharedRefusal);
        }

        var validationError = await ContentPropertyValueOperationHelper.ValidatePropertyValuesAsync(
            dispatcher, existing.ContentType.Key, existing.ContentType.Variations, culture, args.PropertyValues, cancellationToken);
        if (validationError is not null)
        {
            return new UpdateUmbracoContentResult(false, null, validationError);
        }

        var explicitAliases = (args.PropertyValues ?? []).Keys.ToHashSet();

        // A shared property (one that doesn't vary by culture) is sent with no culture, like the backoffice
        // does; tagging it with the page's culture makes the CMS treat it as a culture-variant write.
        var sharedAliases = existing.Properties
            .Where(p => !p.PropertyType.Variations.HasFlag(ContentVariation.Culture))
            .Select(p => p.Alias)
            .ToHashSet();

        var properties = (args.PropertyValues ?? [])
            .Select(kvp => new PropertyValueModel
            {
                Alias = kvp.Key,
                Value = ContentPropertyValueOperationHelper.NormalizeIncomingValue(kvp.Value),
                Culture = sharedAliases.Contains(kvp.Key) ? null : culture,
            })
            .ToList();

        // Unlike a create, an update must send back every property it isn't changing, or the CMS clears
        // them (see ContentEditorValueReader.GetUnchangedValues).
        properties.AddRange(_valueReader.GetUnchangedValues(existing, explicitAliases, culture));

        // ContentEditingServiceBase.TryGetAndValidateContentType requires at least one Variants entry
        // matching the content type's own variance regardless of what Properties contains — an invariant
        // type demands one with Culture/Segment both null, otherwise the whole update fails with
        // ContentTypeCultureVarianceMismatch even when Name isn't changing.
        // A new language version takes the Name given for it, never another language's name.
        var variantName = cultureResolution.IsNewCulture
            ? args.Name!
            : args.Name ?? ContentToolHelpers.GetCurrentName(existing, culture);

        var updateModel = new ContentUpdateModel
        {
            Properties = properties,
            Variants = [new VariantModel { Name = variantName, Culture = culture }],
            TemplateKey = await ContentToolHelpers.GetTemplateKeyAsync(templateService, existing),
        };

        var attempt = await contentEditingService.UpdateAsync(args.Key, updateModel, authResult.UserKey!.Value);
        if (!attempt.Success || attempt.Result.Content is null)
        {
            return new UpdateUmbracoContentResult(false, null, attempt.Status.ToMessage());
        }

        return new UpdateUmbracoContentResult(
            true,
            ContentToolHelpers.BuildContentItem(attempt.Result.Content, culture, await languageService.GetDefaultIsoCodeAsync()),
            null);
    }

    /// <inheritdoc />
    protected override string? DescribeInvocation(UpdateUmbracoContentArgs args)
    {
        var parts = new List<string>();
        if (args.Name is not null)
        {
            parts.Add($"rename it to '{args.Name}'");
        }

        if (args.PropertyValues is { Count: > 0 })
        {
            parts.Add($"update {string.Join(", ", args.PropertyValues.Keys.Select(a => $"'{a}'"))}");
        }

        return parts.Count == 0 ? null : $"Update this content item: {string.Join(" and ", parts)}.";
    }
}

/// <summary>
/// Result of the update Umbraco content tool.
/// </summary>
public record UpdateUmbracoContentResult(
    bool Success,
    UmbracoContentItem? Content,
    string? Message);
