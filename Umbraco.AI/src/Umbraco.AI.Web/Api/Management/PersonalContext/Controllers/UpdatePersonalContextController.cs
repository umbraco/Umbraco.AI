using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.PersonalContext;
using Umbraco.AI.Core.Settings;
using Umbraco.AI.Web.Api.Management.PersonalContext.Models;
using Umbraco.Cms.Core.Mapping;

namespace Umbraco.AI.Web.Api.Management.PersonalContext.Controllers;

/// <summary>
/// Controller to replace the signed-in user's personal context.
/// </summary>
/// <remarks>
/// Backoffice access only (from the base class): the service scopes the write to the signed-in user.
/// </remarks>
[ApiVersion("1.0")]
public class UpdatePersonalContextController : PersonalContextControllerBase
{
    private readonly IAIPersonalContextService _personalContextService;
    private readonly IAISettingsService _settingsService;
    private readonly IUmbracoMapper _umbracoMapper;

    /// <summary>
    /// Initializes a new instance of the <see cref="UpdatePersonalContextController"/> class.
    /// </summary>
    public UpdatePersonalContextController(
        IAIPersonalContextService personalContextService,
        IAISettingsService settingsService,
        IUmbracoMapper umbracoMapper)
    {
        _personalContextService = personalContextService;
        _settingsService = settingsService;
        _umbracoMapper = umbracoMapper;
    }

    /// <summary>
    /// Replace the signed-in user's personal context.
    /// </summary>
    /// <param name="requestModel">The picked contexts and resources.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The saved personal context, with the IDs given to new resources.</returns>
    [HttpPut]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PersonalContextResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdatePersonalContext(
        UpdatePersonalContextRequestModel requestModel,
        CancellationToken cancellationToken = default)
    {
        IEnumerable<AIContextResource> resources =
            requestModel.Resources.Select(r => _umbracoMapper.Map<AIContextResource>(r)!);

        var result = await _personalContextService.SavePersonalContextAsync(
            requestModel.ContextIds,
            resources,
            cancellationToken);

        if (!result.Success)
        {
            return PersonalContextOperationStatusResult(result.Status);
        }

        AISettings settings = await _settingsService.GetSettingsAsync(cancellationToken);
        PersonalContextResponseModel response = _umbracoMapper.Map<PersonalContextResponseModel>(result.Result)!;
        response.PersonalContextEnabled = settings.PersonalContextEnabled;
        return Ok(response);
    }
}
