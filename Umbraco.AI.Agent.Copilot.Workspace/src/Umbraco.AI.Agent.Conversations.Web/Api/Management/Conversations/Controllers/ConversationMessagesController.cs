using Asp.Versioning;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;
using Umbraco.Cms.Api.Common.ViewModels.Pagination;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Controllers;

/// <summary>
/// Gets a page of a conversation's messages in sequence order.
/// </summary>
[ApiVersion("1.0")]
public class ConversationMessagesController : ConversationControllerBase
{
    private readonly IAIConversationService _conversationService;
    private readonly IUserService _userService;
    private readonly IUmbracoMapper _umbracoMapper;

    /// <summary>Initializes a new instance of the <see cref="ConversationMessagesController"/> class.</summary>
    [ActivatorUtilitiesConstructor]
    public ConversationMessagesController(
        IAIConversationService conversationService,
        IUserService userService,
        IUmbracoMapper umbracoMapper)
    {
        _conversationService = conversationService;
        _userService = userService;
        _umbracoMapper = umbracoMapper;
    }

    /// <summary>Initializes a new instance of the <see cref="ConversationMessagesController"/> class.</summary>
    [Obsolete("Use the constructor that takes an IUserService. Will be removed in v21.")]
    public ConversationMessagesController(IAIConversationService conversationService, IUmbracoMapper umbracoMapper)
        : this(conversationService, StaticServiceProvider.Instance.GetRequiredService<IUserService>(), umbracoMapper)
    {
    }

    /// <summary>Gets a page of messages for a conversation the acting user owns or collaborates on.</summary>
    /// <param name="id">The conversation id.</param>
    /// <param name="skip">Number of items to skip.</param>
    /// <param name="take">Number of items to take.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A paged list of messages, or 404 if the conversation is not found for the current user.</returns>
    [HttpGet("{id:guid}/messages")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PagedViewModel<MessageResponseModel>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMessages(
        Guid id,
        int skip = 0,
        int take = 100,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var (items, total) = await _conversationService.GetMessagesPagedAsync(id, skip, take, cancellationToken);

            return Ok(new PagedViewModel<MessageResponseModel>
            {
                Total = total,
                Items = await ConversationResponseModelFactory.MapMessagesAsync(_umbracoMapper, _userService, items),
            });
        }
        catch (InvalidOperationException)
        {
            return ConversationNotFound();
        }
    }
}
