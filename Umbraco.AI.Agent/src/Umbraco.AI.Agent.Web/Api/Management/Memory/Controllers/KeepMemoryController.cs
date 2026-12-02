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
/// Keep a held memory so it loads.
/// </summary>
[ApiVersion("1.0")]
public class KeepMemoryController : MemoryControllerBase
{
    private readonly IAIMemoryService _memoryService;

    /// <summary>
    /// Initializes a new instance of the <see cref="KeepMemoryController"/> class.
    /// </summary>
    public KeepMemoryController(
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
    /// Keep a held memory so it loads.
    /// </summary>
    /// <param name="id">The memory id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    [HttpPost("{id:guid}/keep")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(MemoryResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> KeepMemory(Guid id, CancellationToken cancellationToken = default)
    {
        if (CurrentUserKey is not { } userKey)
        {
            return NotSignedIn();
        }

        var result = await _memoryService.KeepMemoryAsync(id, userKey, cancellationToken);
        return result.Success
            ? Ok(await MapMemoryAsync(result.Result!, userKey, cancellationToken))
            : MemoryOperationStatusResult(result.Status);
    }
}
