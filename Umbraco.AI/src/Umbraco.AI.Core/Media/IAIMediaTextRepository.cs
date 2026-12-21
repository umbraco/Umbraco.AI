namespace Umbraco.AI.Core.Media;

internal interface IAIMediaTextRepository
{
    Task<AIMediaText?> GetByMediaKeyAsync(Guid mediaKey, CancellationToken cancellationToken = default);

    Task UpsertAsync(AIMediaText row, CancellationToken cancellationToken = default);

    Task DeleteByMediaKeysAsync(IEnumerable<Guid> mediaKeys, CancellationToken cancellationToken = default);
}
