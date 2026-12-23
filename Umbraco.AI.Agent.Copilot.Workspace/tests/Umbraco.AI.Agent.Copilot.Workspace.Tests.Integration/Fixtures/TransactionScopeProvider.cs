using System.Data.Common;

using Microsoft.EntityFrameworkCore;

using Umbraco.AI.Agent.Conversations.Persistence;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Persistence.EFCore.Scoping;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Integration.Fixtures;

/// <summary>
/// Hands out scopes that behave like the CMS: each opens its own context and transaction.
/// </summary>
internal sealed class TransactionScopeProvider : IEFCoreScopeProvider<UmbracoAIConversationsDbContext>
{
    private readonly Func<UmbracoAIConversationsDbContext> _contextFactory;
    private readonly Func<DbConnection, DbTransaction> _begin;

    /// <summary>Runs before a completed scope commits, so a test can hold a write open.</summary>
    public Action? BeforeCommit { get; set; }

    public TransactionScopeProvider(
        Func<UmbracoAIConversationsDbContext> contextFactory,
        Func<DbConnection, DbTransaction> begin)
    {
        _contextFactory = contextFactory;
        _begin = begin;
    }

    public IEFCoreScope<UmbracoAIConversationsDbContext> CreateScope(
        RepositoryCacheMode repositoryCacheMode = RepositoryCacheMode.Unspecified,
        bool? scopeFileSystems = null)
        => new ExplicitTransactionScope(_contextFactory(), _begin, BeforeCommit);

    public IEFCoreScope<UmbracoAIConversationsDbContext> CreateDetachedScope(
        RepositoryCacheMode repositoryCacheMode = RepositoryCacheMode.Unspecified,
        bool? scopeFileSystems = null)
        => CreateScope(repositoryCacheMode, scopeFileSystems);

    public void AttachScope(IEFCoreScope<UmbracoAIConversationsDbContext> other)
    {
    }

    public IEFCoreScope<UmbracoAIConversationsDbContext> DetachScope()
        => throw new NotSupportedException();

    public IScopeContext? AmbientScopeContext => null;
}

/// <summary>
/// A scope over its own transaction that commits on dispose once completed. Notifications,
/// locks and caches are not supported.
/// </summary>
internal sealed class ExplicitTransactionScope : IEFCoreScope<UmbracoAIConversationsDbContext>
{
    private readonly UmbracoAIConversationsDbContext _context;
    private readonly DbTransaction _transaction;
    private readonly Action? _beforeCommit;
    private bool _completed;

    public ExplicitTransactionScope(
        UmbracoAIConversationsDbContext context,
        Func<DbConnection, DbTransaction> begin,
        Action? beforeCommit)
    {
        _beforeCommit = beforeCommit;
        _context = context;
        context.Database.OpenConnection();
        _transaction = begin(context.Database.GetDbConnection());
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
            _beforeCommit?.Invoke();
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
