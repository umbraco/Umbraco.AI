namespace Umbraco.AI.Agent.Core.FileStore;

/// <summary>
/// A provider's answer on whether a user may open a file in a file-store thread.
/// </summary>
public enum AIFileThreadAccess
{
    /// <summary>This provider does not recognize the thread id — it isn't one of its own.</summary>
    Unclaimed,

    /// <summary>This provider recognizes the thread id, and the user may open the file.</summary>
    Allowed,

    /// <summary>This provider recognizes the thread id, and the user may not open the file.</summary>
    Denied,
}

/// <summary>
/// Registered via <c>IUmbracoBuilder.AIFileThreadAccessProviders()</c> by anything whose file-store threads
/// are read by more, or other, people than whoever uploaded each file, such as a shared conversation.
/// </summary>
/// <remarks>
/// A thread no provider claims keeps the default rule: a file opens only for the user who uploaded it. For a
/// claimed thread the providers decide instead, and one <see cref="AIFileThreadAccess.Denied"/> wins. A request
/// with no backoffice user is refused before any provider is asked.
/// </remarks>
public interface IAIFileThreadAccessProvider
{
    /// <summary>
    /// Reports whether <paramref name="userKey"/> may open the file <paramref name="fileId"/> in
    /// <paramref name="threadId"/>, when the thread is this provider's. Both ids can come from a client.
    /// </summary>
    Task<AIFileThreadAccess> GetAccessAsync(string threadId, string fileId, Guid userKey, CancellationToken cancellationToken = default);
}
