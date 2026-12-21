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
/// Delete a memory.
/// </summary>
[ApiVersion("1.0")]
public class DeleteMemoryController : MemoryControllerBase
{
    private readonly IAIMemoryService _memoryService;

    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteMemoryController"/> class.
    /// </summary>
    public DeleteMemoryController(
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
    /// Delete a memory.
    /// </summary>
    /// <param name="id">The memory id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    [HttpDelete("{id:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteMemory(Guid id, CancellationToken cancellationToken = default)
    {
        if (CurrentUserKey is not { } userKey)
        {
            return NotSignedIn();
        }

        var result = await _memoryService.DeleteMemoryAsync(id, userKey, cancellationToken);
        return result.Success ? NoContent() : MemoryOperationStatusResult(result.Status);
    }
}
