using Asp.Versioning;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Models;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Controllers;

/// <summary>
/// Creates or updates shares of one of the acting user's own projects with other backoffice users.
/// </summary>
[ApiVersion("1.0")]
public class ShareProjectController : ProjectControllerBase
{
    private readonly IAIProjectShareService _shareService;
    private readonly IUserService _userService;
    private readonly IUmbracoMapper _umbracoMapper;

    /// <summary>Initializes a new instance of the <see cref="ShareProjectController"/> class.</summary>
    public ShareProjectController(
        IAIProjectShareService shareService,
        IUserService userService,
        IUmbracoMapper umbracoMapper)
    {
        _shareService = shareService;
        _userService = userService;
        _umbracoMapper = umbracoMapper;
    }

    /// <summary>Shares a project, and every conversation in it, with one or more recipients. A recipient who already has a share has its role changed.</summary>
    /// <returns>
    /// 200 with the active shares, 400 if the scope mode is unrecognized or <c>Snapshot</c> or a recipient isn't a
    /// backoffice user, or 404 if not found for the current user.
    /// </returns>
    [HttpPost("{id:guid}/shares")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IEnumerable<ProjectShareResponseModel>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Share(
        Guid id,
        [FromBody] ShareProjectRequestModel model,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.TryParse<AIConversationShareScopeMode>(model.ScopeMode, true, out var scopeMode) || !Enum.IsDefined(scopeMode))
        {
            return ProjectShareScopeModeInvalid(model.ScopeMode);
        }

        IReadOnlyList<AIProjectShare> shares;
        try
        {
            shares = await _shareService.ShareProjectAsync(
                id, model.RecipientUserKeys.ToList(), scopeMode, cancellationToken);
        }
        catch (AIProjectShareScopeInvalidException ex)
        {
            return ProjectShareScopeInvalid(ex);
        }
        catch (AIConversationShareRecipientUnknownException ex)
        {
            return ProjectShareRecipientUnknown(ex);
        }
        catch (InvalidOperationException)
        {
            return ProjectNotFound();
        }

        return Ok(await ProjectResponseModelFactory.MapSharesAsync(_umbracoMapper, _userService, shares));
    }
}
