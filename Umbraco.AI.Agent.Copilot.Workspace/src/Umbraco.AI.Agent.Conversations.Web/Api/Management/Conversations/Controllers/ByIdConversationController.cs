using Asp.Versioning;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Controllers;

/// <summary>
/// Gets a single conversation by id.
/// </summary>
[ApiVersion("1.0")]
public class ByIdConversationController : ConversationControllerBase
{
    private readonly IAIConversationService _conversationService;
    private readonly IUserService _userService;
    private readonly IUmbracoMapper _umbracoMapper;

    /// <summary>Initializes a new instance of the <see cref="ByIdConversationController"/> class.</summary>
    [ActivatorUtilitiesConstructor]
    public ByIdConversationController(
        IAIConversationService conversationService,
        IUserService userService,
        IUmbracoMapper umbracoMapper)
    {
        _conversationService = conversationService;
        _userService = userService;
        _umbracoMapper = umbracoMapper;
    }

    /// <summary>Initializes a new instance of the <see cref="ByIdConversationController"/> class.</summary>
    [Obsolete("Use the constructor that takes an IUserService. Will be removed in v21.")]
    public ByIdConversationController(IAIConversationService conversationService, IUmbracoMapper umbracoMapper)
        : this(conversationService, StaticServiceProvider.Instance.GetRequiredService<IUserService>(), umbracoMapper)
    {
    }

    /// <summary>Gets a conversation the acting user owns or collaborates on by id.</summary>
    /// <param name="id">The conversation id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// The conversation, or 404 if not found for the current user. A read-only recipient gets 404 and reads it
    /// through <c>shared-view</c>.
    /// </returns>
    [HttpGet("{id:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ConversationResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        var conversation = await _conversationService.GetConversationForMemberAsync(id, cancellationToken);
        if (conversation is null)
        {
            return ConversationNotFound();
        }

        return Ok(await ConversationResponseModelFactory.MapAsync(_umbracoMapper, _userService, conversation));
    }
}
