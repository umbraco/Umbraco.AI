using Microsoft.EntityFrameworkCore;

using Umbraco.AI.Core.Settings;
using Umbraco.AI.Extensions;
using Umbraco.Cms.Persistence.EFCore.Scoping;

namespace Umbraco.AI.Persistence.Settings;

/// <summary>
/// EF Core implementation of the settings repository.
/// </summary>
internal sealed class EFCoreAISettingsRepository : IAISettingsRepository
{
    private readonly IEFCoreScopeProvider<UmbracoAIDbContext> _scopeProvider;

    private readonly AISettingsProviderCollection _providers;

    public EFCoreAISettingsRepository(
        IEFCoreScopeProvider<UmbracoAIDbContext> scopeProvider,
        AISettingsProviderCollection providers)
    {
        _scopeProvider = scopeProvider;
        _providers = providers;
    }

    /// <inheritdoc />
    public async Task<AISettings> GetAsync(CancellationToken cancellationToken = default)
    {
        using IEfCoreScope<UmbracoAIDbContext> scope = _scopeProvider.CreateScope();

        var entities = await scope.ExecuteWithContextAsync(async db =>
            await db.Settings.ToListAsync(cancellationToken));

        scope.Complete();
        return AISettingsFactory.BuildDomain(entities, _providers.GetDefinitions());
    }

    /// <inheritdoc />
    public async Task<AISettings> SaveAsync(
        AISettings settings,
        Guid? userId = null,
        CancellationToken cancellationToken = default)
    {
        using IEfCoreScope<UmbracoAIDbContext> scope = _scopeProvider.CreateScope();

        var updatedEntities = await scope.ExecuteWithContextAsync(async db =>
        {
            await db.BeginWriteAsync<AISettingsEntity>(cancellationToken);

            // Get existing entities
            var existingEntities = await db.Settings.ToListAsync(cancellationToken);
            var existingDict = existingEntities.ToDictionary(e => e.Key, e => e);

            // Build updated entities
            var updatedEntities = AISettingsFactory.BuildEntities(settings, existingEntities, userId, _providers.GetDefinitions()).ToList();

            foreach (var entity in updatedEntities)
            {
                if (existingDict.ContainsKey(entity.Key))
                {
                    // Entity was modified in-place by BuildEntities
                    db.Entry(entity).State = EntityState.Modified;
                }
                else
                {
                    // New entity
                    await db.Settings.AddAsync(entity, cancellationToken);
                }
            }

            await db.SaveChangesAsync(cancellationToken);

            // Return every row, not just the saved ones, so keys this save didn't touch stay in the result.
            return existingEntities.Concat(updatedEntities.Where(e => !existingDict.ContainsKey(e.Key))).ToList();
        });

        scope.Complete();
        return AISettingsFactory.BuildDomain(updatedEntities, _providers.GetDefinitions());
    }
}
