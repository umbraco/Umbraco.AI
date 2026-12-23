using Asp.Versioning;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Umbraco.AI.Agent.Conversations.Core.Projects;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Controllers;

/// <summary>
/// Revokes one recipient's share of one of the acting user's own projects.
/// </summary>
[ApiVersion("1.0")]
public class RevokeProjectShareController : ProjectControllerBase
{
    private readonly IAIProjectShareService _shareService;

    /// <summary>Initializes a new instance of the <see cref="RevokeProjectShareController"/> class.</summary>
    public RevokeProjectShareController(
        IAIProjectShareService shareService)
    {
        _shareService = shareService;
    }

    /// <summary>Revokes a recipient's active share of a project.</summary>
    /// <returns>204 No Content, or 404 if the project isn't owned by the acting user or there is no active share for that recipient.</returns>
    [HttpDelete("{id:guid}/shares/{userKey:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Revoke(Guid id, Guid userKey, CancellationToken cancellationToken = default)
    {
        try
        {
            await _shareService.RevokeProjectShareAsync(id, userKey, cancellationToken);
        }
        catch (InvalidOperationException)
        {
            return ProjectNotFound();
        }

        return NoContent();
    }
}
