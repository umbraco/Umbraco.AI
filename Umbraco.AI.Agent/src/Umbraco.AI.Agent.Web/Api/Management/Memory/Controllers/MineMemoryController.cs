using System.Text.Json;
using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Agent.Extensions;
using Umbraco.AI.Agent.Web.Api.Management.Memory.Models;
using Umbraco.AI.Core.Settings;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Web.Api.Management.Memory.Controllers;

/// <summary>
/// Controller to get the signed-in user's own memory layers and the site settings that shape them.
/// </summary>
/// <remarks>
/// Backoffice access only, not AI section access: like the disclosure settings, every signed-in user needs
/// the site states to show their own memory. The user is always the signed-in one.
/// </remarks>
[ApiVersion("1.0")]
public class MineMemoryController : MemoryControllerBase
{
    private readonly IAIMemoryService _memoryService;
    private readonly IAIAgentService _agentService;
    private readonly IAISettingsService _settingsService;

    /// <summary>
    /// Initializes a new instance of the <see cref="MineMemoryController"/> class.
    /// </summary>
    public MineMemoryController(
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        IUmbracoMapper umbracoMapper,
        IUserService userService,
        AIMemorySpaceResolverCollection spaceResolvers,
        IAIMemoryService memoryService,
        IAIAgentService agentService,
        IAISettingsService settingsService)
        : base(backOfficeSecurityAccessor, umbracoMapper, userService, spaceResolvers)
    {
        _memoryService = memoryService;
        _agentService = agentService;
        _settingsService = settingsService;
    }

    /// <summary>
    /// Get the signed-in user's own memories and the site's memory settings.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The user's "about you" memories, their memories per agent, and the site states.</returns>
    [HttpGet("mine")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(MineMemoryResponseModel), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMineMemories(CancellationToken cancellationToken = default)
    {
        if (CurrentUserKey is not { } userKey)
        {
            return NotSignedIn();
        }

        var siteEnabled = await _settingsService.GetSettingValueAsync<bool>(AIMemorySettings.EnabledKey, cancellationToken);
        var policy = await _settingsService.GetSettingValueAsync<AIPersonalMemoryPolicy>(AIMemorySettings.PersonalMemoryKey, cancellationToken);
        var aboutYouEnabled = await _memoryService.GetPersonalMemorySwitchAsync(userKey, cancellationToken);

        var aboutYou = await _memoryService.ListMemoriesAsync(new AIMemorySpace(AIMemorySpaceTypes.User, userKey), userKey, cancellationToken);

        var agents = new List<MineAgentMemoryResponseModel>();
        foreach (var agent in (await _agentService.GetAgentsAsync(cancellationToken))
                     .Where(a => a.AgentType == AIAgentType.Standard)
                     .OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase))
        {
            var listed = await _memoryService.ListMemoriesAsync(
                new AIMemorySpace(AIMemorySpaceTypes.UserAgent, userKey, agent.Id),
                userKey,
                cancellationToken);
            if (listed.Result is not { Count: > 0 } memories)
            {
                continue;
            }

            agents.Add(new MineAgentMemoryResponseModel
            {
                AgentId = agent.Id,
                AgentName = agent.Name,
                MemoryOff = agent.GetStandardConfig()?.MemoryMode is null or AIAgentMemoryMode.Off,
                Memories = await MapMemoriesAsync(memories, userKey, cancellationToken)
            });
        }

        return Ok(new MineMemoryResponseModel
        {
            AboutYou = await MapMemoriesAsync(aboutYou.Result ?? [], userKey, cancellationToken),
            Agents = agents,
            AboutYouEnabled = aboutYouEnabled,
            SiteMemoryEnabled = siteEnabled,
            PersonalMemoryPolicy = JsonNamingPolicy.CamelCase.ConvertName(policy.ToString())
        });
    }
}
