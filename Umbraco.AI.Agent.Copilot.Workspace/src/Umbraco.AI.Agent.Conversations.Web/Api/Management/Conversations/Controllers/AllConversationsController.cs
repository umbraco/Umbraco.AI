using Asp.Versioning;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;
using Umbraco.Cms.Api.Common.ViewModels.Pagination;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Controllers;

/// <summary>
/// Lists the acting user's conversations (paged).
/// </summary>
[ApiVersion("1.0")]
public class AllConversationsController : ConversationControllerBase
{
    private readonly IAIConversationService _conversationService;
    private readonly IUserService _userService;
    private readonly IUmbracoMapper _umbracoMapper;

    /// <summary>Initializes a new instance of the <see cref="AllConversationsController"/> class.</summary>
    [ActivatorUtilitiesConstructor]
    public AllConversationsController(
        IAIConversationService conversationService,
        IUserService userService,
        IUmbracoMapper umbracoMapper)
    {
        _conversationService = conversationService;
        _userService = userService;
        _umbracoMapper = umbracoMapper;
    }

    /// <summary>Initializes a new instance of the <see cref="AllConversationsController"/> class.</summary>
    [Obsolete("Use the constructor that takes an IUserService. Will be removed in v21.")]
    public AllConversationsController(IAIConversationService conversationService, IUmbracoMapper umbracoMapper)
        : this(conversationService, StaticServiceProvider.Instance.GetRequiredService<IUserService>(), umbracoMapper)
    {
    }

    /// <summary>Gets a paged list of the acting user's conversations.</summary>
    [NonAction]
    [Obsolete("Use GetList. Will be removed in v21.")]
    public Task<ActionResult<PagedViewModel<ConversationResponseModel>>> GetAll(
        Guid? projectId = null,
        string? search = null,
        bool includeArchived = false,
        int skip = 0,
        int take = 100,
        CancellationToken cancellationToken = default)
        => GetList(projectId, search, includeArchived, skip, take, cancellationToken: cancellationToken);

    /// <summary>
    /// Gets a paged list of the acting user's conversations and those in projects shared with them, newest
    /// activity first. Each says what the user can do with it in <c>access</c>.
    /// </summary>
    /// <param name="projectId">Optional project filter.</param>
    /// <param name="search">Optional search over title and message content.</param>
    /// <param name="includeArchived">Whether to include archived conversations.</param>
    /// <param name="skip">Number of items to skip.</param>
    /// <param name="take">Number of items to take.</param>
    /// <param name="filter">Optional filter over titles only. Every character is matched as itself.</param>
    /// <param name="startedByMe">Whether to list only conversations the acting user started, or was handed.</param>
    /// <param name="orderBy">What to sort by.</param>
    /// <param name="orderDirection">
    /// The sort direction. Left out, it is A to Z by name and newest first otherwise.
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A paged list of conversations.</returns>
    [HttpGet]
    [ActionName("GetAll")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PagedViewModel<ConversationResponseModel>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedViewModel<ConversationResponseModel>>> GetList(
        Guid? projectId = null,
        string? search = null,
        bool includeArchived = false,
        int skip = 0,
        int take = 100,
        string? filter = null,
        bool startedByMe = false,
        AIConversationOrderBy orderBy = AIConversationOrderBy.LastActivity,
        Direction? orderDirection = null,
        CancellationToken cancellationToken = default)
    {
        var query = new AIConversationListQuery
        {
            ProjectId = projectId,
            Search = search,
            IncludeArchived = includeArchived,
            Filter = filter,
            StartedByMe = startedByMe,
            OrderBy = orderBy,
            OrderDirection = orderDirection,
        };
        var (items, total) = await _conversationService.GetConversationsPagedAsync(query, skip, take, cancellationToken);

        return Ok(new PagedViewModel<ConversationResponseModel>
        {
            Total = total,
            Items = await ConversationResponseModelFactory.MapAsync(_umbracoMapper, _userService, items),
        });
    }
}
