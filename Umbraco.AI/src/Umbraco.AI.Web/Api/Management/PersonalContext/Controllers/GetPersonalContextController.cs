using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Umbraco.AI.Core.PersonalContext;
using Umbraco.AI.Core.Settings;
using Umbraco.AI.Web.Api.Management.PersonalContext.Models;
using Umbraco.Cms.Core.Mapping;

namespace Umbraco.AI.Web.Api.Management.PersonalContext.Controllers;

/// <summary>
/// Controller to get the signed-in user's personal context.
/// </summary>
/// <remarks>
/// Backoffice access only (from the base class), not AI section access: every editor owns a personal
/// context and the service scopes it to the signed-in user.
/// </remarks>
[ApiVersion("1.0")]
public class GetPersonalContextController : PersonalContextControllerBase
{
    private readonly IAIPersonalContextService _personalContextService;
    private readonly IAISettingsService _settingsService;
    private readonly IUmbracoMapper _umbracoMapper;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetPersonalContextController"/> class.
    /// </summary>
    public GetPersonalContextController(
        IAIPersonalContextService personalContextService,
        IAISettingsService settingsService,
        IUmbracoMapper umbracoMapper)
    {
        _personalContextService = personalContextService;
        _settingsService = settingsService;
        _umbracoMapper = umbracoMapper;
    }

    /// <summary>
    /// Get the signed-in user's personal context.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The user's personal context and whether the site uses it.</returns>
    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PersonalContextResponseModel), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPersonalContext(CancellationToken cancellationToken = default)
    {
        AIPersonalContext? personalContext = await _personalContextService.GetPersonalContextAsync(cancellationToken);
        if (personalContext is null)
        {
            return PersonalContextOperationStatusResult(AIPersonalContextOperationStatus.NotSignedIn);
        }

        AISettings settings = await _settingsService.GetSettingsAsync(cancellationToken);
        PersonalContextResponseModel response = _umbracoMapper.Map<PersonalContextResponseModel>(personalContext)!;
        response.PersonalContextEnabled = settings.PersonalContextEnabled;
        return Ok(response);
    }
}
