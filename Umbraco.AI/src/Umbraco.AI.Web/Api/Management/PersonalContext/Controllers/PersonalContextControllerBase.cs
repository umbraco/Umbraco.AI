using Microsoft.AspNetCore.Mvc;
using Umbraco.AI.Core.PersonalContext;
using Umbraco.AI.Web.Api.Management.Common.Controllers;
using Umbraco.AI.Web.Api.Management.Common.Routing;

namespace Umbraco.AI.Web.Api.Management.PersonalContext.Controllers;

/// <summary>
/// Base controller for personal context management API endpoints.
/// </summary>
[ApiExplorerSettings(GroupName = Constants.ManagementApi.Feature.PersonalContext.GroupName)]
[UmbracoAIVersionedManagementApiRoute(Constants.ManagementApi.Feature.PersonalContext.RouteSegment)]
public abstract class PersonalContextControllerBase : UmbracoAICoreManagementControllerBase
{
    /// <summary>
    /// Maps a personal context operation status to an appropriate action result.
    /// </summary>
    /// <param name="status">The operation status.</param>
    /// <returns>The corresponding action result.</returns>
    protected IActionResult PersonalContextOperationStatusResult(AIPersonalContextOperationStatus status) =>
        OperationStatusResult(status, problemDetailsBuilder => status switch
        {
            AIPersonalContextOperationStatus.NotSignedIn => Unauthorized(problemDetailsBuilder
                .WithTitle("Not signed in")
                .WithDetail("No backoffice user is signed in.")
                .Build()),
            AIPersonalContextOperationStatus.ContextNotAvailable => BadRequest(problemDetailsBuilder
                .WithTitle("Context not available")
                .WithDetail("A picked context doesn't exist or you can't use it.")
                .Build()),
            AIPersonalContextOperationStatus.UnknownResourceType => BadRequest(problemDetailsBuilder
                .WithTitle("Unknown resource type")
                .WithDetail("A resource uses a resource type that isn't registered.")
                .Build()),
            AIPersonalContextOperationStatus.DuplicateResourceId => BadRequest(problemDetailsBuilder
                .WithTitle("Duplicate resource ID")
                .WithDetail("A resource ID is used twice or already belongs to another user.")
                .Build()),
            AIPersonalContextOperationStatus.ResourceIdUsedByContext => BadRequest(problemDetailsBuilder
                .WithTitle("Resource ID in use")
                .WithDetail("A resource ID is already used by a resource in a site context.")
                .Build()),
            _ => StatusCode(500, problemDetailsBuilder
                .WithTitle("Unknown personal context operation status")
                .Build())
        });
}
