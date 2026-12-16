namespace Umbraco.AI.Core.Media;

/// <summary>
/// Removes stored media text. Kept apart from the read-only public service so only
/// <see cref="AIMediaTextService"/> touches the repository.
/// </summary>
internal interface IAIMediaTextCleanup
{
    Task DeleteMediaTextAsync(IEnumerable<Guid> mediaKeys, CancellationToken cancellationToken = default);
}
