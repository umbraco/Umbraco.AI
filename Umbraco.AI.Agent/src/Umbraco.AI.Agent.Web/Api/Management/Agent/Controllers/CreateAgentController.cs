using Asp.Versioning;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Templates;
using Umbraco.AI.Agent.Web.Api.Management.Agent.Models;
using Umbraco.AI.Agent.Web.Authorization;
using Umbraco.AI.Core.Security;
using Umbraco.AI.Web.Authorization;
using Umbraco.Cms.Core.Mapping;

namespace Umbraco.AI.Agent.Web.Api.Management.Agent.Controllers;

/// <summary>
/// Controller for creating Agents.
/// </summary>
[ApiVersion("1.0")]
[Authorize(Policy = AIAgentAuthorizationPolicies.ManageAgentsAI)]
public class CreateAgentController : AgentControllerBase
{
    private readonly IAIAgentService _AIAgentService;
    private readonly IUmbracoMapper _umbracoMapper;

    /// <summary>
    /// Creates a new instance of the controller.
    /// </summary>
    public CreateAgentController(IAIAgentService AIAgentService, IUmbracoMapper umbracoMapper)
    {
        _AIAgentService = AIAgentService;
        _umbracoMapper = umbracoMapper;
    }

    /// <summary>
    /// Creates a new agent.
    /// </summary>
    /// <param name="model">The agent creation request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The created agent.</returns>
    [HttpPost]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(AgentResponseModel), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateAgent(
        [FromBody] CreateAgentRequestModel model,
        CancellationToken cancellationToken = default)
    {
        AIAgent agent = _umbracoMapper.Map<AIAgent>(model)!;

        try
        {
            AIAgent created = await _AIAgentService.SaveAgentAsync(agent, cancellationToken);

            return CreatedAtAction(
                nameof(ByIdOrAliasAgentController.GetAgentByIdOrAlias),
                "ByIdOrAliasAgent",
                new { agentIdOrAlias = created.Id },
                created.Id.ToString());
        }
        catch (AIPermissionDeniedException ex)
        {
            return Forbidden(ex.Message);
        }
        catch (AIAgentTemplateNotInstalledException ex)
        {
            return BadRequest(new ProblemDetails
            {
                Type = "Error",
                Title = "Template not installed",
                Detail = ex.Message,
                Status = StatusCodes.Status400BadRequest,
            });
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("already exists"))
        {
            return AliasAlreadyExists(model.Alias);
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("linked to a template"))
        {
            return BadRequest(new ProblemDetails
            {
                Type = "Error",
                Title = "Invalid template",
                Detail = ex.Message,
                Status = StatusCodes.Status400BadRequest,
            });
        }
    }
}
