using Microsoft.EntityFrameworkCore;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Extensions;
using Umbraco.Cms.Persistence.EFCore.Scoping;

namespace Umbraco.AI.Agent.Conversations.Persistence.Conversations;

/// <summary>
/// EF Core implementation of <see cref="IAIConversationRepository"/>.
/// </summary>
internal sealed class EFCoreAIConversationRepository : IAIConversationRepository
{
    private const int MaxAppendRetries = 3;
    private const string UserRole = "user";
    private const string AssistantRole = "assistant";

    private readonly IEFCoreScopeProvider<UmbracoAIConversationsDbContext> _scopeProvider;
    private readonly AIConversationEntityFactory _factory;

    public EFCoreAIConversationRepository(
        IEFCoreScopeProvider<UmbracoAIConversationsDbContext> scopeProvider,
        AIConversationEntityFactory factory)
    {
        _scopeProvider = scopeProvider;
        _factory = factory;
    }

    // --- Conversations ---

    public async Task<AIConversation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        using IEfCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var result = await scope.ExecuteWithContextAsync(async db =>
        {
            var entity = await db.Conversations.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
            if (entity is null)
            {
                return ((AIConversationEntity?)null, new List<AIConversationResourceEntity>());
            }

            var resources = await db.ConversationResources.AsNoTracking()
                .Where(r => r.ConversationId == id)
                .ToListAsync(cancellationToken);

            return (entity, resources);
        });
        scope.Complete();
        return result.Item1 is null ? null : _factory.BuildDomain(result.Item1, result.Item2);
    }

    public async Task<(IReadOnlyList<AIConversation> Items, int Total)> GetPagedAsync(
        Guid userKey,
        int skip,
        int take,
        Guid? projectId = null,
        string? search = null,
        bool includeArchived = false,
        CancellationToken cancellationToken = default)
    {
        using IEfCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var result = await scope.ExecuteWithContextAsync(async db =>
        {
            IQueryable<AIConversationEntity> query = db.Conversations.AsNoTracking()
                .Where(c => c.UserKey == userKey);

            if (!includeArchived)
            {
                query = query.Where(c => !c.IsArchived);
            }

            if (projectId.HasValue)
            {
                query = query.Where(c => c.ProjectId == projectId.Value);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.ToLower();
                // Title OR message-content match (content search — decision #2).
                query = query.Where(c =>
                    (c.Title != null && c.Title.ToLower().Contains(s)) ||
                    db.Messages.Any(m => m.ConversationId == c.Id &&
                                         m.ContentText != null &&
                                         m.ContentText.ToLower().Contains(s)));
            }

            var total = await query.CountAsync(cancellationToken);

            // HasActiveShares is computed in the same projection (a correlated subquery, not a
            // follow-up query per conversation) to avoid an N+1 — ARCHITECTURE.md decision 6.
            var items = await query
                .OrderByDescending(c => c.LastMessageAt ?? c.DateCreated)
                .ThenByDescending(c => c.DateCreated)
                .Skip(skip)
                .Take(take)
                .Select(c => new
                {
                    Conversation = c,
                    HasActiveShares = db.ConversationShares.Any(s => s.ConversationId == c.Id && s.DateRevoked == null),
                })
                .ToListAsync(cancellationToken);

            return (items, total);
        });
        scope.Complete();

        // The sidebar list doesn't need per-conversation resources — build with an empty set to avoid
        // an N+1 resource load. GetByIdAsync loads them for the single-conversation views.
        return (result.items.Select(e =>
        {
            var conversation = _factory.BuildDomain(e.Conversation, []);
            conversation.HasActiveShares = e.HasActiveShares;
            return conversation;
        }).ToList(), result.total);
    }

    public async Task<bool> ExistsByProjectAsync(Guid userKey, Guid projectId, CancellationToken cancellationToken = default)
    {
        using IEfCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var exists = await scope.ExecuteWithContextAsync(async db =>
            // Archived conversations count too — they are still project-linked and would otherwise be
            // left with a dangling project reference.
            await db.Conversations.AsNoTracking()
                .AnyAsync(c => c.UserKey == userKey && c.ProjectId == projectId, cancellationToken));
        scope.Complete();
        return exists;
    }

    public async Task<AIConversation> CreateAsync(AIConversation conversation, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        if (conversation.Id == Guid.Empty)
        {
            conversation.Id = Guid.NewGuid();
        }

        conversation.DateCreated = conversation.DateCreated == default ? now : conversation.DateCreated;
        conversation.DateModified = now;
        conversation.Version = conversation.Version <= 0 ? 1 : conversation.Version;

        foreach (var resource in conversation.Resources)
        {
            if (resource.Id == Guid.Empty)
            {
                resource.Id = Guid.NewGuid();
            }
        }

        using IEfCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        await scope.ExecuteWithContextAsync(async db =>
        {
            db.Conversations.Add(_factory.BuildEntity(conversation));
            foreach (var resource in conversation.Resources)
            {
                db.ConversationResources.Add(_factory.BuildResourceEntity(resource, conversation.Id));
            }

            return await db.SaveChangesAsync(cancellationToken);
        });
        scope.Complete();

        return conversation;
    }

    public async Task UpdateAsync(AIConversation conversation, CancellationToken cancellationToken = default)
    {
        using IEfCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        await scope.ExecuteWithContextAsync(async db =>
        {
            await db.BeginWriteAsync<AIConversationEntity>(cancellationToken);

            var entity = await db.Conversations.FirstOrDefaultAsync(e => e.Id == conversation.Id, cancellationToken);
            if (entity is null)
            {
                return 0;
            }

            entity.Title = conversation.Title;
            entity.ProjectId = conversation.ProjectId;
            entity.ProfileId = conversation.ProfileId;
            entity.AgentIdOrAlias = conversation.AgentIdOrAlias;
            entity.ContextIds = _factory.BuildEntity(conversation).ContextIds;
            entity.IsPinned = conversation.IsPinned;
            entity.IsArchived = conversation.IsArchived;
            entity.DateModified = DateTime.UtcNow;
            entity.Version++;

            await ReconcileResourcesAsync(db, conversation, cancellationToken);

            return await db.SaveChangesAsync(cancellationToken);
        });
        scope.Complete();
    }

    /// <summary>
    /// Reconciles a conversation's directly-attached resources against the incoming set (add new,
    /// update existing, remove deleted) — mirrors the project repository's resource reconcile.
    /// </summary>
    private async Task ReconcileResourcesAsync(
        UmbracoAIConversationsDbContext db,
        AIConversation conversation,
        CancellationToken cancellationToken)
    {
        foreach (var resource in conversation.Resources)
        {
            if (resource.Id == Guid.Empty)
            {
                resource.Id = Guid.NewGuid();
            }
        }

        var existingResources = await db.ConversationResources
            .Where(r => r.ConversationId == conversation.Id)
            .ToListAsync(cancellationToken);

        var existingById = existingResources.ToDictionary(r => r.Id);
        var incomingIds = conversation.Resources.Select(r => r.Id).ToHashSet();

        foreach (var stale in existingResources.Where(r => !incomingIds.Contains(r.Id)))
        {
            db.ConversationResources.Remove(stale);
        }

        foreach (var resource in conversation.Resources)
        {
            if (existingById.TryGetValue(resource.Id, out var existingResource))
            {
                _factory.UpdateResourceEntity(existingResource, resource);
            }
            else
            {
                db.ConversationResources.Add(_factory.BuildResourceEntity(resource, conversation.Id));
            }
        }
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        using IEfCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        await scope.ExecuteWithContextAsync(async db =>
        {
            await db.BeginWriteAsync<AIConversationEntity>(cancellationToken);

            var entity = await db.Conversations.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
            if (entity is not null)
            {
                db.Conversations.Remove(entity); // messages cascade-delete
                return await db.SaveChangesAsync(cancellationToken);
            }

            return 0;
        });
        scope.Complete();
    }

    public async Task<string?> GetSessionStateJsonAsync(Guid id, CancellationToken cancellationToken = default)
    {
        using IEfCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var json = await scope.ExecuteWithContextAsync(async db =>
            await db.Conversations.AsNoTracking()
                .Where(e => e.Id == id)
                .Select(e => e.SessionStateJson)
                .FirstOrDefaultAsync(cancellationToken));
        scope.Complete();
        return json;
    }

    public async Task SetSessionStateJsonAsync(Guid id, string? sessionStateJson, CancellationToken cancellationToken = default)
    {
        using IEfCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        await scope.ExecuteWithContextAsync(async db =>
        {
            await db.BeginWriteAsync<AIConversationEntity>(cancellationToken);

            var entity = await db.Conversations.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
            if (entity is null)
            {
                return 0;
            }

            entity.SessionStateJson = sessionStateJson;
            return await db.SaveChangesAsync(cancellationToken);
        });
        scope.Complete();
    }

    // --- Messages ---

    public async Task<IReadOnlyList<AIMessage>> GetMessagesAsync(Guid conversationId, CancellationToken cancellationToken = default)
    {
        using IEfCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var entities = await scope.ExecuteWithContextAsync(async db =>
            await db.Messages.AsNoTracking()
                .Where(m => m.ConversationId == conversationId)
                .OrderBy(m => m.Sequence)
                .ToListAsync(cancellationToken));
        scope.Complete();
        return entities.Select(AIMessageEntityFactory.BuildDomain).ToList();
    }

    public async Task<string?> GetLastUserMessageTextAsync(Guid conversationId, CancellationToken cancellationToken = default)
    {
        using IEfCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var text = await scope.ExecuteWithContextAsync(async db => await db.Messages.AsNoTracking()
            .Where(m => m.ConversationId == conversationId && m.Role == UserRole)
            .OrderByDescending(m => m.Sequence)
            .Select(m => m.ContentText)
            .FirstOrDefaultAsync(cancellationToken));
        scope.Complete();
        return text;
    }

    public async Task<Guid?> GetLastAssistantAgentIdAsync(Guid conversationId, CancellationToken cancellationToken = default)
    {
        using IEfCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var agentId = await scope.ExecuteWithContextAsync(async db => await db.Messages.AsNoTracking()
            .Where(m => m.ConversationId == conversationId && m.Role == AssistantRole)
            .OrderByDescending(m => m.Sequence)
            .Select(m => m.AgentId)
            .FirstOrDefaultAsync(cancellationToken));
        scope.Complete();
        return agentId;
    }

    public async Task<(IReadOnlyList<AIMessage> Items, int Total)> GetMessagesPagedAsync(
        Guid conversationId,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        using IEfCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var result = await scope.ExecuteWithContextAsync(async db =>
        {
            IQueryable<AIMessageEntity> query = db.Messages.AsNoTracking()
                .Where(m => m.ConversationId == conversationId);

            var total = await query.CountAsync(cancellationToken);
            var items = await query.OrderBy(m => m.Sequence).Skip(skip).Take(take).ToListAsync(cancellationToken);
            return (items, total);
        });
        scope.Complete();
        return (result.items.Select(AIMessageEntityFactory.BuildDomain).ToList(), result.total);
    }

    public async Task AddMessagesAsync(Guid conversationId, IReadOnlyList<AIMessage> messages, CancellationToken cancellationToken = default)
    {
        if (messages.Count == 0)
        {
            return;
        }

        // Server-assigned sequence with retry-on-conflict (interrogation B1): a concurrent writer may
        // grab the same next sequence, tripping the unique (ConversationId, Sequence) index. Re-read the
        // max and retry so the streamed response is never lost.
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                using IEfCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
                await scope.ExecuteWithContextAsync(async db =>
                {
                    await db.BeginWriteAsync<AIMessageEntity>(cancellationToken);

                    var maxSequence = await db.Messages
                        .Where(m => m.ConversationId == conversationId)
                        .Select(m => (int?)m.Sequence)
                        .MaxAsync(cancellationToken) ?? -1;

                    var next = maxSequence + 1;
                    var now = DateTime.UtcNow;

                    foreach (var message in messages)
                    {
                        db.Messages.Add(AIMessageEntityFactory.BuildEntity(message, conversationId, next++, now));
                    }

                    var conversation = await db.Conversations.FirstOrDefaultAsync(c => c.Id == conversationId, cancellationToken);
                    if (conversation is not null)
                    {
                        conversation.LastMessageAt = now;
                        conversation.DateModified = now;
                        conversation.Version++;
                    }

                    return await db.SaveChangesAsync(cancellationToken);
                });
                scope.Complete();
                return;
            }
            catch (DbUpdateException) when (attempt < MaxAppendRetries)
            {
                // Concurrent writer claimed our sequence — loop to re-read max and retry.
            }
        }
    }

    public async Task DeleteMessagesFromAsync(Guid conversationId, int fromSequence, CancellationToken cancellationToken = default)
    {
        using IEfCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        await scope.ExecuteWithContextAsync(async db =>
        {
            await db.BeginWriteAsync<AIMessageEntity>(cancellationToken);

            var toDelete = await db.Messages
                .Where(m => m.ConversationId == conversationId && m.Sequence >= fromSequence)
                .ToListAsync(cancellationToken);

            if (toDelete.Count > 0)
            {
                db.Messages.RemoveRange(toDelete);
                return await db.SaveChangesAsync(cancellationToken);
            }

            return 0;
        });
        scope.Complete();
    }

    public async Task RewriteMessagesAsync(
        Guid conversationId,
        IReadOnlyList<AIMessage> updates,
        IReadOnlyList<Guid> deleteIds,
        CancellationToken cancellationToken = default)
    {
        if (updates.Count == 0 && deleteIds.Count == 0)
        {
            return;
        }

        Guid? duplicateId = updates.GroupBy(u => u.Id).FirstOrDefault(g => g.Count() > 1)?.Key;
        if (duplicateId is not null)
        {
            throw new ArgumentException($"The updates contain message id {duplicateId} more than once.", nameof(updates));
        }

        var updatesById = updates.ToDictionary(u => u.Id);
        var deleteSet = deleteIds.ToHashSet();
        var ids = updatesById.Keys.Concat(deleteSet).ToList();

        using IEfCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        await scope.ExecuteWithContextAsync(async db =>
        {
            await db.BeginWriteAsync<AIMessageEntity>(cancellationToken);

            // Scoped to the conversation: an id from another conversation is never loaded, so never touched.
            var rows = await db.Messages
                .Where(m => m.ConversationId == conversationId && ids.Contains(m.Id))
                .ToListAsync(cancellationToken);

            foreach (AIMessageEntity row in rows)
            {
                if (deleteSet.Contains(row.Id))
                {
                    db.Messages.Remove(row);
                }
                else
                {
                    AIMessage update = updatesById[row.Id];
                    row.ContentJson = update.ContentJson;
                    row.ContentText = update.ContentText;
                }
            }

            // One SaveChanges is one database transaction, so the updates and deletes land together or not at all.
            return await db.SaveChangesAsync(cancellationToken);
        });
        scope.Complete();
    }

    public async Task<int> DeleteMessagesAfterLastUserMessageAsync(Guid conversationId, CancellationToken cancellationToken = default)
    {
        using IEfCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var deleted = await scope.ExecuteWithContextAsync(async db =>
        {
            await db.BeginWriteAsync<AIMessageEntity>(cancellationToken);

            var lastUserSequence = await GetLastUserMessageSequenceAsync(db, conversationId, cancellationToken);

            if (lastUserSequence is null)
            {
                // Nothing to regenerate from — never truncate a conversation that holds only a
                // system/assistant preamble.
                return 0;
            }

            var toDelete = await db.Messages
                .Where(m => m.ConversationId == conversationId && m.Sequence > lastUserSequence.Value)
                .ToListAsync(cancellationToken);

            if (toDelete.Count == 0)
            {
                return 0;
            }

            db.Messages.RemoveRange(toDelete);

            // Only the tail is removed, so the surviving sequences stay contiguous and AddMessagesAsync's
            // max+1 continues to line up. LastMessageAt is left alone: the conversation was just active,
            // and the regenerated turn is about to refresh it anyway.
            var conversation = await db.Conversations.FirstOrDefaultAsync(c => c.Id == conversationId, cancellationToken);
            if (conversation is not null)
            {
                conversation.DateModified = DateTime.UtcNow;
                conversation.Version++;
            }

            await db.SaveChangesAsync(cancellationToken);
            return toDelete.Count;
        });
        scope.Complete();
        return deleted;
    }

    /// <summary>
    /// Where the last turn starts: the last message a person sent. An approval answer is stored in the user role
    /// too, and keeping one would let the next run invoke its tool again without asking, so the content tells them
    /// apart. Rows are read newest first, only as far as needed. One that can't be read counts as a person's
    /// message, so a redo never deletes past it.
    /// </summary>
    private static async Task<int?> GetLastUserMessageSequenceAsync(
        UmbracoAIConversationsDbContext db,
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        // Role is persisted as the M.E.AI ChatRole value, so the user turn is the literal "user".
        var userRows = db.Messages.AsNoTracking()
            .Where(m => m.ConversationId == conversationId && m.Role == UserRole)
            .OrderByDescending(m => m.Sequence)
            .Select(m => new { m.Sequence, m.ContentJson })
            .AsAsyncEnumerable();

        await foreach (var row in userRows.WithCancellation(cancellationToken))
        {
            if (AIStoredMessageMapper.TryDeserialize(row.ContentJson) is not { } message
                || AIStoredMessageMapper.IsFromUser(message))
            {
                return row.Sequence;
            }
        }

        return null;
    }
}
