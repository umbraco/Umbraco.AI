using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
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
    /// ones other people started, or one of the caller's own created while the delete ran.
    /// </summary>
    protected IActionResult ProjectHoldsOthersConversations() => BadRequest(new ProblemDetails
    {
        Type = "Error",
        Title = "Project in use",
        Detail = "The project cannot be deleted because it still contains conversations. These can be ones " +
                 "other people started, or one created just now. Move or delete the ones you can, and ask the " +
                 "people who started the others to do the same.",
        Status = StatusCodes.Status400BadRequest,
    });

    /// <summary>Returns a 400 Bad Request response for a save that a saving-notification handler cancelled.</summary>
    private protected IActionResult ProjectSaveCancelled(AIProjectSaveCancelledException exception)
        => Refused("Project save cancelled", exception.Reason);

    /// <summary>Returns a 400 Bad Request response for a share request naming an unrecognized scope mode.</summary>
    private protected IActionResult ProjectShareScopeModeInvalid(string scopeMode)
        => Refused(
            "Invalid scope mode",
            $"'{scopeMode}' is not a recognized project share scope mode. Use 'Live' or 'Collaborative'.");

    /// <summary>Returns a 400 Bad Request response for a share with a scope mode a project can't have.</summary>
    private protected IActionResult ProjectShareScopeInvalid(AIProjectShareScopeInvalidException exception)
        => Refused("Invalid scope mode", exception.Message);

    /// <summary>Returns a 400 Bad Request response for a share naming a user key that isn't a backoffice user.</summary>
    private protected IActionResult ProjectShareRecipientUnknown(AIConversationShareRecipientUnknownException exception)
        => Refused("Project share recipient unknown", exception.Message);

    /// <summary>Returns a 400 Bad Request response for an owner trying to leave their own project.</summary>
    private protected IActionResult ProjectOwnerCannotLeave()
        => Refused("The owner can't leave", "Hand the project over to a collaborator first, or delete it.");

    /// <summary>Returns a 400 Bad Request response for a hand-over to someone who can't be the owner.</summary>
    private protected IActionResult ProjectNewOwnerInvalid(AIProjectNewOwnerInvalidException exception)
        => Refused("New owner not valid", exception.Message);

    private BadRequestObjectResult Refused(string title, string detail) => BadRequest(new ProblemDetails
    {
        Type = "Error",
        Title = title,
        Detail = detail,
        Status = StatusCodes.Status400BadRequest,
    });
}
