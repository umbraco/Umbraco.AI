using System.Data.Common;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

using Umbraco.AI.Agent.Conversations.Persistence;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Persistence.EFCore.Scoping;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Integration.Fixtures;

/// <summary>
/// A real temporary SQLite file in WAL mode, migrated with the Conversations SQLite migrations, for testing
/// that repository write scopes survive another connection committing mid-scope.
/// </summary>
/// <remarks>
/// <see cref="CreateScopeProvider"/> hands out scopes that behave like the CMS on SQLite: a deferred
/// transaction on the context's connection. Call <see cref="ArmInterference"/> before the code under test:
/// after the next scope's first command, a second connection tries to commit a write. A scope that began
/// with a read has a stale snapshot by then, so its later write fails with SQLITE_BUSY_SNAPSHOT (517) once
/// the short command timeout passes. A scope that began with a write holds the write lock, so the second
/// connection waits until the scope commits.
/// </remarks>
internal sealed class SqliteWalConversationDatabase : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"umbraco-ai-conversations-wal-{Guid.NewGuid():N}.db");
    private readonly string _connectionString;
    private readonly InterferenceInterceptor _interceptor;

    /// <summary>
    /// Creates the database file, switches it to WAL and runs the SQLite migrations.
    /// </summary>
    public SqliteWalConversationDatabase()
    {
        // A short timeout makes the failure fast: the busy-snapshot retry runs until this passes.
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _path,
            DefaultTimeout = 3,
            Pooling = false,
        }.ToString();

        using (var connection = new SqliteConnection(_connectionString))
        {
            connection.Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "PRAGMA journal_mode=WAL;";
            string? mode = command.ExecuteScalar() as string;
            if (!string.Equals(mode, "wal", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Could not switch the test database to WAL (got '{mode}').");
            }
        }

        _interceptor = new InterferenceInterceptor(_connectionString);

        using UmbracoAIConversationsDbContext context = CreateContext();
        context.Database.Migrate();
    }

    /// <summary>
    /// Creates a plain context (no deferred transaction, no interference) for seeding and assertions.
    /// </summary>
    public UmbracoAIConversationsDbContext CreateContext() => new(BuildOptions(interceptor: null));

    /// <summary>
    /// Creates a scope provider whose scopes open a deferred transaction, like the CMS does on SQLite.
    /// </summary>
    public IEFCoreScopeProvider<UmbracoAIConversationsDbContext> CreateScopeProvider()
        => new DeferredTransactionScopeProvider(() => new UmbracoAIConversationsDbContext(BuildOptions(_interceptor)));

    /// <summary>
    /// Makes the next scope's first command be followed by a write from a second connection.
    /// </summary>
    public void ArmInterference() => _interceptor.Arm();

    /// <summary>
    /// Waits for the interfering write and rethrows if it failed. Returns false if it never ran.
    /// </summary>
    public async Task<bool> WaitForInterferenceAsync()
    {
        Task? task = _interceptor.Interference;
        if (task is null)
        {
            return false;
        }

        await task;
        return true;
    }

    /// <summary>
    /// Deletes the database file.
    /// </summary>
    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (string file in new[] { _path, _path + "-wal", _path + "-shm" })
        {
            try
            {
                File.Delete(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A temp file that stays behind is harmless.
            }
        }
    }

    private DbContextOptions<UmbracoAIConversationsDbContext> BuildOptions(IInterceptor? interceptor)
    {
        var builder = new DbContextOptionsBuilder<UmbracoAIConversationsDbContext>()
            .UseSqlite(_connectionString, x =>
            {
                x.MigrationsAssembly("Umbraco.AI.Agent.Conversations.Persistence.Sqlite");
                x.MigrationsHistoryTable(UmbracoAIConversationsDbContext.MigrationsHistoryTableName);
            });

        if (interceptor is not null)
        {
            builder.AddInterceptors(interceptor);
        }

        return builder.Options;
    }

    private sealed class InterferenceInterceptor : DbCommandInterceptor
    {
        private static readonly TimeSpan SettleCap = TimeSpan.FromSeconds(2);
        private static readonly TimeSpan WriteCap = TimeSpan.FromSeconds(10);

        private readonly string _connectionString;
        private int _armed;

        public InterferenceInterceptor(string connectionString) => _connectionString = connectionString;

        public Task? Interference { get; private set; }

        public void Arm()
        {
            Interference = null;
            Interlocked.Exchange(ref _armed, 1);
        }

        public override DbDataReader ReaderExecuted(DbCommand command, CommandExecutedEventData eventData, DbDataReader result)
        {
            Fire(command);
            return result;
        }

        public override ValueTask<DbDataReader> ReaderExecutedAsync(
            DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
        {
            Fire(command);
            return ValueTask.FromResult(result);
        }

        public override int NonQueryExecuted(DbCommand command, CommandExecutedEventData eventData, int result)
        {
            Fire(command);
            return result;
        }

        public override ValueTask<int> NonQueryExecutedAsync(
            DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            Fire(command);
            return ValueTask.FromResult(result);
        }

        public override object? ScalarExecuted(DbCommand command, CommandExecutedEventData eventData, object? result)
        {
            Fire(command);
            return result;
        }

        public override ValueTask<object?> ScalarExecutedAsync(
            DbCommand command, CommandExecutedEventData eventData, object? result, CancellationToken cancellationToken = default)
        {
            Fire(command);
            return ValueTask.FromResult(result);
        }

        private void Fire(DbCommand command)
        {
            if (command.CommandText.StartsWith("PRAGMA", StringComparison.OrdinalIgnoreCase)
                || Interlocked.CompareExchange(ref _armed, 0, 1) != 1)
            {
                return;
            }

            // The write runs on its own thread with a one second command timeout (0 would wait forever), so
            // it can tell a lock held by the scope (busy) from a commit that went through. Waiting for it to
            // finish here would deadlock when the scope holds the write lock, so wait only until it has
            // committed or been seen blocked. A commit that lands first is what leaves a read-first scope
            // with a stale snapshot.
            var settled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            string connectionString = new SqliteConnectionStringBuilder(_connectionString) { DefaultTimeout = 1 }.ToString();
            Interference = Task.Run(() =>
            {
                using var connection = new SqliteConnection(connectionString);
                connection.Open();
                string sql = $"CREATE TABLE interference_{Guid.NewGuid():N} (id INTEGER);";
                DateTime giveUp = DateTime.UtcNow + WriteCap;
                while (true)
                {
                    try
                    {
                        using SqliteCommand write = connection.CreateCommand();
                        write.CommandText = sql;
                        write.ExecuteNonQuery();
                        settled.TrySetResult();
                        return;
                    }
                    catch (SqliteException ex) when (ex.SqliteErrorCode == 5 && DateTime.UtcNow < giveUp)
                    {
                        settled.TrySetResult();
                    }
                }
            });
            settled.Task.Wait(SettleCap);
        }
    }

    private sealed class DeferredTransactionScopeProvider : IEFCoreScopeProvider<UmbracoAIConversationsDbContext>
    {
        private readonly Func<UmbracoAIConversationsDbContext> _contextFactory;

        public DeferredTransactionScopeProvider(Func<UmbracoAIConversationsDbContext> contextFactory) => _contextFactory = contextFactory;

        public IEfCoreScope<UmbracoAIConversationsDbContext> CreateScope(
            RepositoryCacheMode repositoryCacheMode = RepositoryCacheMode.Unspecified,
            bool? scopeFileSystems = null)
            => new DeferredTransactionScope(_contextFactory());

        public IEfCoreScope<UmbracoAIConversationsDbContext> CreateDetachedScope(
            RepositoryCacheMode repositoryCacheMode = RepositoryCacheMode.Unspecified,
            bool? scopeFileSystems = null)
            => CreateScope(repositoryCacheMode, scopeFileSystems);

        public void AttachScope(IEfCoreScope<UmbracoAIConversationsDbContext> other)
        {
        }

        public IEfCoreScope<UmbracoAIConversationsDbContext> DetachScope()
            => throw new NotSupportedException();

        public IScopeContext? AmbientScopeContext => null;
    }

    /// <summary>
    /// A scope over a deferred SQLite transaction that commits on dispose once completed. Notifications,
    /// locks and caches are not supported.
    /// </summary>
    private sealed class DeferredTransactionScope : IEfCoreScope<UmbracoAIConversationsDbContext>
    {
        private readonly UmbracoAIConversationsDbContext _context;
        private readonly SqliteTransaction _transaction;
        private bool _completed;

        public DeferredTransactionScope(UmbracoAIConversationsDbContext context)
        {
            _context = context;
            context.Database.OpenConnection();
            var connection = (SqliteConnection)context.Database.GetDbConnection();
            _transaction = connection.BeginTransaction(deferred: true);
            context.Database.UseTransaction(_transaction);
        }

        public Task<T> ExecuteWithContextAsync<T>(Func<UmbracoAIConversationsDbContext, Task<T>> method)
            => method(_context);

        public Task ExecuteWithContextAsync<T>(Func<UmbracoAIConversationsDbContext, Task> method)
            => method(_context);

        public bool Complete()
        {
            _completed = true;
            return true;
        }

        public void Dispose()
        {
            if (_completed)
            {
                _transaction.Commit();
            }

            _transaction.Dispose();
            _context.Dispose();
        }

        public IScopeContext? ScopeContext { get; set; }

        public IScopedNotificationPublisher Notifications => throw new NotSupportedException();

        public Guid InstanceId { get; } = Guid.NewGuid();

        public int CreatedThreadId => Environment.CurrentManagedThreadId;

        public int Depth => 0;

        public ILockingMechanism Locks => throw new NotSupportedException();

        public RepositoryCacheMode RepositoryCacheMode => RepositoryCacheMode.Default;

        public IsolatedCaches IsolatedCaches => throw new NotSupportedException();

        public void ReadLock(params int[] lockIds) { }

        public void WriteLock(params int[] lockIds) { }

        public void WriteLock(TimeSpan timeout, int lockId) { }

        public void ReadLock(TimeSpan timeout, int lockId) { }

        public void EagerWriteLock(params int[] lockIds) { }

        public void EagerWriteLock(TimeSpan timeout, int lockId) { }

        public void EagerReadLock(TimeSpan timeout, int lockId) { }

        public void EagerReadLock(params int[] lockIds) { }
    }
}
