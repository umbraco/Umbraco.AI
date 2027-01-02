using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Controllers;

/// <summary>
/// Hands one of the acting user's own conversations to a collaborator.
/// </summary>
[ApiVersion("1.0")]
public class TransferConversationOwnerController : ConversationControllerBase
{
    private readonly IAIConversationShareService _shareService;
    private readonly IUserService _userService;
    private readonly IUmbracoMapper _umbracoMapper;

    /// <summary>Initializes a new instance of the <see cref="TransferConversationOwnerController"/> class.</summary>
    public TransferConversationOwnerController(
        IAIConversationShareService shareService,
        IUserService userService,
        IUmbracoMapper umbracoMapper)
    {
        _shareService = shareService;
        _userService = userService;
        _umbracoMapper = umbracoMapper;
    }

    /// <summary>Makes a collaborator the owner of one of the acting user's own conversations.</summary>
    /// <param name="id">The conversation id.</param>
    /// <param name="model">The new owner, and whether the old one leaves.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// 200 with the conversation, 400 if the chosen user isn't a collaborator who can use the backoffice, or
    /// 404 if not found for the current user.
    /// </returns>
    [HttpPut("{id:guid}/owner")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ConversationResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> TransferOwner(
        Guid id,
        [FromBody] TransferConversationOwnerRequestModel model,
        CancellationToken cancellationToken = default)
    {
        AIConversation conversation;
        try
        {
            conversation = await _shareService.TransferConversationOwnerAsync(id, model.UserKey, model.Leave, cancellationToken);
        }
        catch (AIConversationNewOwnerInvalidException ex)
        {
            return ConversationNewOwnerInvalid(ex);
        }
        catch (InvalidOperationException)
        {
            return ConversationNotFound();
        }

        return Ok(await ConversationResponseModelFactory.MapAsync(_umbracoMapper, _userService, conversation));
    }
}
