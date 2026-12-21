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
/// Controller to get one memory in whatever state it is in.
/// </summary>
[ApiVersion("1.0")]
public class ByIdMemoryController : MemoryControllerBase
{
    private readonly IAIMemoryService _memoryService;

    /// <summary>
    /// Initializes a new instance of the <see cref="ByIdMemoryController"/> class.
    /// </summary>
    public ByIdMemoryController(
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
    /// Get one memory, including forgotten and replaced ones still inside their 7 days.
    /// </summary>
    /// <param name="id">The memory id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    [HttpGet("{id:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(MemoryResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMemoryById(Guid id, CancellationToken cancellationToken = default)
    {
        if (CurrentUserKey is not { } userKey)
        {
            return NotSignedIn();
        }

        var result = await _memoryService.GetMemoryAsync(id, userKey, cancellationToken);
        return result.Success
            ? Ok(await MapMemoryAsync(result.Result!, userKey, cancellationToken))
            : MemoryOperationStatusResult(result.Status);
    }
}
