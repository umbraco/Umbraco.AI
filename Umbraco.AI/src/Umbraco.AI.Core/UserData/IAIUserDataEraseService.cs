namespace Umbraco.AI.Core.UserData;

/// <summary>
/// Erases the AI data stored about one user, across every installed package.
/// </summary>
public interface IAIUserDataEraseService
{
    /// <summary>
    /// Erases a user's AI data by publishing <see cref="AIUserDataErasingNotification"/>. Does nothing
    /// when the user has no AI data, so it is safe to call twice.
    /// </summary>
    /// <param name="userKey">The key of the user whose AI data is erased.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task EraseUserDataAsync(Guid userKey, CancellationToken cancellationToken = default);
}
