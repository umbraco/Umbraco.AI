using System.Text.Json;

using Asp.Versioning;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.EditableModels;
using Umbraco.AI.Web.Api.Management.ContextResourceTypes.Models;

namespace Umbraco.AI.Web.Api.Management.ContextResourceTypes.Controllers;

/// <summary>
/// Controller to measure how much text a context resource would give the AI.
/// </summary>
/// <remarks>
/// Does not require AI section access, for the same reason as <see cref="AllContextResourceTypeController"/>:
/// the resource editor is reused outside the AI section. Reading the resource's source (for example media)
/// is authorized per acting user by the resource type itself, so a user can only measure what they can read.
/// </remarks>
[ApiVersion("1.0")]
public class MeasureContextResourceTypeController : ContextResourceTypeControllerBase
{
    private readonly AIContextResourceTypeCollection _contextResourceTypes;
    private readonly IAIEditableModelResolver _modelResolver;
    private readonly IOptions<AIContextOptions> _contextOptions;

    /// <summary>
    /// Initializes a new instance of the <see cref="MeasureContextResourceTypeController"/> class.
    /// </summary>
    public MeasureContextResourceTypeController(
        AIContextResourceTypeCollection contextResourceTypes,
        IAIEditableModelResolver modelResolver,
        IOptions<AIContextOptions> contextOptions)
    {
        _contextResourceTypes = contextResourceTypes;
        _modelResolver = modelResolver;
        _contextOptions = contextOptions;
    }

    /// <summary>
    /// Measure how much text a context resource of the given type would give the AI.
    /// </summary>
    /// <param name="id">The unique identifier of the context resource type.</param>
    /// <param name="requestModel">The resource's settings.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The measurement.</returns>
    [HttpPost($"{{{nameof(id)}}}/measure")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ContextResourceMeasurementResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MeasureContextResource(
        string id,
        MeasureContextResourceRequestModel requestModel,
        CancellationToken cancellationToken = default)
    {
        var resourceType = _contextResourceTypes.GetById(id);
        // Internal resource types are not author-visible, so they are not measurable either.
        if (resourceType is null || resourceType.IsInternal)
        {
            return ResourceTypeNotFound();
        }

        // Bind check only, to answer 400 for settings that do not fit the type. The raw settings are what
        // gets measured: the resource type resolves them itself, as the context processor does, and a
        // typed copy would be resolved a second time ($$ literals and $ references would break).
        if (resourceType.SettingsType is not null)
        {
            try
            {
                _modelResolver.ResolveModel(resourceType.SettingsType, requestModel.Settings);
            }
            catch (Exception ex) when (ex is InvalidOperationException or JsonException)
            {
                return InvalidSettings(ex.Message);
            }
        }

        var measurement = await resourceType.MeasureAsync(
            resourceType.SettingsType is null ? null : requestModel.Settings,
            cancellationToken);

        return Ok(new ContextResourceMeasurementResponseModel
        {
            Characters = measurement.Characters,
            Words = measurement.Words,
            Status = MapStatus(measurement.Status),
            Detail = measurement.Detail,
            AlwaysLimitCharacters = _contextOptions.Value.InjectedResourceMaxCharacters,
        });
    }

    private static ContextResourceMeasurementStatusModel MapStatus(AIContextResourceMeasurementStatus status)
        => status switch
        {
            AIContextResourceMeasurementStatus.Ok => ContextResourceMeasurementStatusModel.Ok,
            AIContextResourceMeasurementStatus.Empty => ContextResourceMeasurementStatusModel.Empty,
            AIContextResourceMeasurementStatus.Unsupported => ContextResourceMeasurementStatusModel.Unsupported,
            AIContextResourceMeasurementStatus.Unavailable => ContextResourceMeasurementStatusModel.Unavailable,
            AIContextResourceMeasurementStatus.TooLarge => ContextResourceMeasurementStatusModel.TooLarge,
            AIContextResourceMeasurementStatus.Failed => ContextResourceMeasurementStatusModel.Failed,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown measurement status."),
        };
}
