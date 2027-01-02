using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Umbraco.AI.Agent.Conversations.Core.Conversations;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Controllers;

/// <summary>
/// Stops sharing one of the acting user's own conversations.
/// </summary>
[ApiVersion("1.0")]
public class StopSharingConversationController : ConversationControllerBase
{
    private readonly IAIConversationShareService _shareService;

    /// <summary>Initializes a new instance of the <see cref="StopSharingConversationController"/> class.</summary>
    public StopSharingConversationController(IAIConversationShareService shareService)
    {
        _shareService = shareService;
    }

    /// <summary>Revokes every share of one of the acting user's own conversations. The owner stays.</summary>
    /// <param name="id">The conversation id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>204 No Content, or 404 if not found for the current user.</returns>
    [HttpDelete("{id:guid}/shares")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> StopSharing(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            await _shareService.StopSharingConversationAsync(id, cancellationToken);
        }
        catch (InvalidOperationException)
        {
            return ConversationNotFound();
        }

        return NoContent();
    }
}
