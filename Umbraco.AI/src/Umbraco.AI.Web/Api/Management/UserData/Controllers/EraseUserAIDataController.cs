using Asp.Versioning;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Umbraco.AI.Core.UserData;
using Umbraco.Cms.Api.Management.Security.Authorization.User;
using Umbraco.Cms.Core.Security.Authorization;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Web.Common.Authorization;
using Umbraco.Extensions;

namespace Umbraco.AI.Web.Api.Management.UserData.Controllers;

/// <summary>
/// Controller to erase one user's AI data, for GDPR erasure requests. Umbraco refuses to delete a user who has
/// logged in, so the user-delete handlers almost never run.
/// </summary>
/// <remarks>
/// Follows the CMS's own user actions: the Users section, then the current user's permission on that user.
/// Authorization runs before the existence check, so a caller without permission learns nothing about whether
/// the user exists.
/// </remarks>
[ApiVersion("1.0")]
[Authorize(Policy = AuthorizationPolicies.SectionAccessUsers)]
public class EraseUserAIDataController : UserDataControllerBase
{
    private readonly IAuthorizationService _authorizationService;
    private readonly IUserService _userService;
    private readonly IAIUserDataEraseService _eraseService;

    /// <summary>
    /// Initializes a new instance of the <see cref="EraseUserAIDataController"/> class.
    /// </summary>
    public EraseUserAIDataController(
        IAuthorizationService authorizationService,
        IUserService userService,
        IAIUserDataEraseService eraseService)
    {
        _authorizationService = authorizationService;
        _userService = userService;
        _eraseService = eraseService;
    }

    /// <summary>
    /// Erases the AI data stored about a user.
    /// </summary>
    /// <param name="userKey">The key of the user whose AI data is erased.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>204 when erased (also when the user had no AI data), 403 without permission, 404 for an unknown user.</returns>
    [HttpDelete("{userKey:guid}/ai-data")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> EraseUserAIData(
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        AuthorizationResult authorizationResult = await _authorizationService.AuthorizeResourceAsync(
            User,
            UserPermissionResource.WithKeys(userKey),
            AuthorizationPolicies.UserPermissionByResource);

        if (!authorizationResult.Succeeded)
        {
            return new StatusCodeResult(StatusCodes.Status403Forbidden);
        }

        if (await _userService.GetAsync(userKey) is null)
        {
            return NotFound(CreateProblemDetails("User not found", "The specified user could not be found."));
        }

        await _eraseService.EraseUserDataAsync(userKey, cancellationToken);
        return NoContent();
    }
}
