using Microsoft.EntityFrameworkCore;
using Umbraco.AI.Core.PersonalContext;
using Umbraco.Cms.Persistence.EFCore.Scoping;

namespace Umbraco.AI.Persistence.PersonalContext;

/// <summary>
/// EF Core implementation of the personal context repository.
/// </summary>
internal sealed class EFCoreAIPersonalContextRepository : IAIPersonalContextRepository
{
    private readonly IEFCoreScopeProvider<UmbracoAIDbContext> _scopeProvider;
    private readonly AIPersonalContextFactory _factory;

    public EFCoreAIPersonalContextRepository(
        IEFCoreScopeProvider<UmbracoAIDbContext> scopeProvider,
        AIPersonalContextFactory factory)
    {
        _scopeProvider = scopeProvider;
        _factory = factory;
    }

    /// <inheritdoc />
    public async Task<AIPersonalContext?> GetByUserKeyAsync(Guid userKey, CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIDbContext> scope = _scopeProvider.CreateScope();

        AIPersonalContextEntity? entity = await scope.ExecuteWithContextAsync(async db =>
            await db.PersonalContexts
                .AsNoTracking()
                .Include(p => p.Resources)
                .FirstOrDefaultAsync(p => p.UserKey == userKey, cancellationToken));

        scope.Complete();
        return entity is null ? null : _factory.BuildDomain(entity);
    }

    /// <inheritdoc />
    public async Task<bool> ResourceIdsOwnedByOtherUserExistAsync(Guid userKey, IReadOnlyCollection<Guid> resourceIds, CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIDbContext> scope = _scopeProvider.CreateScope();

        bool exists = await scope.ExecuteWithContextAsync(async db =>
            await db.PersonalContextResources
                .AsNoTracking()
                .AnyAsync(r => r.UserKey != userKey && resourceIds.Contains(r.Id), cancellationToken));

        scope.Complete();
        return exists;
    }

    /// <inheritdoc />
    public async Task<AIPersonalContext> SaveAsync(AIPersonalContext personalContext, CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIDbContext> scope = _scopeProvider.CreateScope();

        AIPersonalContext saved = await scope.ExecuteWithContextAsync(async db =>
        {
            AIPersonalContextEntity? existing = await db.PersonalContexts
                .Include(p => p.Resources)
                .FirstOrDefaultAsync(p => p.UserKey == personalContext.UserKey, cancellationToken);

            personalContext.DateModified = DateTime.UtcNow;

            if (existing is null)
            {
                db.PersonalContexts.Add(_factory.BuildEntity(personalContext));
            }
            else
            {
                _factory.UpdateEntity(existing, personalContext);

                var incomingIds = personalContext.Resources.Select(r => r.Id).ToHashSet();
                foreach (AIPersonalContextResourceEntity removed in existing.Resources.Where(r => !incomingIds.Contains(r.Id)).ToList())
                {
                    db.PersonalContextResources.Remove(removed);
                }

                foreach (var resource in personalContext.Resources)
                {
                    AIPersonalContextResourceEntity? current = existing.Resources.FirstOrDefault(r => r.Id == resource.Id);
                    if (current is null)
                    {
                        db.PersonalContextResources.Add(_factory.BuildResourceEntity(resource, personalContext.UserKey));
                    }
                    else
                    {
                        _factory.UpdateResourceEntity(current, resource);
                    }
                }
            }

            await db.SaveChangesAsync(cancellationToken);
            return personalContext;
        });

        scope.Complete();
        return saved;
    }
}
