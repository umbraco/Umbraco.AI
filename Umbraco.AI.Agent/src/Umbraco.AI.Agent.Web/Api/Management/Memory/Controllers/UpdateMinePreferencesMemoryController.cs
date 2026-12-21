using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Agent.Web.Api.Management.Memory.Models;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Web.Api.Management.Memory.Controllers;

/// <summary>
/// Controller to set the signed-in user's personal memory switch.
/// </summary>
/// <remarks>
/// Backoffice access only, not AI section access. The switch is always the signed-in user's own.
/// </remarks>
[ApiVersion("1.0")]
public class UpdateMinePreferencesMemoryController : MemoryControllerBase
{
    private readonly IAIMemoryService _memoryService;

    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateMinePreferencesMemoryController"/> class.
    /// </summary>
    public UpdateMinePreferencesMemoryController(
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        IUmbracoMapper umbracoMapper,
        IUserService userService,
        AIMemorySpaceResolverCollection spaceResolvers,
        IAIMemoryService memoryService)
        : base(backOfficeSecurityAccessor, umbracoMapper, userService, spaceResolvers)
    {
        _memoryService = memoryService;
    }

    /// <summary>
    /// Set the signed-in user's personal memory switch.
    /// </summary>
    /// <param name="requestModel">The switch.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    [HttpPut("mine/preferences")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateMinePreferences(
        UpdateMinePreferencesRequestModel requestModel,
        CancellationToken cancellationToken = default)
    {
        if (CurrentUserKey is not { } userKey)
        {
            return NotSignedIn();
        }

        var saved = await _memoryService.SetPersonalMemorySwitchAsync(userKey, requestModel.AboutYouEnabled, cancellationToken);
        if (saved.Success)
        {
            return NoContent();
        }

        return saved.Result == AIMemoryOperationStatus.PreferenceNotSaved
            ? StatusCode(StatusCodes.Status500InternalServerError, new ProblemDetails
            {
                Type = "Error",
                Title = "Preference not saved",
                Detail = "The preference could not be saved.",
                Status = StatusCodes.Status500InternalServerError
            })
            : MemoryOperationStatusResult(saved.Result);
    }
}
