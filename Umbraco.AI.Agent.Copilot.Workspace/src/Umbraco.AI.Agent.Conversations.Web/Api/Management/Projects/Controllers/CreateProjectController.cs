using Asp.Versioning;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Microsoft.Extensions.DependencyInjection;

using Umbraco.AI.Agent.Conversations.Core.Attachments;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Models;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Controllers;

/// <summary>
/// Creates a project.
/// </summary>
[ApiVersion("1.0")]
public class CreateProjectController : ProjectControllerBase
{
    private readonly IAIProjectService _projectService;
    private readonly IUserService _userService;
    private readonly IUmbracoMapper _umbracoMapper;

    /// <summary>Initializes a new instance of the <see cref="CreateProjectController"/> class.</summary>
    [ActivatorUtilitiesConstructor]
    public CreateProjectController(
        IAIProjectService projectService,
        IUserService userService,
        IUmbracoMapper umbracoMapper)
    {
        _projectService = projectService;
        _userService = userService;
        _umbracoMapper = umbracoMapper;
    }

    /// <summary>Initializes a new instance of the <see cref="CreateProjectController"/> class.</summary>
    [Obsolete("Use the constructor that takes an IUserService. Will be removed in v21.")]
    public CreateProjectController(IAIProjectService projectService, IUmbracoMapper umbracoMapper)
        : this(projectService, StaticServiceProvider.Instance.GetRequiredService<IUserService>(), umbracoMapper)
    {
    }

    /// <summary>Creates a project owned by the acting user.</summary>
    /// <param name="model">The project request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The created project.</returns>
    [HttpPost]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ProjectResponseModel), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Create(
        [FromBody] ProjectRequestModel model,
        CancellationToken cancellationToken = default)
    {
        var project = _umbracoMapper.Map<AIProject>(model)!;
        AIProject created;
        try
        {
            created = await _projectService.SaveProjectAsync(project, cancellationToken);
        }
        catch (AIAttachmentForbiddenException ex)
        {
            return AttachmentForbidden(ex);
        }

        return CreatedAtAction(
            nameof(ByIdProjectController.GetById),
            "ByIdProject",
            new { id = created.Id },
            await ProjectResponseModelFactory.MapAsync(_umbracoMapper, _userService, created));
    }
}
