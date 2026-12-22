using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Umbraco.AI.Agent.Conversations.Core.Conversations;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Controllers;

/// <summary>
/// Removes the acting user from a conversation shared with them.
/// </summary>
[ApiVersion("1.0")]
public class LeaveConversationController : ConversationControllerBase
{
    private readonly IAIConversationShareService _shareService;

    /// <summary>Initializes a new instance of the <see cref="LeaveConversationController"/> class.</summary>
    public LeaveConversationController(IAIConversationShareService shareService)
    {
        _shareService = shareService;
    }

    /// <summary>Leaves a conversation: revokes the acting user's own share.</summary>
    /// <param name="id">The conversation id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// 204 No Content, 400 if the acting user is the owner (they hand it over first), or 404 if they have no
    /// active share.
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
            await _shareService.LeaveConversationAsync(id, cancellationToken);
        }
        catch (AIConversationOwnerCannotLeaveException)
        {
            return ConversationOwnerCannotLeave();
        }
        catch (InvalidOperationException)
        {
            return ConversationNotFound();
        }

        return NoContent();
    }
}
