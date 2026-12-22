using Asp.Versioning;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Security;
using Umbraco.AI.Core.Versioning;
using Umbraco.AI.Web.Api.Management.Common.Models;
using Umbraco.AI.Web.Authorization;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Mapping;

namespace Umbraco.AI.Web.Api.Management.Versioning.Controllers;

/// <summary>
/// Unified controller for entity version history operations.
/// </summary>
/// <remarks>
/// This controller provides a single endpoint for version history operations across all entity types
/// (Connection, Profile, Context, Prompt, Agent). The entity type is specified as a route parameter.
/// </remarks>
[ApiVersion("1.0")]
[Authorize(Policy = AIAuthorizationPolicies.SectionAccessAI)]
public class EntityVersionHistoryController : VersioningControllerBase
{
    private readonly IAIEntityVersionService _versionService;
    private readonly AIVersionableEntityAdapterCollection _entityTypes;
    private readonly IUmbracoMapper _umbracoMapper;
    private readonly IAuthorizationService _authorizationService;

    /// <summary>
    /// Initializes a new instance of the <see cref="EntityVersionHistoryController"/> class.
    /// </summary>
    [Obsolete("Use the constructor that accepts an IAuthorizationService so rollback can check the owning area's right. Will be removed in v20.")]
    public EntityVersionHistoryController(
        IAIEntityVersionService versionService,
        AIVersionableEntityAdapterCollection entityTypes,
        IUmbracoMapper umbracoMapper)
        : this(versionService, entityTypes, umbracoMapper, StaticServiceProvider.Instance.GetRequiredService<IAuthorizationService>())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="EntityVersionHistoryController"/> class.
    /// </summary>
    /// <remarks>
    /// Marked as the activation constructor so <c>ActivatorUtilities</c> does not find two applicable
    /// constructors while the obsolete overload is kept for compatibility.
    /// </remarks>
    [ActivatorUtilitiesConstructor]
    public EntityVersionHistoryController(
        IAIEntityVersionService versionService,
        AIVersionableEntityAdapterCollection entityTypes,
        IUmbracoMapper umbracoMapper,
        IAuthorizationService authorizationService)
    {
        _versionService = versionService;
        _entityTypes = entityTypes;
        _umbracoMapper = umbracoMapper;
        _authorizationService = authorizationService;
    }

    /// <summary>
    /// Get version history for an entity.
    /// </summary>
    /// <param name="entityType">The entity type (e.g., "connection", "profile", "context").</param>
    /// <param name="entityId">The unique identifier of the entity.</param>
    /// <param name="skip">Number of versions to skip (for pagination).</param>
    /// <param name="take">Number of versions to return (for pagination).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The version history for the entity.</returns>
    [HttpGet($"{{{nameof(entityType)}}}/{{{nameof(entityId)}}}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(EntityVersionHistoryResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetVersionHistory(
        [FromRoute] string entityType,
        [FromRoute] Guid entityId,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 10,
        CancellationToken cancellationToken = default)
    {
        // Get the entity type handler (case-insensitive)
        var handler = _entityTypes.GetByTypeName(entityType);
        if (handler is null)
        {
            return UnknownEntityType(entityType);
        }

        // Get the current entity to include as the current version
        var currentEntity = await handler.GetEntityAsync(entityId, cancellationToken);
        if (currentEntity is not IAIAuditableEntity auditable)
        {
            // Entity not found, hidden from this user, or doesn't implement IAIAuditableEntity
            return EntityNotFound(entityType, entityId);
        }

        // Create the current version entry from the live entity
        var currentVersionModel = new EntityVersionResponseModel
        {
            Id = auditable.Id,
            EntityId = entityId,
            Version = auditable is IAIVersionableEntity versionable ? versionable.Version : 1,
            DateCreated = auditable.DateModified,
            CreatedByUserId = auditable.ModifiedByUserId,
            DateAuthored = auditable.DateModified,
            AuthoredByUserId = auditable.ModifiedByUserId
        };

        // Calculate pagination parameters for historical versions
        // The current version occupies position 0, so we need to adjust skip/take for historical query
        var includeCurrentVersion = skip == 0;
        var historicalSkip = skip > 0 ? skip - 1 : 0;
        var historicalTake = includeCurrentVersion ? Math.Max(0, take - 1) : take;

        // Get historical versions with pagination from the service
        var (historicalVersions, historicalTotal) = await _versionService.GetVersionHistoryAsync(
            entityId,
            handler.EntityTypeName,
            historicalSkip,
            historicalTake,
            cancellationToken);

        var pagedVersions = new List<EntityVersionResponseModel>();

        // Add current version first if it's in the requested page
        if (includeCurrentVersion)
        {
            pagedVersions.Add(currentVersionModel);
        }

        // Add historical versions
        pagedVersions.AddRange(historicalVersions.Select(v => _umbracoMapper.Map<EntityVersionResponseModel>(v)!));

        // Total includes current version + all historical versions
        var totalVersions = historicalTotal + 1;

        return Ok(new EntityVersionHistoryResponseModel
        {
            CurrentVersion = currentVersionModel.Version,
            TotalVersions = totalVersions,
            Versions = pagedVersions
        });
    }

    /// <summary>
    /// Get a specific version snapshot for an entity.
    /// </summary>
    /// <param name="entityType">The entity type (e.g., "connection", "profile", "context").</param>
    /// <param name="entityId">The unique identifier of the entity.</param>
    /// <param name="entityVersion">The version number to retrieve.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The version record.</returns>
    [HttpGet($"{{{nameof(entityType)}}}/{{{nameof(entityId)}}}/{{{nameof(entityVersion)}}}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(EntityVersionResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetVersion(
        [FromRoute] string entityType,
        [FromRoute] Guid entityId,
        [FromRoute] int entityVersion,
        CancellationToken cancellationToken = default)
    {
        // Get the entity type handler (case-insensitive)
        var handler = _entityTypes.GetByTypeName(entityType);
        if (handler is null)
        {
            return UnknownEntityType(entityType);
        }

        if (!await EntityIsVisibleAsync(handler, entityId, cancellationToken))
        {
            return EntityNotFound(entityType, entityId);
        }

        var normalizedType = handler.EntityTypeName;
        var versionRecord = await _versionService.GetVersionAsync(entityId, normalizedType, entityVersion, cancellationToken);
        if (versionRecord is null)
        {
            return VersionNotFound(entityVersion);
        }

        return Ok(_umbracoMapper.Map<EntityVersionResponseModel>(versionRecord));
    }

    /// <summary>
    /// Compare two versions of an entity.
    /// </summary>
    /// <param name="entityType">The entity type (e.g., "connection", "profile", "context").</param>
    /// <param name="entityId">The unique identifier of the entity.</param>
    /// <param name="fromEntityVersion">The source version to compare from.</param>
    /// <param name="toEntityVersion">The target version to compare to.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The differences between the two versions.</returns>
    [HttpGet($"{{{nameof(entityType)}}}/{{{nameof(entityId)}}}/{{{nameof(fromEntityVersion)}}}/compare/{{{nameof(toEntityVersion)}}}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(EntityVersionComparisonResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CompareVersions(
        [FromRoute] string entityType,
        [FromRoute] Guid entityId,
        [FromRoute] int fromEntityVersion,
        [FromRoute] int toEntityVersion,
        CancellationToken cancellationToken = default)
    {
        // Get the entity type handler (case-insensitive)
        var handler = _entityTypes.GetByTypeName(entityType);
        if (handler is null)
        {
            return UnknownEntityType(entityType);
        }

        if (!await EntityIsVisibleAsync(handler, entityId, cancellationToken))
        {
            return EntityNotFound(entityType, entityId);
        }

        var normalizedType = handler.EntityTypeName;
        var comparison = await _versionService.CompareVersionsAsync(entityId, normalizedType, fromEntityVersion, toEntityVersion, cancellationToken);
        if (comparison is null)
        {
            return NotFound(CreateProblemDetails(
                "Version not found",
                $"One or both versions ({fromEntityVersion}, {toEntityVersion}) were not found for this entity."));
        }

        return Ok(new EntityVersionComparisonResponseModel
        {
            FromVersion = comparison.FromVersion,
            ToVersion = comparison.ToVersion,
            Changes = comparison.Changes.Select(c => new ValueChangeModel
            {
                Path = c.Path,
                OldValue = c.OldValue,
                NewValue = c.NewValue
            }).ToList()
        });
    }

    /// <summary>
    /// Gets the list of supported entity types.
    /// </summary>
    /// <returns>The list of supported entity type names.</returns>
    [HttpGet("supported-types")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IEnumerable<string>), StatusCodes.Status200OK)]
    public IActionResult GetSupportedEntityTypes()
    {
        return Ok(_entityTypes.GetSupportedEntityTypes());
    }

    /// <summary>
    /// Rollback an entity to a previous version.
    /// </summary>
    /// <param name="entityType">The entity type (e.g., "connection", "profile", "context").</param>
    /// <param name="entityId">The unique identifier of the entity.</param>
    /// <param name="entityVersion">The version number to rollback to.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>No content on success.</returns>
    [HttpPost($"{{{nameof(entityType)}}}/{{{nameof(entityId)}}}/{{{nameof(entityVersion)}}}/rollback")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    // No explicit 403: the CMS adds it itself because this controller injects IAuthorizationService.
    public async Task<IActionResult> RollbackToVersion(
        [FromRoute] string entityType,
        [FromRoute] Guid entityId,
        [FromRoute] int entityVersion,
        CancellationToken cancellationToken = default)
    {
        // Get the entity type handler (case-insensitive)
        var handler = _entityTypes.GetByTypeName(entityType);
        if (handler is null)
        {
            return UnknownEntityType(entityType);
        }

        // Rollback is a write, so it needs the right the adapter declares for its entity type: the AI
        // section plus that right, the same requirements the named policies on the other write endpoints
        // use. An adapter that declares none is refused rather than left open.
        var verb = handler.RollbackPermission;
        if (verb is null || !(await _authorizationService.AuthorizeAsync(
                User,
                null,
                [new AISectionRequirement(), new AIPermissionRequirement(verb)])).Succeeded)
        {
            return Forbidden($"You do not have permission to roll back a {handler.EntityTypeName}.");
        }

        if (!await EntityIsVisibleAsync(handler, entityId, cancellationToken))
        {
            return EntityNotFound(entityType, entityId);
        }

        var versionRecord = await _versionService.GetVersionAsync(entityId, handler.EntityTypeName, entityVersion, cancellationToken);
        if (versionRecord is null)
        {
            return VersionNotFound(entityVersion);
        }

        try
        {
            await handler.RollbackAsync(entityId, entityVersion, cancellationToken);
            return NoContent();
        }
        catch (AIPermissionDeniedException ex)
        {
            return Forbidden(ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            // A missing entity or version is answered with 404 above, so this is the service refusing the rollback.
            return BadRequest(CreateProblemDetails("Rollback refused", ex.Message));
        }
    }

    private ObjectResult Forbidden(string detail)
        => StatusCode(StatusCodes.Status403Forbidden, CreateProblemDetails("Forbidden", detail));

    // The adapter's GetEntityAsync is the visibility rule: it returns null for an entity the current user
    // may not see, so a hidden entity reads as missing for the history, a snapshot and a comparison alike.
    private static async Task<bool> EntityIsVisibleAsync(
        IAIVersionableEntityAdapter handler,
        Guid entityId,
        CancellationToken cancellationToken)
        => await handler.GetEntityAsync(entityId, cancellationToken) is not null;

    private NotFoundObjectResult EntityNotFound(string entityType, Guid entityId)
        => NotFound(CreateProblemDetails(
            "Entity not found",
            $"The {entityType} with ID {entityId} was not found."));
}
