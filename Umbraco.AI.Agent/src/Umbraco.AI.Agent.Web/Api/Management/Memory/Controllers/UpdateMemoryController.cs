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
/// Controller to edit a memory's text or end date.
/// </summary>
[ApiVersion("1.0")]
public class UpdateMemoryController : MemoryControllerBase
{
    private readonly IAIMemoryService _memoryService;

    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateMemoryController"/> class.
    /// </summary>
    public UpdateMemoryController(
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
    /// Edit a memory's text or end date.
    /// </summary>
    /// <param name="id">The memory id.</param>
    /// <param name="requestModel">The new text and end date.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    [HttpPut("{id:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(MemoryResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateMemory(
        Guid id,
        UpdateMemoryRequestModel requestModel,
        CancellationToken cancellationToken = default)
    {
        if (CurrentUserKey is not { } userKey)
        {
            return NotSignedIn();
        }

        var updated = await _memoryService.UpdateMemoryAsync(id, requestModel.Text, AsUtc(requestModel.ExpiresAt), userKey, cancellationToken);
        return updated.Success
            ? Ok(await MapMemoryAsync(updated.Result!, userKey, cancellationToken))
            : MemoryOperationStatusResult(updated.Status);
    }

    // Stored dates are UTC. A date with no kind is taken to be UTC.
    private static DateTime? AsUtc(DateTime? value) => value switch
    {
        null => null,
        { Kind: DateTimeKind.Unspecified } date => DateTime.SpecifyKind(date, DateTimeKind.Utc),
        { } date => date.ToUniversalTime()
    };
}
