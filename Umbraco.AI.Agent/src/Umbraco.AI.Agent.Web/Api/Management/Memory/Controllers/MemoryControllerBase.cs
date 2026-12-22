using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Agent.Web.Api.Management.Common.Controllers;
using Umbraco.AI.Agent.Web.Api.Management.Memory.Models;
using Umbraco.AI.Web.Api.Management.Common.Routing;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Web.Api.Management.Memory.Controllers;

/// <summary>
/// Base controller for memory management API endpoints.
/// </summary>
/// <remarks>
/// Backoffice access only (from the base class), not AI section access: every editor owns memories.
/// Who may reach a memory is decided by the memory service through the resolver that owns its space, so
/// the signed-in user's key is always the acting user and no request carries a user id.
/// </remarks>
[ApiExplorerSettings(GroupName = Constants.ManagementApi.Feature.Memory.GroupName)]
[UmbracoAIVersionedManagementApiRoute(Constants.ManagementApi.Feature.Memory.RouteSegment)]
public abstract class MemoryControllerBase : UmbracoAIAgentManagementControllerBase
{
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly IUmbracoMapper _umbracoMapper;
    private readonly IUserService _userService;
    private readonly AIMemorySpaceResolverCollection _spaceResolvers;

    /// <summary>
    /// Initializes a new instance of the <see cref="MemoryControllerBase"/> class.
    /// </summary>
    protected MemoryControllerBase(
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        IUmbracoMapper umbracoMapper,
        IUserService userService,
        AIMemorySpaceResolverCollection spaceResolvers)
    {
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _umbracoMapper = umbracoMapper;
        _userService = userService;
        _spaceResolvers = spaceResolvers;
    }

    /// <summary>
    /// Gets the signed-in backoffice user's key, or <c>null</c> when nobody is signed in.
    /// </summary>
    protected Guid? CurrentUserKey => _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser?.Key;

    /// <summary>
    /// Returns a 401 for a request with no signed-in backoffice user.
    /// </summary>
    protected IActionResult NotSignedIn() => Unauthorized(new ProblemDetails
    {
        Type = "Error",
        Title = "Not signed in",
        Detail = "No backoffice user is signed in.",
        Status = StatusCodes.Status401Unauthorized
    });

    /// <summary>
    /// Returns a 404 for a memory or space that doesn't exist or that the user may not reach.
    /// </summary>
    protected IActionResult MemoryNotFound() => NotFound(new ProblemDetails
    {
        Type = "Error",
        Title = "Memory not found",
        Detail = "The memory or space could not be found.",
        Status = StatusCodes.Status404NotFound
    });

    /// <summary>
    /// Maps a failed memory operation status to a 404 or a 400 with the reason.
    /// </summary>
    /// <param name="status">The operation status.</param>
    /// <returns>The corresponding action result.</returns>
    protected IActionResult MemoryOperationStatusResult(AIMemoryOperationStatus status)
        => status == AIMemoryOperationStatus.NotFound
            ? MemoryNotFound()
            : OperationStatusResult(status, problemDetailsBuilder => BadRequest(problemDetailsBuilder
                .WithTitle(StatusTitle(status))
                .WithDetail(StatusDetail(status))
                .Build()));

    /// <summary>
    /// Maps memories to response models, with who saved each and whether the signed-in user may change it.
    /// </summary>
    /// <param name="memories">The memories.</param>
    /// <param name="userKey">The signed-in user.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    protected async Task<IReadOnlyList<MemoryResponseModel>> MapMemoriesAsync(
        IReadOnlyCollection<AIMemory> memories,
        Guid userKey,
        CancellationToken cancellationToken)
    {
        if (memories.Count == 0)
        {
            return [];
        }

        var creatorKeys = memories.Select(m => m.CreatedByUserKey).Distinct().ToList();
        var creators = (await _userService.GetAsync(creatorKeys)).ToDictionary(u => u.Key, u => u.Name);
        var canEditBySpace = new Dictionary<AIMemorySpace, bool>();

        var responses = new List<MemoryResponseModel>(memories.Count);
        foreach (var memory in memories)
        {
            var response = _umbracoMapper.Map<MemoryResponseModel>(memory)!;
            response.CreatedBy = creators.TryGetValue(memory.CreatedByUserKey, out var name)
                ? new MemoryCreatedByModel { Key = memory.CreatedByUserKey, Name = name ?? string.Empty }
                : null;

            var space = new AIMemorySpace(memory.SpaceType, memory.SpaceKey, memory.AgentId);
            if (!canEditBySpace.TryGetValue(space, out var canEdit))
            {
                var owner = _spaceResolvers.FindOwner(space.SpaceType);
                canEdit = owner is not null && await owner.CanWriteSpaceAsync(space, userKey, cancellationToken);
                canEditBySpace[space] = canEdit;
            }

            response.CanEdit = canEdit;
            responses.Add(response);
        }

        return responses;
    }

    /// <summary>
    /// Maps one memory to a response model.
    /// </summary>
    protected async Task<MemoryResponseModel> MapMemoryAsync(AIMemory memory, Guid userKey, CancellationToken cancellationToken)
        => (await MapMemoriesAsync([memory], userKey, cancellationToken))[0];

    private static string StatusTitle(AIMemoryOperationStatus status) => status switch
    {
        AIMemoryOperationStatus.Cancelled => "Cancelled",
        AIMemoryOperationStatus.EmptyText => "Empty text",
        AIMemoryOperationStatus.TextTooLong => "Text too long",
        AIMemoryOperationStatus.Full => "Layer full",
        AIMemoryOperationStatus.LessonInAboutYou => "Lesson can't go in about you",
        AIMemoryOperationStatus.AboutYouNotAllowed => "About you not allowed",
        AIMemoryOperationStatus.MemoryHeld => "Memory is held",
        AIMemoryOperationStatus.InvalidSpace => "Invalid space",
        AIMemoryOperationStatus.PreferenceNotSaved => "Preference not saved",
        AIMemoryOperationStatus.SecretRefused => "Memory not saved",
        AIMemoryOperationStatus.SaveRefused => "Memory not saved",
        AIMemoryOperationStatus.AgentMemoryOff => "Agent memory is off",
        _ => "Memory operation failed"
    };

    private static string StatusDetail(AIMemoryOperationStatus status) => status switch
    {
        AIMemoryOperationStatus.Cancelled => "The change was cancelled.",
        AIMemoryOperationStatus.EmptyText => "The memory text can't be empty.",
        AIMemoryOperationStatus.TextTooLong => "The memory text can be at most 300 characters.",
        AIMemoryOperationStatus.Full => "That layer already holds its maximum number of memories.",
        AIMemoryOperationStatus.LessonInAboutYou => "A lesson can't be moved into \"about you\".",
        AIMemoryOperationStatus.AboutYouNotAllowed => "\"About you\" memory is switched off for you, this agent or the site.",
        AIMemoryOperationStatus.MemoryHeld => "A held memory can't be moved. Keep it first.",
        AIMemoryOperationStatus.InvalidSpace => "The space is malformed.",
        AIMemoryOperationStatus.SecretRefused => "The text looks like a secret, such as a password or key. Memories can't hold those.",
        AIMemoryOperationStatus.SaveRefused => "The text can't be saved as a memory.",
        AIMemoryOperationStatus.AgentMemoryOff => "Memory is switched off for that agent.",
        _ => "The memory could not be changed."
    };
}
