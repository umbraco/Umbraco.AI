using Asp.Versioning;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Umbraco.AI.Agent.Conversations.Core.Conversations;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Controllers;

/// <summary>
/// Archives a conversation for everyone, which only its owner can do.
/// </summary>
[ApiVersion("1.0")]
public class ArchiveConversationController : ConversationControllerBase
{
    private readonly IAIConversationService _conversationService;

    /// <summary>Initializes a new instance of the <see cref="ArchiveConversationController"/> class.</summary>
    public ArchiveConversationController(IAIConversationService conversationService)
    {
        _conversationService = conversationService;
    }

    /// <summary>Archives one of the acting user's conversations for everyone.</summary>
    /// <param name="id">The conversation id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>204 No Content, 400 if the save was cancelled, 403 if the current user can read the conversation but isn't its
    /// owner, or 404 if they can't read it.</returns>
    [HttpPut("{id:guid}/archive")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ArchiveForEveryone(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            await _conversationService.SetConversationArchivedForEveryoneAsync(id, true, cancellationToken);
        }
        catch (AIConversationSaveCancelledException ex)
        {
            return ConversationSaveCancelled(ex);
        }
        catch (AIConversationArchiveForbiddenException)
        {
            return ConversationArchiveForbidden();
        }
        catch (InvalidOperationException)
        {
            return ConversationNotFound();
        }

        return NoContent();
    }

    /// <summary>Restores one of the acting user's conversations for everyone, and for them.</summary>
    /// <param name="id">The conversation id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>204 No Content, 400 if the save was cancelled, 403 if the current user can read the conversation but isn't its
    /// owner, or 404 if they can't read it.</returns>
    [HttpDelete("{id:guid}/archive")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RestoreForEveryone(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            await _conversationService.SetConversationArchivedForEveryoneAsync(id, false, cancellationToken);
        }
        catch (AIConversationSaveCancelledException ex)
        {
            return ConversationSaveCancelled(ex);
        }
        catch (AIConversationArchiveForbiddenException)
        {
            return ConversationArchiveForbidden();
        }
        catch (InvalidOperationException)
        {
            return ConversationNotFound();
        }

        return NoContent();
    }
}
