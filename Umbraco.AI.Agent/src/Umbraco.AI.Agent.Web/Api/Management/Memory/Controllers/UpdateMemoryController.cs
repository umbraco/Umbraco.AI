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
    private readonly AIMemorySaveCheckCollection _saveChecks;

    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateMemoryController"/> class.
    /// </summary>
    public UpdateMemoryController(
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        IUmbracoMapper umbracoMapper,
        IUserService userService,
        AIMemorySpaceResolverCollection spaceResolvers,
        IAIMemoryService memoryService,
        AIMemorySaveCheckCollection saveChecks)
        : base(backOfficeSecurityAccessor, umbracoMapper, userService, spaceResolvers)
    {
        _memoryService = memoryService;
        _saveChecks = saveChecks;
    }

    /// <summary>
    /// Edit a memory's text or end date.
    /// </summary>
    /// <param name="id">The memory id.</param>
    /// <param name="requestModel">The new text and end date.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <remarks>
    /// The memory service runs no save checks, so the edited text goes through them here. A person typing
    /// has no outside content, so what the checks can still refuse is a secret, or what the Decision check
    /// refuses. A "held" answer is for text from outside content, so it doesn't stop a person's own edit.
    /// </remarks>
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

        var existing = await _memoryService.GetMemoryAsync(id, userKey, cancellationToken);
        if (!existing.Success)
        {
            return MemoryOperationStatusResult(existing.Status);
        }

        // No access to change it, no checks: a memory the user may only read looks the same as one that isn't there.
        if (!await CanWriteMemoryAsync(existing.Result!, userKey, cancellationToken))
        {
            return MemoryNotFound();
        }

        // Empty and over-long text are the service's to report. Only text it would accept is worth a check
        // (which can cost a model call).
        var trimmed = requestModel.Text.Trim();
        if (trimmed.Length is > 0 and <= AIMemoryLimits.MaxTextLength)
        {
            var memory = existing.Result!;
            var check = await _saveChecks.CheckSaveAsync(
                new AIMemorySaveCheckContext(
                    trimmed,
                    new AIMemorySpace(memory.SpaceType, memory.SpaceKey, memory.AgentId),
                    AIMemoryOutsideContent.None,
                    trimmed),
                cancellationToken);
            if (check.Outcome == AIMemorySaveCheckOutcome.NotSaved)
            {
                return BadRequest(new ProblemDetails
                {
                    Type = "Error",
                    Title = "Memory not saved",
                    Detail = check.Reason == AIMemoryHoldReasons.Secret
                        ? "The text looks like a secret, such as a password or key. Memories can't hold those."
                        : "The text can't be saved as a memory.",
                    Status = StatusCodes.Status400BadRequest
                });
            }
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
