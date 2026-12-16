using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Agent.Web.Api.Management.Memory.Models;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Web.Api.Management.Memory.Controllers;

/// <summary>
/// Controller to list the memories of one shared space.
/// </summary>
[ApiVersion("1.0")]
public class SpaceMemoryController : MemoryControllerBase
{
    private readonly IAIMemoryService _memoryService;

    /// <summary>
    /// Initializes a new instance of the <see cref="SpaceMemoryController"/> class.
    /// </summary>
    public SpaceMemoryController(
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        IUmbracoMapper umbracoMapper,
        IUserService userService,
        AIMemorySpaceResolverCollection spaceResolvers,
        IAIMemoryService memoryService)
        : base(backOfficeSecurityAccessor, umbracoMapper, userService, spaceResolvers)
    {
        _memoryService = memoryService;
    }

    /// <summary>
    /// List the active and held memories of one space.
    /// </summary>
    /// <param name="spaceType">The space type.</param>
    /// <param name="spaceKey">The space key.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<MemoryResponseModel>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMemoriesBySpace(
        [FromQuery] string spaceType,
        [FromQuery] Guid spaceKey,
        CancellationToken cancellationToken = default)
    {
        if (CurrentUserKey is not { } userKey)
        {
            return NotSignedIn();
        }

        var listed = await _memoryService.ListMemoriesAsync(new AIMemorySpace(spaceType, spaceKey), userKey, cancellationToken);
        return listed.Success
            ? Ok(await MapMemoriesAsync(listed.Result!, userKey, cancellationToken))
            : MemoryOperationStatusResult(listed.Status);
    }
}
