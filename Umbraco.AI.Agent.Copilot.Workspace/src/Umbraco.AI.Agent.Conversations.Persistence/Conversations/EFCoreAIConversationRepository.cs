using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using Umbraco.AI.Agent.Conversations.Core.Access;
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

    private readonly ILogger<EFCoreAIConversationRepository> _logger;

    public EFCoreAIConversationRepository(
        IEFCoreScopeProvider<UmbracoAIConversationsDbContext> scopeProvider,
        AIConversationEntityFactory factory,
        ILogger<EFCoreAIConversationRepository>? logger = null)
    {
        _scopeProvider = scopeProvider;
        _factory = factory;
        _logger = logger ?? NullLogger<EFCoreAIConversationRepository>.Instance;
    }

    // --- Conversations ---

    public async Task<AIConversation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var result = await scope.ExecuteWithContextAsync(async db =>
        {
            var row = await db.Conversations.AsNoTracking()
                .Where(e => e.Id == id)
                .Select(e => new
                {
                    Entity = e,
                    HasActiveShares = db.ConversationShares.Any(s => s.ConversationId == e.Id && s.DateRevoked == null),
                })
                .FirstOrDefaultAsync(cancellationToken);
            if (row is null)
            {
                return ((AIConversationEntity?)null, new List<AIConversationResourceEntity>(), false);
            }

            var resources = await db.ConversationResources.AsNoTracking()
                .Where(r => r.ConversationId == id)
                .ToListAsync(cancellationToken);

            return (row.Entity, resources, row.HasActiveShares);
        });
        scope.Complete();

        if (result.Item1 is null)
        {
            return null;
        }

        var conversation = _factory.BuildDomain(result.Item1, result.Item2);
        conversation.HasActiveShares = result.Item3;
        return conversation;
    }

    public async Task<(IReadOnlyList<AIConversation> Items, int Total)> GetPagedAsync(
        Guid userKey,
        int skip,
        int take,
        AIConversationListQuery? query = null,
        CancellationToken cancellationToken = default)
    {
        var shape = query ?? new AIConversationListQuery();
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var result = await scope.ExecuteWithContextAsync(async db =>
        {
            IQueryable<AIConversationEntity> listed = db.ListedConversations(userKey, shape.ProjectId).AsNoTracking();

            if (!shape.IncludeArchived)
            {
                listed = listed.Where(c => !c.IsArchived &&
                    !db.UserStates.Any(u => u.ConversationId == c.Id && u.UserKey == userKey && u.IsArchived));
            }

            if (shape.ConversationId is { } conversationId)
            {
                listed = listed.Where(c => c.Id == conversationId);
            }

            if (shape.StartedByMe)
            {
                listed = listed.Where(c => c.UserKey == userKey);
            }

            if (!string.IsNullOrWhiteSpace(shape.Filter))
            {
                listed = listed.WhereTitleContains(db, shape.Filter);
            }

            if (!string.IsNullOrWhiteSpace(shape.Search))
            {
                var s = shape.Search.ToLower();
                // Title OR message-content match (content search — decision #2).
                listed = listed.Where(c =>
                    (c.Title != null && c.Title.ToLower().Contains(s)) ||
                    db.Messages.Any(m => m.ConversationId == c.Id &&
                                         m.ContentText != null &&
                                         m.ContentText.ToLower().Contains(s)));
            }

            var total = await listed.CountAsync(cancellationToken);
            const int collaborative = (int)AIConversationShareScopeMode.Collaborative;

            // What the user can do with each row, and whether it is shared, are read in the same projection
            // (correlated subqueries, not a follow-up query per conversation) to avoid an N+1.
            var items = await listed
                .Sorted(shape.OrderBy, shape.OrderDirection)
                .Skip(skip)
                .Take(take)
                .Select(c => new
                {
                    Conversation = c,
                    HasActiveShares = db.ConversationShares.Any(s => s.ConversationId == c.Id && s.DateRevoked == null),
                    IsPinned = db.UserStates.Any(u => u.ConversationId == c.Id && u.UserKey == userKey && u.IsPinned),
                    IsArchivedForMe = db.UserStates.Any(u => u.ConversationId == c.Id && u.UserKey == userKey && u.IsArchived),
                    OwnsProject = db.Projects.Any(p => p.Id == c.ProjectId && p.UserKey == userKey),
                    CollaboratesOnProject = db.ProjectShares.Any(s => s.ProjectId == c.ProjectId &&
                        s.SharedWithUserKey == userKey && s.DateRevoked == null && s.ScopeMode == collaborative),
                    StarterInProject =
                        db.Projects.Any(p => p.Id == c.ProjectId && p.UserKey == c.UserKey) ||
                        db.ProjectShares.Any(s => s.ProjectId == c.ProjectId &&
                            s.SharedWithUserKey == c.UserKey && s.DateRevoked == null && s.ScopeMode == collaborative),
                    CollaboratesOnChat = db.ConversationShares.Any(s => s.ConversationId == c.Id &&
                        s.SharedWithUserKey == userKey && s.DateRevoked == null && s.ScopeMode == collaborative),
                })
                .ToListAsync(cancellationToken);

            return (items, total);
        });
        scope.Complete();

        // The sidebar list doesn't need per-conversation resources — build with an empty set to avoid
        // an N+1 resource load. GetByIdAsync loads them for the single-conversation views.
        return (result.items.Select(e =>
        {
            var conversation = _factory.BuildDomain(e.Conversation, [])
                .WithUserState(new AIConversationUserState(e.IsPinned, e.IsArchivedForMe));

            var facts = new AIConversationAccessFacts(
                e.OwnsProject, e.CollaboratesOnProject, e.StarterInProject, e.CollaboratesOnChat);

            // A listed chat with no project is the user's own.
            var access = conversation.ProjectId is null || facts.IsOwner(conversation.ProjectId, conversation.UserKey, userKey)
                ? AIConversationAccessLevel.Owner
                : facts.IsCollaborator
                    ? AIConversationAccessLevel.Collaborator
                    : AIConversationAccessLevel.Viewer;
            conversation.WithAccessFor(userKey, access);
            conversation.HasActiveShares = e.HasActiveShares;

            return conversation;
        }).ToList(), result.total);
    }

    public async Task<bool> ExistsByProjectAsync(Guid userKey, Guid projectId, CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var exists = await scope.ExecuteWithContextAsync(async db =>
            // Archived conversations count too — they are still project-linked and would otherwise be
            // left with a dangling project reference.
            await db.Conversations.AsNoTracking()
                .AnyAsync(c => c.UserKey == userKey && c.ProjectId == projectId, cancellationToken)
            && await db.IsProjectConversationOwnerAsync(projectId, userKey, userKey, cancellationToken));
        scope.Complete();
        return exists;
    }

    public async Task<bool> IsProjectConversationOwnerAsync(
        Guid projectId,
        Guid starterUserKey,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var isOwner = await scope.ExecuteWithContextAsync(async db =>
            await db.IsProjectConversationOwnerAsync(projectId, starterUserKey, userKey, cancellationToken));
        scope.Complete();
        return isOwner;
    }

    public async Task<AIConversationAccessFacts?> GetAccessFactsAsync(
        Guid conversationId,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        const int collaborative = (int)AIConversationShareScopeMode.Collaborative;

        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var facts = await scope.ExecuteWithContextAsync(async db => await db.Conversations.AsNoTracking()
            .Where(c => c.Id == conversationId)
            .Select(c => new AIConversationAccessFacts(
                db.Projects.Any(p => p.Id == c.ProjectId && p.UserKey == userKey),
                db.ProjectShares.Any(s => s.ProjectId == c.ProjectId &&
                    s.SharedWithUserKey == userKey && s.DateRevoked == null && s.ScopeMode == collaborative),
                db.Projects.Any(p => p.Id == c.ProjectId && p.UserKey == c.UserKey) ||
                db.ProjectShares.Any(s => s.ProjectId == c.ProjectId &&
                    s.SharedWithUserKey == c.UserKey && s.DateRevoked == null && s.ScopeMode == collaborative),
                db.ConversationShares.Any(s => s.ConversationId == c.Id &&
                    s.SharedWithUserKey == userKey && s.DateRevoked == null && s.ScopeMode == collaborative)))
            .FirstOrDefaultAsync(cancellationToken));
        scope.Complete();
        return facts;
    }

    public async Task<Guid?> GetLastUserMessageSenderAsync(Guid conversationId, CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var sender = await scope.ExecuteWithContextAsync(async db =>
            await LastUserSenderAsync(db, conversationId, cancellationToken));
        scope.Complete();
        return sender;
    }

    // A row with no sender is the owner's.
    private static async Task<Guid?> LastUserSenderAsync(
        UmbracoAIConversationsDbContext db,
        Guid conversationId,
        CancellationToken cancellationToken)
        => await LastUserMessageAsync(db, conversationId, cancellationToken) is { } last
            ? last.SenderUserKey ?? await db.Conversations.AsNoTracking()
                .Where(c => c.Id == conversationId)
                .Select(c => (Guid?)c.UserKey)
                .FirstOrDefaultAsync(cancellationToken)
            : null;

    // Where the last turn starts: the last message a person sent. Approval answers share the user role, so
    // the content tells them apart. The rows are read newest first, only as far as needed.
    private static async Task<(int Sequence, Guid? SenderUserKey, string ContentText)?> LastUserMessageAsync(
        UmbracoAIConversationsDbContext db,
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        var rows = db.Messages.AsNoTracking()
            .Where(m => m.ConversationId == conversationId && m.Role == UserRole)
            .OrderByDescending(m => m.Sequence)
            .Select(m => new { m.Sequence, m.SenderUserKey, m.ContentText, m.ContentJson })
            .AsAsyncEnumerable();

        await foreach (var row in rows.WithCancellation(cancellationToken))
        {
            if (AIStoredMessageMapper.TryDeserialize(row.ContentJson) is not { } message
                || AIStoredMessageMapper.IsFromUser(message))
            {
                return (row.Sequence, row.SenderUserKey, row.ContentText);
            }
        }

        return null;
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
        conversation.IsArchivedForEveryone = conversation.IsArchived;

        foreach (var resource in conversation.Resources)
        {
            if (resource.Id == Guid.Empty)
            {
                resource.Id = Guid.NewGuid();
            }
        }

        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        await scope.ExecuteWithContextAsync(async db =>
        {
            if (conversation.ProjectId is { } projectId)
            {
                await db.BeginWriteAsync<AIConversationEntity>(cancellationToken);
                await EnsureProjectMemberAsync(db, projectId, conversation.UserKey, cancellationToken);
            }

            db.Conversations.Add(_factory.BuildEntity(conversation));
            if (conversation.IsPinned)
            {
                db.UserStates.Add(new AIConversationUserStateEntity
                {
                    ConversationId = conversation.Id,
                    UserKey = conversation.UserKey,
                    IsPinned = true,
                });
            }

            foreach (var resource in conversation.Resources)
            {
                db.ConversationResources.Add(_factory.BuildResourceEntity(resource, conversation.Id));
            }

            return await db.SaveChangesAsync(cancellationToken);
        });
        scope.Complete();

        return conversation;
    }

    public async Task UpdateAsync(
        AIConversation conversation,
        Guid actingUserKey,
        Action<AIConversation> reconcile,
        CancellationToken cancellationToken = default)
    {
        if (await SaveUpdateAsync(conversation, actingUserKey, reconcile, cancellationToken))
        {
            await _scopeProvider.CloseUnanswerableApprovalsAsync(conversation.Id, _logger);
        }
    }

    // Whether the chat changed project, which can leave someone unable to answer in it.
    private async Task<bool> SaveUpdateAsync(
        AIConversation conversation,
        Guid actingUserKey,
        Action<AIConversation> reconcile,
        CancellationToken cancellationToken)
    {
        var moved = false;
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        await scope.ExecuteWithContextAsync(async db =>
        {
            await db.BeginWriteAsync<AIConversationEntity>(cancellationToken);
            await db.LockConversationAsync(conversation.Id, cancellationToken);

            var entity = await db.Conversations.FirstOrDefaultAsync(e => e.Id == conversation.Id, cancellationToken);
            if (entity is null)
            {
                return 0;
            }

            var moving = conversation.ProjectId != entity.ProjectId;
            if (moving && entity.ProjectId is { } from && conversation.ProjectId is { } to)
            {
                // Both, in one order, so two chats swapping projects can't deadlock.
                foreach (var projectToLock in new[] { from, to }.Order())
                {
                    await db.LockProjectAsync(projectToLock, cancellationToken);
                }
            }

            // The caller's access was checked before this transaction; it can have changed since.
            if (!await db.IsConversationOwnerAsync(entity.ProjectId, entity.UserKey, actingUserKey, cancellationToken))
            {
                throw new InvalidOperationException($"Conversation '{conversation.Id}' was not found for the acting user.");
            }

            // Only the starter takes a chat out of its project, not whoever is standing in for them.
            if (moving && actingUserKey != entity.UserKey)
            {
                throw new AIConversationMoveForbiddenException(conversation.Id);
            }

            reconcile(await BuildStoredAsync(db, entity, cancellationToken));

            if (conversation.ProjectId is { } projectId && projectId != entity.ProjectId)
            {
                await EnsureProjectMemberAsync(db, projectId, entity.UserKey, cancellationToken);
            }

            entity.Title = conversation.Title;
            entity.ProjectId = conversation.ProjectId;
            entity.ProfileId = conversation.ProfileId;
            entity.AgentIdOrAlias = conversation.AgentIdOrAlias;
            entity.Contexts = AttachedContextsJson.Serialize(conversation.ContextIds, conversation.ContextAddedBy, entity.Contexts);

            var state = await db.UserStates.FindAsync([conversation.Id, actingUserKey], cancellationToken);
            var seenArchived = entity.IsArchived || state?.IsArchived == true;
            bool? archivedForActingUser = null;
            if (conversation.KeepsStoredArchive)
            {
                conversation.IsArchived = seenArchived;
            }
            else if (conversation.IsArchived != seenArchived)
            {
                entity.IsArchived = conversation.IsArchived;
                archivedForActingUser = conversation.IsArchived ? null : false;
            }

            await ReconcileResourcesAsync(db, conversation, cancellationToken);

            // Asked before the acting user's own row is touched: that changes nothing others see.
            if (db.ChangeTracker.HasChanges())
            {
                entity.DateModified = DateTime.UtcNow;
                entity.Version++;
            }

            ApplyUserState(db, state, conversation.Id, actingUserKey, conversation.IsPinned, archivedForActingUser);
            conversation.IsArchivedForEveryone = entity.IsArchived;
            moved = moving;

            return await db.SaveChangesAsync(cancellationToken);
        });
        scope.Complete();
        return moved;
    }

    public async Task<AIConversation?> UpdateAttachmentsAsync(
        Guid id,
        Guid actingUserKey,
        Action<AIConversation, bool> apply,
        CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var updated = await scope.ExecuteWithContextAsync(async db =>
        {
            await db.BeginWriteAsync<AIConversationEntity>(cancellationToken);
            await db.LockConversationAsync(id, cancellationToken);

            var entity = await db.Conversations.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
            if (entity is null)
            {
                return null;
            }

            // The caller's access was checked before this transaction; they can have been removed since.
            var isOwner = await db.IsConversationOwnerAsync(entity.ProjectId, entity.UserKey, actingUserKey, cancellationToken);
            if (!isOwner && !await db.IsCollaboratorAsync(id, entity.ProjectId, actingUserKey, cancellationToken))
            {
                return null;
            }

            var conversation = await BuildStoredAsync(db, entity, cancellationToken);
            apply(conversation, isOwner);

            entity.Contexts = AttachedContextsJson.Serialize(conversation.ContextIds, conversation.ContextAddedBy, entity.Contexts);
            entity.DateModified = conversation.DateModified = DateTime.UtcNow;
            entity.Version++;
            conversation.Version = entity.Version;

            await ReconcileResourcesAsync(db, conversation, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            conversation.HasActiveShares = await db.ConversationShares
                .AnyAsync(s => s.ConversationId == id && s.DateRevoked == null, cancellationToken);
            return conversation;
        });
        scope.Complete();
        return updated;
    }

    // The service checked this before the transaction; the user can have been removed, or the project
    // deleted, since. Holding the project row also keeps a delete from missing this conversation.
    private static async Task EnsureProjectMemberAsync(
        UmbracoAIConversationsDbContext db,
        Guid projectId,
        Guid userKey,
        CancellationToken cancellationToken)
    {
        if (!await db.IsProjectCollaboratorAsync(projectId, userKey, cancellationToken))
        {
            throw new AIProjectUnavailableException(projectId);
        }
    }

    private async Task<AIConversation> BuildStoredAsync(
        UmbracoAIConversationsDbContext db,
        AIConversationEntity entity,
        CancellationToken cancellationToken)
    {
        var resources = await db.ConversationResources.AsNoTracking()
            .Where(r => r.ConversationId == entity.Id)
            .ToListAsync(cancellationToken);
        return _factory.BuildDomain(entity, resources);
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

    public async Task<AIConversationUserState?> GetUserStateAsync(
        Guid conversationId,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var state = await scope.ExecuteWithContextAsync(async db => await db.UserStates.AsNoTracking()
            .Where(u => u.ConversationId == conversationId && u.UserKey == userKey)
            .Select(u => new AIConversationUserState(u.IsPinned, u.IsArchived))
            .FirstOrDefaultAsync(cancellationToken));
        scope.Complete();
        return state;
    }

    public async Task SetUserStateAsync(
        Guid conversationId,
        Guid userKey,
        bool? isPinned = null,
        bool? isArchived = null,
        CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        await scope.ExecuteWithContextAsync(async db =>
        {
            await db.BeginWriteAsync<AIConversationUserStateEntity>(cancellationToken);
            // Held until the commit, so two writes by one user can't both find no row and both add one.
            await db.LockConversationAsync(conversationId, cancellationToken);

            if (!await db.Conversations.AnyAsync(c => c.Id == conversationId, cancellationToken))
            {
                return 0;
            }

            var state = await db.UserStates.FindAsync([conversationId, userKey], cancellationToken);
            ApplyUserState(db, state, conversationId, userKey, isPinned, isArchived);
            return await db.SaveChangesAsync(cancellationToken);
        });
        scope.Complete();
    }

    public async Task DeleteUserStatesAsync(Guid userKey, CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        await scope.ExecuteWithContextAsync(async db =>
            await db.UserStates.Where(u => u.UserKey == userKey).ExecuteDeleteAsync(cancellationToken));
        scope.Complete();
    }

    public async Task<bool> SetArchivedForEveryoneAsync(
        Guid conversationId,
        Guid actingUserKey,
        bool isArchived,
        CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var done = await scope.ExecuteWithContextAsync(async db =>
        {
            await db.BeginWriteAsync<AIConversationEntity>(cancellationToken);
            await db.LockConversationAsync(conversationId, cancellationToken);

            var entity = await db.Conversations.FirstOrDefaultAsync(e => e.Id == conversationId, cancellationToken);
            if (entity is null
                || !await db.IsConversationOwnerAsync(entity.ProjectId, entity.UserKey, actingUserKey, cancellationToken))
            {
                return false;
            }

            if (entity.IsArchived != isArchived)
            {
                entity.IsArchived = isArchived;
                entity.DateModified = DateTime.UtcNow;
                entity.Version++;
            }

            if (!isArchived)
            {
                var state = await db.UserStates.FindAsync([conversationId, actingUserKey], cancellationToken);
                ApplyUserState(db, state, conversationId, actingUserKey, isPinned: null, isArchived: false);
            }

            await db.SaveChangesAsync(cancellationToken);
            return true;
        });
        scope.Complete();
        return done;
    }

    // Changes only what is given on the user's row, adding it when needed and dropping it when nothing is left.
    private static void ApplyUserState(
        UmbracoAIConversationsDbContext db,
        AIConversationUserStateEntity? state,
        Guid conversationId,
        Guid userKey,
        bool? isPinned,
        bool? isArchived)
    {
        var pinned = isPinned ?? state?.IsPinned ?? false;
        var archived = isArchived ?? state?.IsArchived ?? false;

        if (!pinned && !archived)
        {
            if (state is not null)
            {
                db.UserStates.Remove(state);
            }

            return;
        }

        if (state is null)
        {
            state = new AIConversationUserStateEntity { ConversationId = conversationId, UserKey = userKey };
            db.UserStates.Add(state);
        }

        state.IsPinned = pinned;
        state.IsArchived = archived;
    }

    public async Task<bool> DeleteAsync(Guid id, Guid actingUserKey, CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var deleted = await scope.ExecuteWithContextAsync(async db =>
        {
            await db.BeginWriteAsync<AIConversationEntity>(cancellationToken);
            await db.LockConversationAsync(id, cancellationToken);

            var entity = await db.Conversations.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
            if (entity is not null
                && await db.IsConversationOwnerAsync(entity.ProjectId, entity.UserKey, actingUserKey, cancellationToken))
            {
                db.Conversations.Remove(entity); // messages cascade-delete
                await db.SaveChangesAsync(cancellationToken);
                return true;
            }

            return false;
        });
        scope.Complete();
        return deleted;
    }

    public async Task<string?> GetSessionStateJsonAsync(Guid id, CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var json = await scope.ExecuteWithContextAsync(async db =>
            await db.Conversations.AsNoTracking()
                .Where(e => e.Id == id)
                .Select(e => e.SessionStateJson)
                .FirstOrDefaultAsync(cancellationToken));
        scope.Complete();
        return json;
    }

    public async Task UpdateSessionStateJsonAsync(Guid id, Func<string?, Guid, string?> update, CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        await scope.ExecuteWithContextAsync(async db =>
        {
            await db.BeginWriteAsync<AIConversationEntity>(cancellationToken);
            // Each sender replaces their own part of the one blob, so two saves must not read the same one.
            await db.LockConversationAsync(id, cancellationToken);

            var entity = await db.Conversations.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
            if (entity is null)
            {
                return 0;
            }

            entity.SessionStateJson = update(entity.SessionStateJson, entity.UserKey);
            return await db.SaveChangesAsync(cancellationToken);
        });
        scope.Complete();
    }

    // --- Messages ---

    public async Task<IReadOnlyList<AIMessage>> GetMessagesAsync(Guid conversationId, CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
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
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var text = await scope.ExecuteWithContextAsync(async db =>
            (await LastUserMessageAsync(db, conversationId, cancellationToken))?.ContentText);
        scope.Complete();
        return text;
    }

    public async Task<Guid?> GetLastAssistantAgentIdAsync(Guid conversationId, CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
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
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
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

        // Checked here so no path can save one: a user message with no sender reads as the owner's.
        if (messages.Any(m => m.Role == UserRole && m.SenderUserKey is null))
        {
            throw new ArgumentException("A user message must have a sender.", nameof(messages));
        }

        // Server-assigned sequence with retry-on-conflict (interrogation B1): a concurrent writer may
        // grab the same next sequence, tripping the unique (ConversationId, Sequence) index. Re-read the
        // max and retry so the streamed response is never lost.
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
                await scope.ExecuteWithContextAsync(async db =>
                {
                    await db.BeginWriteAsync<AIMessageEntity>(cancellationToken);
                    // Before the inserts: their foreign key check also holds the row, which can deadlock a hand-over.
                    await db.LockConversationAsync(conversationId, cancellationToken);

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
                break;
            }
            catch (DbUpdateException) when (attempt < MaxAppendRetries)
            {
                // Concurrent writer claimed our sequence — loop to re-read max and retry.
            }
        }

        // Whoever asked can have lost their place while the run was going.
        if (messages.Any(m => m.ContentJson.Contains(AIToolApprovals.ContentMarker, StringComparison.Ordinal)))
        {
            await _scopeProvider.CloseUnanswerableApprovalsAsync(conversationId, _logger);
        }
    }

    public async Task<IReadOnlyCollection<string>> CloseApprovalRequestsAsync(
        Guid conversationId,
        IReadOnlyDictionary<string, AIToolApprovalClosure> closures,
        CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var closed = await scope.ExecuteWithContextAsync(async db =>
        {
            await db.BeginWriteAsync<AIMessageEntity>(cancellationToken);
            await db.LockConversationAsync(conversationId, cancellationToken);
            return await db.CloseApprovalsAsync(conversationId, closures, cancellationToken);
        });
        scope.Complete();
        return closed;
    }

    public async Task<IReadOnlyCollection<AIOpenApproval>> GetOpenApprovalsAsync(
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var open = await scope.ExecuteWithContextAsync(db => db.GetOpenApprovalsAsync(conversationId, cancellationToken));
        scope.Complete();
        return open;
    }

    public Task CloseApprovalRequestsOfUserAsync(Guid userKey, CancellationToken cancellationToken = default)
        => _scopeProvider.CloseApprovalsOfUserAsync(userKey, _logger);

    public async Task DeleteMessagesFromAsync(Guid conversationId, int fromSequence, CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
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

        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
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

    public async Task<int> DeleteMessagesAfterLastUserMessageAsync(
        Guid conversationId,
        Guid actingUserKey,
        CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<UmbracoAIConversationsDbContext> scope = _scopeProvider.CreateScope();
        var deleted = await scope.ExecuteWithContextAsync(async db =>
        {
            await db.BeginWriteAsync<AIMessageEntity>(cancellationToken);
            await db.LockConversationAsync(conversationId, cancellationToken);

            // The caller's access was checked before this transaction; it can have changed since.
            var chat = await db.Conversations.AsNoTracking()
                .Where(c => c.Id == conversationId)
                .Select(c => new { c.UserKey, c.ProjectId })
                .FirstOrDefaultAsync(cancellationToken);
            var isOwner = chat is not null
                && await db.IsConversationOwnerAsync(chat.ProjectId, chat.UserKey, actingUserKey, cancellationToken);
            if (chat is null
                || (!isOwner && !await db.IsCollaboratorAsync(conversationId, chat.ProjectId, actingUserKey, cancellationToken)))
            {
                throw new InvalidOperationException($"Conversation '{conversationId}' was not found for the acting user.");
            }

            // A collaborator only redoes their own turn.
            if (!isOwner && await LastUserSenderAsync(db, conversationId, cancellationToken) != actingUserKey)
            {
                throw new AIConversationTruncateForbiddenException(conversationId);
            }

            var lastUserSequence = (await LastUserMessageAsync(db, conversationId, cancellationToken))?.Sequence;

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
}
