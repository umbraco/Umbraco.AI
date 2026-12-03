using Asp.Versioning;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Umbraco.AI.Agent.Core.Templates;
using Umbraco.AI.Agent.Web.Api.Management.Agent.Models;

namespace Umbraco.AI.Agent.Web.Api.Management.Agent.Controllers;

/// <summary>
/// Controller for retrieving the installed agent templates.
/// </summary>
[ApiVersion("1.0")]
public class AllAgentTemplateController : AgentControllerBase
{
    private readonly AIAgentTemplateCollection _templateCollection;
    private readonly IAIAgentTemplateValidator _templateValidator;

    /// <summary>
    /// Creates a new instance of the controller.
    /// </summary>
    public AllAgentTemplateController(
        AIAgentTemplateCollection templateCollection,
        IAIAgentTemplateValidator templateValidator)
    {
        _templateCollection = templateCollection;
        _templateValidator = templateValidator;
    }

    /// <summary>
    /// Gets all installed agent templates, with any problems found in each.
    /// </summary>
    /// <returns>The installed templates.</returns>
    [HttpGet("templates")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IEnumerable<AgentTemplateItemResponseModel>), StatusCodes.Status200OK)]
    public IActionResult GetAgentTemplates()
    {
        var models = _templateCollection.Select(t => new AgentTemplateItemResponseModel
        {
            Id = t.Id,
            Name = t.Name,
            Description = t.Description,
            Icon = t.Icon,
            DefaultSurfaceIds = t.DefaultSurfaceIds,
            Warnings = _templateValidator.GetWarnings(t),
        });

        return Ok(models);
    }
}
