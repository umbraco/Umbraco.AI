using Asp.Versioning;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Umbraco.AI.Agent.Conversations.Core.Conversations;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Controllers;

/// <summary>
/// Archives a conversation for the acting user alone.
/// </summary>
[ApiVersion("1.0")]
public class ArchiveConversationForMeController : ConversationControllerBase
{
    private readonly IAIConversationService _conversationService;

    /// <summary>Initializes a new instance of the <see cref="ArchiveConversationForMeController"/> class.</summary>
    public ArchiveConversationForMeController(IAIConversationService conversationService)
    {
        _conversationService = conversationService;
    }

    /// <summary>Archives a conversation the acting user can read, for them alone.</summary>
    /// <param name="id">The conversation id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>204 No Content, or 404 if the current user can't read the conversation.</returns>
    [HttpPut("{id:guid}/archive/me")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ArchiveForMe(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            await _conversationService.SetConversationArchivedForMeAsync(id, true, cancellationToken);
        }
        catch (InvalidOperationException)
        {
            return ConversationNotFound();
        }

        return NoContent();
    }

    /// <summary>Removes the acting user's own archive. An archive for everyone stays.</summary>
    /// <param name="id">The conversation id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>204 No Content, or 404 if the current user can't read the conversation.</returns>
    [HttpDelete("{id:guid}/archive/me")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RestoreForMe(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            await _conversationService.SetConversationArchivedForMeAsync(id, false, cancellationToken);
        }
        catch (InvalidOperationException)
        {
            return ConversationNotFound();
        }

        return NoContent();
    }
}
