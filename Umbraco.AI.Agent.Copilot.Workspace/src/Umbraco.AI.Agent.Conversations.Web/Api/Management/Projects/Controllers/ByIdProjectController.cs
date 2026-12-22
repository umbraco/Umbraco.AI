using Asp.Versioning;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Models;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Controllers;

/// <summary>
/// Gets a single project by id.
/// </summary>
[ApiVersion("1.0")]
public class ByIdProjectController : ProjectControllerBase
{
    private readonly IAIProjectService _projectService;
    private readonly IUserService _userService;
    private readonly IUmbracoMapper _umbracoMapper;

    /// <summary>Initializes a new instance of the <see cref="ByIdProjectController"/> class.</summary>
    [ActivatorUtilitiesConstructor]
    public ByIdProjectController(
        IAIProjectService projectService,
        IUserService userService,
        IUmbracoMapper umbracoMapper)
    {
        _projectService = projectService;
        _userService = userService;
        _umbracoMapper = umbracoMapper;
    }

    /// <summary>Initializes a new instance of the <see cref="ByIdProjectController"/> class.</summary>
    [Obsolete("Use the constructor that takes an IUserService. Will be removed in v21.")]
    public ByIdProjectController(IAIProjectService projectService, IUmbracoMapper umbracoMapper)
        : this(projectService, StaticServiceProvider.Instance.GetRequiredService<IUserService>(), umbracoMapper)
    {
    }

    /// <summary>Gets a project the acting user owns, or that is shared with them, by id.</summary>
    /// <param name="id">The project id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The project, or 404 if not found for the current user.</returns>
    [HttpGet("{id:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ProjectResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        var project = await _projectService.GetProjectForReaderAsync(id, cancellationToken);
        if (project is null)
        {
            return ProjectNotFound();
        }

        return Ok(await ProjectResponseModelFactory.MapAsync(_umbracoMapper, _userService, project));
    }
}
