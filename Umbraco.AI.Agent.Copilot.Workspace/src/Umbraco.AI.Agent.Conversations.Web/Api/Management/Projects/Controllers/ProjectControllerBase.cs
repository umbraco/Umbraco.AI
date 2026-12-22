using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Common.Controllers;
using Umbraco.AI.Web.Api.Management.Common.Routing;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Controllers;

/// <summary>
/// Base controller for project endpoints. Groups them under the <c>Projects</c> OpenAPI area and roots
/// them at the <c>projects</c> route segment.
/// </summary>
[ApiExplorerSettings(GroupName = ConversationsManagementApiConstants.Projects.GroupName)]
[UmbracoAIVersionedManagementApiRoute(ConversationsManagementApiConstants.Projects.RouteSegment)]
public abstract class ProjectControllerBase : ConversationsManagementControllerBase
{
    /// <summary>Returns a 404 Not Found response for a project.</summary>
    protected IActionResult ProjectNotFound() => NotFound(new ProblemDetails
    {
        Type = "Error",
        Title = "Project not found",
        Detail = "The specified project could not be found for the current user.",
        Status = StatusCodes.Status404NotFound,
    });

    /// <summary>Returns a 400 Bad Request response for a project that cannot be deleted while in use.</summary>
    protected IActionResult ProjectInUse() => BadRequest(new ProblemDetails
    {
        Type = "Error",
        Title = "Project in use",
        Detail = "The project cannot be deleted because it still contains one or more conversations. " +
                 "Move or delete its conversations first.",
        Status = StatusCodes.Status400BadRequest,
    });

    /// <summary>
    /// Returns the 400 for a delete refused because conversations are left that the handlers didn't count:
    /// ones other members started, which the caller can't move or delete.
    /// </summary>
    protected IActionResult ProjectHoldsOthersConversations() => BadRequest(new ProblemDetails
    {
        Type = "Error",
        Title = "Project in use",
        Detail = "The project cannot be deleted because it still contains conversations started by other people. " +
                 "They need to move or delete them first.",
        Status = StatusCodes.Status400BadRequest,
    });
}
