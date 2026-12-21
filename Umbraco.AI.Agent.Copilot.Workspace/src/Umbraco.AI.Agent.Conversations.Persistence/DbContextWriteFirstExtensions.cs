using Microsoft.EntityFrameworkCore;

namespace Umbraco.AI.Agent.Conversations.Extensions;

/// <summary>
/// Extension methods that make a repository write scope safe on SQLite.
/// </summary>
internal static class DbContextWriteFirstExtensions
{
    /// <summary>
    /// Starts a write scope with a write, on SQLite only. Call it as the first statement of any scope that
    /// reads before it saves, updates or deletes.
    /// </summary>
    /// <remarks>
    /// The CMS opens SQLite transactions deferred, and EF Core scopes that share the Umbraco connection use
    /// that transaction. A deferred transaction that reads first takes a WAL snapshot. If another connection
    /// commits before this one writes, SQLite refuses to make it a writer (SQLITE_BUSY_SNAPSHOT, extended code
    /// 517) and the write retries until the command timeout, then fails with "database is locked". A write as
    /// the first statement takes the write lock instead, and waits for other writers normally. This runs a
    /// delete that matches no rows, so it takes the lock without changing data. It does nothing on other
    /// providers.
    /// </remarks>
    /// <typeparam name="TEntity">Any entity of the context; the delete matches no rows of it.</typeparam>
    /// <param name="db">The context of the scope.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    internal static async Task BeginWriteAsync<TEntity>(this DbContext db, CancellationToken cancellationToken)
        where TEntity : class
    {
        if (!db.Database.IsSqlite())
        {
            return;
        }

        await db.Set<TEntity>().Where(e => false).ExecuteDeleteAsync(cancellationToken);
    }
}
