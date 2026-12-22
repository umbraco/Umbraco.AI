using Asp.Versioning;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Attachments;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Controllers;

/// <summary>
/// Creates a conversation.
/// </summary>
[ApiVersion("1.0")]
public class CreateConversationController : ConversationControllerBase
{
    private readonly IAIConversationService _conversationService;
    private readonly IUserService _userService;
    private readonly IUmbracoMapper _umbracoMapper;

    /// <summary>Initializes a new instance of the <see cref="CreateConversationController"/> class.</summary>
    [ActivatorUtilitiesConstructor]
    public CreateConversationController(
        IAIConversationService conversationService,
        IUserService userService,
        IUmbracoMapper umbracoMapper)
    {
        _conversationService = conversationService;
        _userService = userService;
        _umbracoMapper = umbracoMapper;
    }

    /// <summary>Initializes a new instance of the <see cref="CreateConversationController"/> class.</summary>
    [Obsolete("Use the constructor that takes an IUserService. Will be removed in v21.")]
    public CreateConversationController(IAIConversationService conversationService, IUmbracoMapper umbracoMapper)
        : this(conversationService, StaticServiceProvider.Instance.GetRequiredService<IUserService>(), umbracoMapper)
    {
    }

    /// <summary>Creates a conversation owned by the acting user.</summary>
    /// <param name="model">The creation request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The created conversation's id.</returns>
    [HttpPost]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ConversationResponseModel), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Create(
        [FromBody] CreateConversationRequestModel model,
        CancellationToken cancellationToken = default)
    {
        var conversation = _umbracoMapper.Map<AIConversation>(model)!;
        AIConversation created;
        try
        {
            created = await _conversationService.CreateConversationAsync(conversation, cancellationToken);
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

        return CreatedAtAction(
            nameof(ByIdConversationController.GetById),
            "ByIdConversation",
            new { id = created.Id },
            await ConversationResponseModelFactory.MapAsync(_umbracoMapper, _userService, created));
    }
}
