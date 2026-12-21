using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Agent.Extensions;
using Umbraco.AI.Agent.Web.Api.Management.Memory.Models;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Web.Api.Management.Memory.Controllers;

/// <summary>
/// Controller to move a memory to another layer.
/// </summary>
[ApiVersion("1.0")]
public class MoveMemoryController : MemoryControllerBase
{
    private readonly IAIMemoryService _memoryService;
    private readonly IAIAgentService _agentService;

    /// <summary>
    /// Initializes a new instance of the <see cref="MoveMemoryController"/> class.
    /// </summary>
    public MoveMemoryController(
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        IUmbracoMapper umbracoMapper,
        IUserService userService,
        AIMemorySpaceResolverCollection spaceResolvers,
        IAIMemoryService memoryService,
        IAIAgentService agentService)
        : base(backOfficeSecurityAccessor, umbracoMapper, userService, spaceResolvers)
    {
        _memoryService = memoryService;
        _agentService = agentService;
    }

    /// <summary>
    /// Move a memory to another layer, following the rules of a save.
    /// </summary>
    /// <param name="id">The memory id.</param>
    /// <param name="requestModel">The target layer.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <remarks>
    /// "About you" needs an agent whose mode allows it, so the mode comes from the request's agent, or the
    /// memory's own agent. A move into "about you" with neither is a 400.
    /// </remarks>
    [HttpPost("{id:guid}/move")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(MemoryResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MoveMemory(
        Guid id,
        MoveMemoryRequestModel requestModel,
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

        // Only an agent's mode can allow "about you", so a move into it needs an agent to ask. The mode
        // means nothing for any other target, so a move out of a project into a space needs no agent.
        var modeAgentId = requestModel.AgentId ?? existing.Result!.AgentId;
        var agentMode = AIAgentMemoryMode.Work;
        if (modeAgentId is { } agentId)
        {
            var agent = await _agentService.GetAgentAsync(agentId, includeRestricted: true, cancellationToken);
            if (agent is null)
            {
                return MemoryNotFound();
            }

            agentMode = agent.GetStandardConfig()?.MemoryMode ?? AIAgentMemoryMode.Off;
        }
        else if (requestModel.SpaceType == AIMemorySpaceTypes.User)
        {
            return BadRequest(new ProblemDetails
            {
                Type = "Error",
                Title = "Agent required",
                Detail = "Moving a memory into \"about you\" needs an agent: pass agentId, or move a memory that belongs to one.",
                Status = StatusCodes.Status400BadRequest
            });
        }

        var target = new AIMemorySpace(
            requestModel.SpaceType,
            requestModel.SpaceKey,
            requestModel.SpaceType == AIMemorySpaceTypes.UserAgent ? requestModel.AgentId : null);

        var moved = await _memoryService.MoveMemoryAsync(id, target, agentMode, userKey, cancellationToken);
        return moved.Success
            ? Ok(await MapMemoryAsync(moved.Result!, userKey, cancellationToken))
            : MemoryOperationStatusResult(moved.Status);
    }
}
