using Asp.Versioning;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Umbraco.AI.Agent.Conversations.Core.Projects;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Controllers;

/// <summary>
/// Stops sharing one of the acting user's own projects.
/// </summary>
[ApiVersion("1.0")]
public class StopSharingProjectController : ProjectControllerBase
{
    private readonly IAIProjectShareService _shareService;

    /// <summary>Initializes a new instance of the <see cref="StopSharingProjectController"/> class.</summary>
    public StopSharingProjectController(
        IAIProjectShareService shareService)
    {
        _shareService = shareService;
    }

    /// <summary>Revokes every share of one of the acting user's own projects. The owner stays.</summary>
    /// <returns>204 No Content, or 404 if not found for the current user.</returns>
    [HttpDelete("{id:guid}/shares")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> StopSharing(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            await _shareService.StopSharingProjectAsync(id, cancellationToken);
        }
        catch (InvalidOperationException)
        {
            return ProjectNotFound();
        }

        return NoContent();
    }
}
