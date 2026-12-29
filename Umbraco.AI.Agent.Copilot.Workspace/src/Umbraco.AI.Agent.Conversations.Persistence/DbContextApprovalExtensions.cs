using System.Data.Common;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Persistence;
using Umbraco.AI.Agent.Conversations.Persistence.Conversations;
using Umbraco.Cms.Persistence.EFCore.Scoping;

namespace Umbraco.AI.Agent.Conversations.Extensions;

/// <summary>
/// Reads who tool approval requests wait for, and closes the ones nobody may answer any more.
/// </summary>
/// <remarks>
/// <para>
/// A change that can leave a request unanswerable (a removal or lesser role, a chat moved, a reply saved) is
/// committed first, and the requests are closed afterwards, one chat per transaction, holding only that chat's
/// lock. Closing inside the change deadlocked against runs, moves and hand-overs.
/// </para>
/// <para>
/// Every such change does this, so of two that race, whichever commits last sees both. If the process stops
/// in between, a request stays open: it can't be answered without access, but could be again if its asker is
/// let back in.
/// </para>
/// </remarks>
internal static class DbContextApprovalExtensions
{
    private const int MaxAttempts = 5;

    /// <summary>Closes the requests in a chat of anyone who can no longer send to it. Call after committing.</summary>
    internal static Task CloseUnanswerableApprovalsAsync(
        this IEFCoreScopeProvider<UmbracoAIConversationsDbContext> scopes,
        Guid conversationId,
        ILogger logger)
        => scopes.CloseInEachAsync(
            db => db.Messages.Where(m => m.ConversationId == conversationId), askerUserKey: null, logger, throwOnFailure: false);

    /// <summary>The same, for every chat now in a project. Call after committing.</summary>
    internal static Task CloseUnanswerableApprovalsInProjectAsync(
        this IEFCoreScopeProvider<UmbracoAIConversationsDbContext> scopes,
        Guid projectId,
        ILogger logger)
        => scopes.CloseInEachAsync(
            db => db.Messages.Where(m => db.Conversations.Any(c => c.Id == m.ConversationId && c.ProjectId == projectId)),
            askerUserKey: null,
            logger,
            throwOnFailure: false);

    /// <summary>Closes every open request a user is the one to answer.</summary>
    internal static Task CloseApprovalsOfUserAsync(
        this IEFCoreScopeProvider<UmbracoAIConversationsDbContext> scopes,
        Guid userKey,
        ILogger logger)
    {
        // A stamped request holds its asker's key. One without is found by the chat's messages or its owner.
        var key = userKey.ToString();
        return scopes.CloseInEachAsync(
            db => db.Messages.Where(m => m.ContentJson.Contains(key)
                || db.Messages.Any(s => s.ConversationId == m.ConversationId && s.SenderUserKey == userKey)
                || db.Conversations.Any(c => c.Id == m.ConversationId && c.UserKey == userKey)),
            userKey,
            logger,
            throwOnFailure: true);
    }

    /// <summary>
    /// Closes a chat's open requests: those of <paramref name="askerUserKey"/>, or without one, those whose
    /// asker can no longer send to it. Call inside a transaction that holds the chat's lock. A request closed
    /// here stays closed when its asker is let back in.
    /// </summary>
    internal static async Task CloseOpenApprovalsAsync(
        this UmbracoAIConversationsDbContext db,
        Guid conversationId,
        Guid? askerUserKey,
        CancellationToken cancellationToken)
    {
        var marked = await db.Messages
            .Where(m => m.ConversationId == conversationId && m.ContentJson.Contains(AIToolApprovals.ContentMarker))
            .ToListAsync(cancellationToken);
        if (!Read(marked, Guid.Empty).Any(a => a.IsOpen))
        {
            return;
        }

        var chat = await db.Conversations.AsNoTracking()
            .Where(c => c.Id == conversationId)
            .Select(c => new { c.UserKey, c.ProjectId })
            .FirstOrDefaultAsync(cancellationToken);
        if (chat is null)
        {
            return;
        }

        // Every row: a request with no stamp belongs to whoever sent the message before it.
        var rows = await db.ReadChatAsync(conversationId, cancellationToken);
        var canSend = new Dictionary<Guid, bool>();

        // Requests can share an id.
        var closures = new Dictionary<string, AIToolApprovalClosure>(StringComparer.Ordinal);
        foreach (var approval in Read(rows, chat.UserKey).Where(a => a.IsOpen))
        {
            var asker = approval.AskerUserKey;
            if (askerUserKey is null && !canSend.ContainsKey(asker))
            {
                canSend[asker] = await db.CanSendAsync(
                    conversationId, chat.ProjectId, chat.UserKey, asker, cancellationToken);
            }

            if (askerUserKey is { } only ? asker == only : !canSend[asker])
            {
                closures[approval.Request.RequestId] = AIToolApprovalClosure.AccessChanged;
            }
        }

        Close(rows, closures);
        await db.SaveChangesAsync(cancellationToken);
    }

    // The same rules as a write checks, without the project's lock: a change to the project that is still in
    // flight closes requests itself once it commits.
    private static async Task<bool> CanSendAsync(
        this UmbracoAIConversationsDbContext db,
        Guid conversationId,
        Guid? projectId,
        Guid starterUserKey,
        Guid userKey,
        CancellationToken cancellationToken)
        => (projectId is { } owned
               ? await db.IsProjectConversationOwnerAsync(owned, starterUserKey, userKey, cancellationToken)
               : userKey == starterUserKey)
           || await db.ConversationShares.AnyAsync(
               s => s.ConversationId == conversationId &&
                    s.SharedWithUserKey == userKey &&
                    s.DateRevoked == null &&
                    s.ScopeMode == (int)AIConversationShareScopeMode.Collaborative,
               cancellationToken)
           || (projectId is { } joined && await db.HasProjectCollaboratorAsync(joined, userKey, cancellationToken));

    // Never cancelled: the change this follows is already committed. One chat that can't be closed doesn't stop
    // the rest. Without throwOnFailure nothing is thrown, as the caller would be told the change wasn't made.
    private static async Task CloseInEachAsync(
        this IEFCoreScopeProvider<UmbracoAIConversationsDbContext> scopes,
        Func<UmbracoAIConversationsDbContext, IQueryable<AIMessageEntity>> messages,
        Guid? askerUserKey,
        ILogger logger,
        bool throwOnFailure)
    {
        List<Guid> asked;
        try
        {
            asked = await scopes.RetryAsync(db => messages(db)
                .Where(m => m.ContentJson.Contains(AIToolApprovals.ContentMarker))
                .Select(m => m.ConversationId)
                .Distinct()
                .ToListAsync(CancellationToken.None));
        }
        catch (Exception ex) when (!throwOnFailure && IsDatabaseFailure(ex))
        {
            logger.LogWarning(ex, "Could not find the conversations with tool approval requests to close.");
            return;
        }

        var failures = new List<Exception>();
        foreach (var conversationId in asked)
        {
            try
            {
                await scopes.RetryAsync(async db =>
                {
                    await db.BeginWriteAsync<AIMessageEntity>(CancellationToken.None);
                    await db.LockConversationAsync(conversationId, CancellationToken.None);
                    await db.CloseOpenApprovalsAsync(conversationId, askerUserKey, CancellationToken.None);
                    return true;
                });
            }
            catch (Exception ex) when (IsDatabaseFailure(ex))
            {
                logger.LogWarning(ex, "Could not close the tool approval requests in conversation {ConversationId}.", conversationId);
                failures.Add(ex);
            }
        }

        if (throwOnFailure && failures.Count > 0)
        {
            throw new AggregateException(failures);
        }
    }

    // In its own transaction, again when the database refuses it (a deadlock, a busy file). Safe to repeat.
    private static async Task<T> RetryAsync<T>(
        this IEFCoreScopeProvider<UmbracoAIConversationsDbContext> scopes,
        Func<UmbracoAIConversationsDbContext, Task<T>> work)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                using IEFCoreScope<UmbracoAIConversationsDbContext> scope = scopes.CreateScope();
                var result = await scope.ExecuteWithContextAsync(work);
                scope.Complete();
                return result;
            }
            catch (Exception ex) when (attempt < MaxAttempts && IsDatabaseFailure(ex))
            {
                // Rolled back; go again, not in step with whoever it collided with.
                await Task.Delay(Random.Shared.Next(20, 100), CancellationToken.None);
            }
        }
    }

    /// <summary>Whether the database refused. EF wraps what may pass on a retry in another exception.</summary>
    private static bool IsDatabaseFailure(Exception exception)
        => exception is DbException or DbUpdateException
            || (exception.InnerException is { } inner && IsDatabaseFailure(inner));

    /// <summary>One conversation's open requests.</summary>
    internal static async Task<IReadOnlyCollection<AIOpenApproval>> GetOpenApprovalsAsync(
        this UmbracoAIConversationsDbContext db,
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        var marked = await db.Messages.AsNoTracking()
            .Where(m => m.ConversationId == conversationId && m.ContentJson.Contains(AIToolApprovals.ContentMarker))
            .OrderBy(m => m.Sequence)
            .ToListAsync(cancellationToken);
        var requests = Read(marked, Guid.Empty);

        // A request with no stamp belongs to whoever sent the message before it, which takes every row.
        if (requests.Exists(a => a.IsOpen && AIRunSender.Of(a.Request) is null))
        {
            var ownerUserKey = await db.Conversations.AsNoTracking()
                .Where(c => c.Id == conversationId)
                .Select(c => c.UserKey)
                .FirstOrDefaultAsync(cancellationToken);
            var rows = await db.Messages.AsNoTracking()
                .Where(m => m.ConversationId == conversationId)
                .OrderBy(m => m.Sequence)
                .ToListAsync(cancellationToken);
            requests = Read(rows, ownerUserKey);
        }

        // Some providers repeat call ids. Having seen one of them doesn't say which request was seen.
        var repeated = requests.GroupBy(a => a.Request.ToolCall.CallId, StringComparer.Ordinal)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToHashSet(StringComparer.Ordinal);

        return requests.Where(a => a.IsOpen)
            .Select(a => new AIOpenApproval(
                a.AskerUserKey,
                repeated.Contains(a.Request.ToolCall.CallId) ? null : a.Request.ToolCall.CallId))
            .ToList();
    }

    /// <summary>Closes requests of one conversation, by request id.</summary>
    internal static async Task<IReadOnlyCollection<string>> CloseApprovalsAsync(
        this UmbracoAIConversationsDbContext db,
        Guid conversationId,
        IReadOnlyDictionary<string, AIToolApprovalClosure> closures,
        CancellationToken cancellationToken)
    {
        var rows = await db.Messages
            .Where(m => m.ConversationId == conversationId && m.ContentJson.Contains(AIToolApprovals.ContentMarker))
            .ToListAsync(cancellationToken);

        var closed = Close(rows, closures);
        await db.SaveChangesAsync(cancellationToken);
        return closed;
    }

    private static Task<List<AIMessageEntity>> ReadChatAsync(
        this UmbracoAIConversationsDbContext db,
        Guid conversationId,
        CancellationToken cancellationToken)
        => db.Messages
            .Where(m => m.ConversationId == conversationId)
            .OrderBy(m => m.Sequence)
            .ToListAsync(cancellationToken);

    private static List<AIStoredApproval> Read(List<AIMessageEntity> entities, Guid ownerUserKey)
    {
        var rows = entities.Select(AIMessageEntityFactory.BuildDomain).ToList();
        return AIToolApprovals.Read(rows, AIStoredMessageMapper.DeserializeReadable(rows), ownerUserKey);
    }

    private static HashSet<string> Close(
        IEnumerable<AIMessageEntity> rows,
        IReadOnlyDictionary<string, AIToolApprovalClosure> closures)
    {
        var closed = new HashSet<string>(StringComparer.Ordinal);
        if (closures.Count == 0)
        {
            return closed;
        }

        foreach (var row in rows)
        {
            if (AIStoredMessageMapper.TryDeserialize(row.ContentJson) is not { } message)
            {
                continue;
            }

            var changed = false;
            foreach (var request in message.Contents.OfType<ToolApprovalRequestContent>())
            {
                if (closures.TryGetValue(request.RequestId, out var closure)
                    && AIToolApprovals.Close(request, closure))
                {
                    changed = true;
                    closed.Add(request.RequestId);
                }
            }

            if (changed)
            {
                row.ContentJson = AIStoredMessageMapper.Serialize(message);
            }
        }

        return closed;
    }
}
