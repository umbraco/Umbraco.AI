using Asp.Versioning;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Models;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Controllers;

/// <summary>
/// Hands one of the acting user's own projects to a collaborator.
/// </summary>
[ApiVersion("1.0")]
public class TransferProjectOwnerController : ProjectControllerBase
{
    private readonly IAIProjectShareService _shareService;
    private readonly IUserService _userService;
    private readonly IUmbracoMapper _umbracoMapper;

    /// <summary>Initializes a new instance of the <see cref="TransferProjectOwnerController"/> class.</summary>
    public TransferProjectOwnerController(
        IAIProjectShareService shareService,
        IUserService userService,
        IUmbracoMapper umbracoMapper)
    {
        _shareService = shareService;
        _userService = userService;
        _umbracoMapper = umbracoMapper;
    }

    /// <summary>Makes a collaborator the owner of one of the acting user's own projects.</summary>
    /// <returns>
    /// 200 with the project, 400 if the chosen user isn't a collaborator who can use the backoffice, or 404 if not
    /// found for the current user.
    /// </returns>
    [HttpPut("{id:guid}/owner")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ProjectResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> TransferOwner(
        Guid id,
        [FromBody] TransferProjectOwnerRequestModel model,
        CancellationToken cancellationToken = default)
    {
        AIProject project;
        try
        {
            project = await _shareService.TransferProjectOwnerAsync(id, model.UserKey, model.Leave, cancellationToken);
        }
        catch (AIProjectNewOwnerInvalidException ex)
        {
            return ProjectNewOwnerInvalid(ex);
        }
        catch (InvalidOperationException)
        {
            return ProjectNotFound();
        }

        return Ok(await ProjectResponseModelFactory.MapAsync(_umbracoMapper, _userService, project));
    }
}
