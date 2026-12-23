using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Umbraco.AI.Agent.Conversations.Core;
using Umbraco.AI.Agent.Conversations.Core.Attachments;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;
using Umbraco.AI.Web.Api.Management.Context.Models;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Controllers;

/// <summary>
/// Replaces a conversation's contexts and resources, for its owner or a collaborator.
/// </summary>
[ApiVersion("1.0")]
public class UpdateConversationAttachmentsController : ConversationControllerBase
{
    private readonly IAIConversationService _conversationService;
    private readonly IUserService _userService;
    private readonly IUmbracoMapper _umbracoMapper;

    /// <summary>Initializes a new instance of the <see cref="UpdateConversationAttachmentsController"/> class.</summary>
    public UpdateConversationAttachmentsController(
        IAIConversationService conversationService,
        IUserService userService,
        IUmbracoMapper umbracoMapper)
    {
        _conversationService = conversationService;
        _userService = userService;
        _umbracoMapper = umbracoMapper;
    }

    /// <summary>Replaces the contexts and resources of a conversation the acting user owns or collaborates on.</summary>
    /// <param name="id">The conversation id.</param>
    /// <param name="model">The full lists.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// 200 with the conversation, 400 if the save was cancelled, 403 if the change removes something someone
    /// else added (and the user isn't the owner) or adds something the user can't use, or 404 if not found for
    /// the current user.
    /// </returns>
    [HttpPut("{id:guid}/attachments")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ConversationResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateAttachments(
        Guid id,
        [FromBody] ConversationAttachmentsRequestModel model,
        CancellationToken cancellationToken = default)
    {
        var resources = _umbracoMapper.MapEnumerable<ContextResourceModel, AIAttachedResource>(model.Resources);

        AIConversation updated;
        try
        {
            updated = await _conversationService.UpdateConversationAttachmentsAsync(
                id, model.ContextIds.ToList(), resources, cancellationToken);
        }
        catch (AIConversationSaveCancelledException ex)
        {
            return ConversationSaveCancelled(ex);
        }
        catch (AIAttachmentForbiddenException ex)
        {
            return AttachmentForbidden(ex);
        }
        catch (InvalidOperationException)
        {
            return ConversationNotFound();
        }

        return Ok(await ConversationResponseModelFactory.MapAsync(_umbracoMapper, _userService, updated));
    }
}
