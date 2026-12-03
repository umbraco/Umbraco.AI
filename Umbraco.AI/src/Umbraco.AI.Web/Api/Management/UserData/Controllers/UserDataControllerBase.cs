using Microsoft.AspNetCore.Mvc;

using Umbraco.AI.Web.Api.Management.Common.Controllers;
using Umbraco.AI.Web.Api.Management.Common.Routing;

namespace Umbraco.AI.Web.Api.Management.UserData.Controllers;

/// <summary>
/// Base controller for user data management API endpoints.
/// </summary>
[ApiExplorerSettings(GroupName = Constants.ManagementApi.Feature.UserData.GroupName)]
[UmbracoAIVersionedManagementApiRoute(Constants.ManagementApi.Feature.UserData.RouteSegment)]
public abstract class UserDataControllerBase : UmbracoAICoreManagementControllerBase
{
}
