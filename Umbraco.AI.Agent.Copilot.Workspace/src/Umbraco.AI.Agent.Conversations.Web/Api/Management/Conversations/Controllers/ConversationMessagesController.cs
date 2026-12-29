using Asp.Versioning;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;
using Umbraco.AI.Core.Tools;
using Umbraco.Cms.Api.Common.ViewModels.Pagination;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Security;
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
    private readonly IBackOfficeSecurityAccessor _securityAccessor;
    private readonly AIToolCollection _tools;
    private readonly ILogger<ConversationMessagesController> _logger;

    /// <summary>Initializes a new instance of the <see cref="ConversationMessagesController"/> class.</summary>
    [ActivatorUtilitiesConstructor]
    public ConversationMessagesController(
        IAIConversationService conversationService,
        IUserService userService,
        IUmbracoMapper umbracoMapper,
        IBackOfficeSecurityAccessor securityAccessor,
        AIToolCollection tools,
        ILogger<ConversationMessagesController> logger)
    {
        _conversationService = conversationService;
        _userService = userService;
        _umbracoMapper = umbracoMapper;
        _securityAccessor = securityAccessor;
        _tools = tools;
        _logger = logger;
    }

    /// <summary>Initializes a new instance of the <see cref="ConversationMessagesController"/> class.</summary>
    [Obsolete("Use the constructor that takes all dependencies. Will be removed in v21.")]
    public ConversationMessagesController(IAIConversationService conversationService, IUmbracoMapper umbracoMapper)
        : this(
            conversationService,
            StaticServiceProvider.Instance.GetRequiredService<IUserService>(),
            umbracoMapper,
            StaticServiceProvider.Instance.GetRequiredService<IBackOfficeSecurityAccessor>(),
            StaticServiceProvider.Instance.GetRequiredService<AIToolCollection>(),
            StaticServiceProvider.Instance.GetRequiredService<ILogger<ConversationMessagesController>>())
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

            var models = await ConversationResponseModelFactory.MapMessagesAsync(_umbracoMapper, _userService, items);
            await AddWaitingPromptsAsync(items, models, cancellationToken);

            return Ok(new PagedViewModel<MessageResponseModel> { Total = total, Items = models });
        }
        catch (InvalidOperationException)
        {
            return ConversationNotFound();
        }
    }
    // Only here, not in the factory: nobody who reads a shared view is the person a call waits for.
    private async Task AddWaitingPromptsAsync(
        IReadOnlyList<AIMessage> items,
        IReadOnlyList<MessageResponseModel> models,
        CancellationToken cancellationToken)
    {
        if (_securityAccessor.BackOfficeSecurity?.CurrentUser?.Key is not { } userKey)
        {
            return;
        }

        var prompts = await AIWaitingApprovalPrompts.ResolveAsync(
            items,
            userKey,
            _tools,
            _logger,
            AIWaitingApprovalPrompts.DefaultTimeout,
            AIWaitingApprovalPrompts.SharedLookups,
            cancellationToken);

        for (var i = 0; i < items.Count; i++)
        {
            for (var j = 0; j < items[i].ToolApprovals.Count; j++)
            {
                if (prompts.TryGetValue(items[i].ToolApprovals[j], out var prompt))
                {
                    var model = models[i].ToolApprovals[j];
                    model.Title = prompt.Title;
                    model.Message = prompt.Message;
                    model.ConfirmPhrase = prompt.ConfirmPhrase;
                }
            }
        }
    }
}
