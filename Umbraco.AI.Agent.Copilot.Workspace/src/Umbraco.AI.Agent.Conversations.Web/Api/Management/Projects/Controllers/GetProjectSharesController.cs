using Asp.Versioning;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Models;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Controllers;

/// <summary>
/// Lists the active recipients of a project, for its owner and collaborators.
/// </summary>
[ApiVersion("1.0")]
public class GetProjectSharesController : ProjectControllerBase
{
    private readonly IAIProjectShareService _shareService;
    private readonly IUserService _userService;
    private readonly IUmbracoMapper _umbracoMapper;

    /// <summary>Initializes a new instance of the <see cref="GetProjectSharesController"/> class.</summary>
    public GetProjectSharesController(
        IAIProjectShareService shareService,
        IUserService userService,
        IUmbracoMapper umbracoMapper)
    {
        _shareService = shareService;
        _userService = userService;
        _umbracoMapper = umbracoMapper;
    }

    /// <summary>Gets the active recipients of a project the acting user owns or collaborates on.</summary>
    /// <returns>200 with the active shares, or 404 if not found for the current user.</returns>
    [HttpGet("{id:guid}/shares")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IEnumerable<ProjectShareResponseModel>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetShares(Guid id, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<AIProjectShare> shares;
        try
        {
            shares = await _shareService.GetProjectSharesAsync(id, cancellationToken);
        }
        catch (InvalidOperationException)
        {
            return ProjectNotFound();
        }

        return Ok(await ProjectResponseModelFactory.MapSharesAsync(_umbracoMapper, _userService, shares));
    }
}
