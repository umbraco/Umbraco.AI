using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Scoping;

namespace Umbraco.AI.Agent.Conversations.Extensions;

internal static class EventAggregatorExtensions
{
    /// <summary>
    /// Publishes a notification about a change a repository has already made. It takes no cancellation token:
    /// a client that disconnects must not stop others being told, and a cancelled token skips async handlers.
    /// </summary>
    /// <remarks>
    /// The repository has committed by the time it returns, unless the caller has a scope of its own open.
    /// Then the notification waits for that scope, and is dropped if it rolls back. One limit: when the
    /// caller's outermost scope is an EF Core scope, the CMS runs this just before the transaction commits.
    /// </remarks>
    internal static async Task PublishAfterCommitAsync<TNotification>(
        this IEventAggregator eventAggregator,
        ICoreScopeProvider scopeProvider,
        TNotification notification)
        where TNotification : INotification
    {
        if (scopeProvider.Context is { } scopeContext)
        {
            scopeContext.Enlist(Guid.NewGuid().ToString(), completed =>
            {
                if (completed)
                {
                    eventAggregator.Publish(notification);
                }
            });
            return;
        }

        await eventAggregator.PublishAsync(notification, CancellationToken.None);
    }
}
