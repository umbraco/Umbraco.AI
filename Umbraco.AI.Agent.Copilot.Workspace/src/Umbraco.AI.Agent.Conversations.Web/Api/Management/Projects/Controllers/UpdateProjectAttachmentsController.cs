using Asp.Versioning;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Umbraco.AI.Agent.Conversations.Core;
using Umbraco.AI.Agent.Conversations.Core.Attachments;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Models;
using Umbraco.AI.Web.Api.Management.Context.Models;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Controllers;

/// <summary>
/// Replaces a project's contexts and resources, for its owner or a collaborator.
/// </summary>
[ApiVersion("1.0")]
public class UpdateProjectAttachmentsController : ProjectControllerBase
{
    private readonly IAIProjectService _projectService;
    private readonly IUserService _userService;
    private readonly IUmbracoMapper _umbracoMapper;

    /// <summary>Initializes a new instance of the <see cref="UpdateProjectAttachmentsController"/> class.</summary>
    public UpdateProjectAttachmentsController(
        IAIProjectService projectService,
        IUserService userService,
        IUmbracoMapper umbracoMapper)
    {
        _projectService = projectService;
        _userService = userService;
        _umbracoMapper = umbracoMapper;
    }

    /// <summary>Replaces the contexts and resources of a project the acting user owns or collaborates on. Nothing else changes.</summary>
    /// <returns>
    /// 200 with the project as the acting user reads it, 400 if the save was cancelled, 403 if the change removes
    /// something someone else added (and the user isn't the owner) or adds something the user can't use, or 404 if
    /// not found for the current user.
    /// </returns>
    [HttpPut("{id:guid}/attachments")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ProjectResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateAttachments(
        Guid id,
        [FromBody] ProjectAttachmentsRequestModel model,
        CancellationToken cancellationToken = default)
    {
        var resources = _umbracoMapper.MapEnumerable<ContextResourceModel, AIAttachedResource>(model.Resources);

        AIProject updated;
        try
        {
            updated = await _projectService.UpdateProjectAttachmentsAsync(
                id, model.ContextIds.ToList(), resources, cancellationToken);
        }
        catch (AIProjectSaveCancelledException ex)
        {
            return ProjectSaveCancelled(ex);
        }
        catch (AIAttachmentForbiddenException ex)
        {
            return AttachmentForbidden(ex);
        }
        catch (InvalidOperationException)
        {
            return ProjectNotFound();
        }

        return Ok(await ProjectResponseModelFactory.MapAsync(_umbracoMapper, _userService, updated));
    }
}
