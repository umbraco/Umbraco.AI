using Microsoft.EntityFrameworkCore;

using Umbraco.AI.Core.Media;
using Umbraco.AI.Extensions;
using Umbraco.Cms.Persistence.EFCore.Scoping;

namespace Umbraco.AI.Persistence.MediaText;

/// <summary>
/// EF Core implementation of the media text repository.
/// </summary>
internal sealed class EFCoreAIMediaTextRepository : IAIMediaTextRepository
{
    private readonly IEFCoreScopeProvider<UmbracoAIDbContext> _scopeProvider;

    public EFCoreAIMediaTextRepository(IEFCoreScopeProvider<UmbracoAIDbContext> scopeProvider)
        => _scopeProvider = scopeProvider;

    /// <inheritdoc />
    public async Task<AIMediaText?> GetByMediaKeyAsync(Guid mediaKey, CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIDbContext> scope = _scopeProvider.CreateScope();

        AIMediaTextEntity? entity = await scope.ExecuteWithContextAsync(async db =>
            await db.MediaTexts
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.MediaKey == mediaKey, cancellationToken));

        scope.Complete();
        return entity is null ? null : ToDomain(entity);
    }

    /// <inheritdoc />
    public async Task UpsertAsync(AIMediaText row, CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIDbContext> scope = _scopeProvider.CreateScope();

        await scope.ExecuteWithContextAsync<object?>(async db =>
        {
            await db.BeginWriteAsync<AIMediaTextEntity>(cancellationToken);

            AIMediaTextEntity? existing = await db.MediaTexts
                .FirstOrDefaultAsync(e => e.MediaKey == row.MediaKey, cancellationToken);

            if (existing is not null)
            {
                Apply(existing, row);
                await db.SaveChangesAsync(cancellationToken);
                return null;
            }

            existing = new AIMediaTextEntity { MediaKey = row.MediaKey };
            Apply(existing, row);
            db.MediaTexts.Add(existing);

            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex)
            {
                // A concurrent writer inserted the row first. Last write wins: drop the failed insert,
                // reload the row they wrote and overwrite it. If there is still no row, the failure was something else.
                db.ChangeTracker.Clear();
                AIMediaTextEntity winner = await db.MediaTexts
                    .FirstOrDefaultAsync(e => e.MediaKey == row.MediaKey, cancellationToken)
                    ?? throw new InvalidOperationException($"Could not store the media text for {row.MediaKey}.", ex);

                Apply(winner, row);
                await db.SaveChangesAsync(cancellationToken);
            }

            return null;
        });

        scope.Complete();
    }

    /// <inheritdoc />
    public async Task DeleteByMediaKeysAsync(IEnumerable<Guid> mediaKeys, CancellationToken cancellationToken = default)
    {
        Guid[] keys = mediaKeys.ToArray();
        if (keys.Length == 0)
        {
            return;
        }

        using IEFCoreScope<UmbracoAIDbContext> scope = _scopeProvider.CreateScope();

        await scope.ExecuteWithContextAsync<object?>(async db =>
        {
            await db.BeginWriteAsync<AIMediaTextEntity>(cancellationToken);

            List<AIMediaTextEntity> rows = await db.MediaTexts
                .Where(e => keys.Contains(e.MediaKey))
                .ToListAsync(cancellationToken);

            if (rows.Count > 0)
            {
                db.MediaTexts.RemoveRange(rows);
                await db.SaveChangesAsync(cancellationToken);
            }

            return null;
        });

        scope.Complete();
    }

    private static void Apply(AIMediaTextEntity entity, AIMediaText row)
    {
        entity.SourcePath = row.SourcePath ?? string.Empty;
        entity.SourceBytes = row.SourceBytes;
        entity.MediaType = row.MediaType ?? string.Empty;
        entity.Status = (int)row.Status;
        entity.Text = row.Text;
        entity.CharacterCount = row.CharacterCount;
        entity.PageCount = row.PageCount;
        entity.ExtractorVersion = row.ExtractorVersion;
        entity.ExtractedUtc = row.ExtractedUtc == default ? DateTime.UtcNow : row.ExtractedUtc;
    }

    private static AIMediaText ToDomain(AIMediaTextEntity entity) => new()
    {
        MediaKey = entity.MediaKey,
        Status = (AIMediaTextStatus)entity.Status,
        Text = entity.Text,
        CharacterCount = entity.CharacterCount,
        MediaType = entity.MediaType,
        PageCount = entity.PageCount,
        SourcePath = entity.SourcePath,
        SourceBytes = entity.SourceBytes,
        ExtractorVersion = entity.ExtractorVersion,
        ExtractedUtc = DateTime.SpecifyKind(entity.ExtractedUtc, DateTimeKind.Utc),
    };
}
