using Asp.Versioning;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Attachments;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;
using Umbraco.Cms.Core.Mapping;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Controllers;

/// <summary>
/// Updates a conversation's metadata (rename, pin, archive, re-home, change agent/profile).
/// </summary>
[ApiVersion("1.0")]
public class UpdateConversationController : ConversationControllerBase
{
    private readonly IAIConversationService _conversationService;
    private readonly IUmbracoMapper _umbracoMapper;

    /// <summary>Initializes a new instance of the <see cref="UpdateConversationController"/> class.</summary>
    public UpdateConversationController(IAIConversationService conversationService, IUmbracoMapper umbracoMapper)
    {
        _conversationService = conversationService;
        _umbracoMapper = umbracoMapper;
    }

    /// <summary>Updates one of the acting user's conversations.</summary>
    /// <param name="id">The conversation id.</param>
    /// <param name="model">The update request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// 204 No Content, 400 if the save was cancelled, 403 if something can't be attached or the current user
    /// can't move the conversation out of its project, or 404 if not found for the current user.
    /// </returns>
    [HttpPut("{id:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdateConversationRequestModel model,
        CancellationToken cancellationToken = default)
    {
        var conversation = _umbracoMapper.Map<AIConversation>(model)!;
        conversation.Id = id;

        try
        {
            await _conversationService.UpdateConversationAsync(conversation, cancellationToken);
        }
        catch (AIConversationSaveCancelledException ex)
        {
            return ConversationSaveCancelled(ex);
        }
        catch (AIProjectUnavailableException)
        {
            return ConversationProjectUnavailable();
        }
        catch (AIAttachmentForbiddenException ex)
        {
            return AttachmentForbidden(ex);
        }
        catch (AIConversationMoveForbiddenException)
        {
            return ConversationMoveForbidden();
        }
        catch (InvalidOperationException)
        {
            return ConversationNotFound();
        }

        return NoContent();
    }
}
