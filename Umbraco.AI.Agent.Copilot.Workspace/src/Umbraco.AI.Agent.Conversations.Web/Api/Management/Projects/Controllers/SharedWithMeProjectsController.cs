using Asp.Versioning;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Models;
using Umbraco.Cms.Api.Common.ViewModels.Pagination;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Controllers;

/// <summary>
/// Lists the projects shared with the acting user.
/// </summary>
[ApiVersion("1.0")]
public class SharedWithMeProjectsController : ProjectControllerBase
{
    private readonly IAIProjectShareService _shareService;
    private readonly IUserService _userService;
    private readonly IUmbracoMapper _umbracoMapper;

    /// <summary>Initializes a new instance of the <see cref="SharedWithMeProjectsController"/> class.</summary>
    public SharedWithMeProjectsController(
        IAIProjectShareService shareService,
        IUserService userService,
        IUmbracoMapper umbracoMapper)
    {
        _shareService = shareService;
        _userService = userService;
        _umbracoMapper = umbracoMapper;
    }

    /// <summary>Gets a paged list of the projects shared with the acting user, newest share first.</summary>
    /// <param name="skip">Number of items to skip.</param>
    /// <param name="take">Number of items to take.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A paged list of shared project summaries.</returns>
    [HttpGet("shared-with-me")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PagedViewModel<SharedProjectResponseModel>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedViewModel<SharedProjectResponseModel>>> GetSharedWithMe(
        int skip = 0,
        int take = 100,
        CancellationToken cancellationToken = default)
    {
        var (items, total) = await _shareService.GetSharedProjectsPagedAsync(skip, take, cancellationToken);

        return Ok(new PagedViewModel<SharedProjectResponseModel>
        {
            Total = total,
            Items = await ProjectResponseModelFactory.MapSummariesAsync(_umbracoMapper, _userService, items),
        });
    }
}
