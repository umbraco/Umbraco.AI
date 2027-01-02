using Asp.Versioning;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Umbraco.AI.Agent.Conversations.Core.Projects;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Controllers;

/// <summary>
/// Removes the acting user from a project shared with them.
/// </summary>
[ApiVersion("1.0")]
public class LeaveProjectController : ProjectControllerBase
{
    private readonly IAIProjectShareService _shareService;

    /// <summary>Initializes a new instance of the <see cref="LeaveProjectController"/> class.</summary>
    public LeaveProjectController(
        IAIProjectShareService shareService)
    {
        _shareService = shareService;
    }

    /// <summary>Leaves a project: revokes the acting user's own share.</summary>
    /// <returns>
    /// 204 No Content, 400 if the acting user is the owner (they hand it over first), or 404 if they have no active
    /// share.
    /// </returns>
    [HttpDelete("{id:guid}/shares/me")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Leave(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            await _shareService.LeaveProjectAsync(id, cancellationToken);
        }
        catch (AIProjectOwnerCannotLeaveException)
        {
            return ProjectOwnerCannotLeave();
        }
        catch (InvalidOperationException)
        {
            return ProjectNotFound();
        }

        return NoContent();
    }
}
