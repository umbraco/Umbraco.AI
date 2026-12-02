using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Security;

namespace Umbraco.AI.Core.PersonalContext;

/// <summary>
/// Default implementation of <see cref="IAIPersonalContextService"/>.
/// </summary>
internal sealed class AIPersonalContextService : IAIPersonalContextService
{
    private readonly IAIPersonalContextRepository _repository;
    private readonly IAIContextService _contextService;
    private readonly AIContextResourceTypeCollection _resourceTypes;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    public AIPersonalContextService(
        IAIPersonalContextRepository repository,
        IAIContextService contextService,
        AIContextResourceTypeCollection resourceTypes,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _repository = repository;
        _contextService = contextService;
        _resourceTypes = resourceTypes;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    /// <inheritdoc />
    public async Task<AIPersonalContext?> GetPersonalContextAsync(CancellationToken cancellationToken = default)
    {
        Guid? userKey = GetCurrentUserKey();
        if (userKey is null)
        {
            return null;
        }

        return await _repository.GetByUserKeyAsync(userKey.Value, cancellationToken)
            ?? new AIPersonalContext { UserKey = userKey.Value };
    }

    /// <inheritdoc />
    public async Task<Attempt<AIPersonalContext, AIPersonalContextOperationStatus>> SavePersonalContextAsync(
        IEnumerable<Guid> contextIds,
        IEnumerable<AIContextResource> resources,
        CancellationToken cancellationToken = default)
    {
        Guid? userKey = GetCurrentUserKey();
        if (userKey is null)
        {
            return Fail(Guid.Empty, AIPersonalContextOperationStatus.NotSignedIn);
        }

        var resourceList = resources.ToList();
        if (resourceList.Any(r => _resourceTypes.GetById(r.ResourceTypeId) is null))
        {
            return Fail(userKey.Value, AIPersonalContextOperationStatus.UnknownResourceType);
        }

        Guid[] distinctContextIds = contextIds.Distinct().ToArray();
        if (distinctContextIds.Length > 0)
        {
            // The same list the context picker shows: a context the user can't list isn't in it.
            var listable = (await _contextService.GetContextsByIdsAsync(distinctContextIds, cancellationToken))
                .Select(c => c.Id)
                .ToHashSet();

            if (distinctContextIds.Any(id => !listable.Contains(id)))
            {
                return Fail(userKey.Value, AIPersonalContextOperationStatus.ContextNotAvailable);
            }
        }

        // Only IDs the caller supplied can clash; blank ones get fresh IDs below.
        Guid[] suppliedIds = resourceList.Select(r => r.Id).Where(id => id != Guid.Empty).ToArray();
        if (suppliedIds.Distinct().Count() != suppliedIds.Length
            || (suppliedIds.Length > 0
                && await _repository.ResourceIdsOwnedByOtherUserExistAsync(userKey.Value, suppliedIds, cancellationToken)))
        {
            return Fail(userKey.Value, AIPersonalContextOperationStatus.DuplicateResourceId);
        }

        // The resolution chain lets a later resource replace an earlier one with the same ID, so a
        // personal resource carrying a site context resource's ID would silently override it.
        if (suppliedIds.Length > 0)
        {
            var contextResourceIds = (await _contextService.GetContextsAsync(cancellationToken))
                .SelectMany(c => c.Resources)
                .Select(r => r.Id)
                .ToHashSet();

            if (suppliedIds.Any(contextResourceIds.Contains))
            {
                return Fail(userKey.Value, AIPersonalContextOperationStatus.ResourceIdUsedByContext);
            }
        }

        for (var i = 0; i < resourceList.Count; i++)
        {
            AIContextResource resource = resourceList[i];
            if (resource.Id == Guid.Empty)
            {
                resource.Id = Guid.NewGuid();
            }

            resource.SortOrder = i;
        }

        AIPersonalContext saved = await _repository.SaveAsync(
            new AIPersonalContext
            {
                UserKey = userKey.Value,
                ContextIds = distinctContextIds.ToList(),
                Resources = resourceList,
            },
            cancellationToken);

        return Attempt.SucceedWithStatus(AIPersonalContextOperationStatus.Success, saved);
    }

    /// <inheritdoc />
    public Task DeletePersonalContextAsync(Guid userKey, CancellationToken cancellationToken = default)
        => _repository.DeleteByUserKeyAsync(userKey, cancellationToken);

    /// <inheritdoc />
    public Task RemoveContextFromPersonalContextsAsync(Guid contextId, CancellationToken cancellationToken = default)
        => _repository.RemoveContextIdAsync(contextId, cancellationToken);

    private static Attempt<AIPersonalContext, AIPersonalContextOperationStatus> Fail(
        Guid userKey,
        AIPersonalContextOperationStatus status)
        => Attempt.FailWithStatus(status, new AIPersonalContext { UserKey = userKey });

    private Guid? GetCurrentUserKey()
        => _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser?.Key;
}
