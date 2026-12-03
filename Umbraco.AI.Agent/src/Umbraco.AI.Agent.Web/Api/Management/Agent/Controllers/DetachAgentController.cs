using Asp.Versioning;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Extensions;
using Umbraco.AI.Agent.Web.Authorization;
using Umbraco.AI.Core.Security;
using Umbraco.AI.Web.Api.Common.Models;
using Umbraco.AI.Web.Authorization;

namespace Umbraco.AI.Agent.Web.Api.Management.Agent.Controllers;

/// <summary>
/// Controller for detaching agents from their template.
/// </summary>
[ApiVersion("1.0")]
[Authorize(Policy = AIAgentAuthorizationPolicies.ManageAgentsAI)]
public class DetachAgentController : AgentControllerBase
{
    private readonly IAIAgentService _agentService;

    /// <summary>
    /// Creates a new instance of the controller.
    /// </summary>
    public DetachAgentController(IAIAgentService agentService)
        => _agentService = agentService;

    /// <summary>
    /// Detaches an agent from its template, for good. The agent keeps the values it ran with as its own.
    /// </summary>
    /// <param name="agentIdOrAlias">The agent ID (GUID) or alias (string).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>OK when the agent is detached.</returns>
    [HttpPost($"{{{nameof(agentIdOrAlias)}}}/detach")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DetachAgent(
        IdOrAlias agentIdOrAlias,
        CancellationToken cancellationToken = default)
    {
        // Managed access, as for update: detaching is an edit.
        AIAgent? agent = await _agentService.GetAgentAsync(agentIdOrAlias, includeRestricted: true, cancellationToken);
        if (agent is null)
        {
            return AgentNotFound();
        }

        if (agent.TemplateId is null)
        {
            return BadRequest(new ProblemDetails
            {
                Type = "Error",
                Title = "Agent not linked to a template",
                Detail = $"Agent '{agent.Alias}' isn't linked to a template, so there is nothing to detach.",
                Status = StatusCodes.Status400BadRequest,
            });
        }

        try
        {
            await _agentService.DetachAgentFromTemplateAsync(agent.Id, cancellationToken);
        }
        catch (AIPermissionDeniedException ex)
        {
            return Forbidden(ex.Message);
        }

        return Ok();
    }
}
