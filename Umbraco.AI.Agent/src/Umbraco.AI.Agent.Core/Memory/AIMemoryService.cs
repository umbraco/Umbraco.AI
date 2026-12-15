using Umbraco.AI.Agent.Core.Agents;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;

namespace Umbraco.AI.Agent.Core.Memory;

/// <inheritdoc />
internal sealed class AIMemoryService : IAIMemoryService
{
    private static readonly TimeSpan _retention = TimeSpan.FromDays(AIMemoryLimits.RetentionDays);

    private readonly IAIMemoryRepository _repository;
    private readonly AIMemorySpaceResolverCollection _resolvers;
    private readonly IAIEffectiveMemoryResolver _effectiveMemoryResolver;
    private readonly IEventAggregator _eventAggregator;
    private readonly AIMemorySaveCheckCollection _saveChecks;

    public AIMemoryService(
        IAIMemoryRepository repository,
        AIMemorySpaceResolverCollection resolvers,
        IAIEffectiveMemoryResolver effectiveMemoryResolver,
        IEventAggregator eventAggregator,
        AIMemorySaveCheckCollection saveChecks)
    {
        _repository = repository;
        _resolvers = resolvers;
        _effectiveMemoryResolver = effectiveMemoryResolver;
        _eventAggregator = eventAggregator;
        _saveChecks = saveChecks;
    }

    /// <inheritdoc />
    public async Task<Attempt<IReadOnlyList<AIMemory>?, AIMemoryOperationStatus>> ListMemoriesAsync(
        AIMemorySpace space,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        if (!await HasAccessAsync(space, userKey, write: false, cancellationToken))
        {
            return Attempt<IReadOnlyList<AIMemory>?, AIMemoryOperationStatus>.Fail(AIMemoryOperationStatus.NotFound);
        }

        // A held memory is for the saver to Keep or Discard, so only someone who can change the space sees it.
        var canSeeHeld = await HasAccessAsync(space, userKey, write: true, cancellationToken);
        var rows = await ReadSpaceAsync(space, DateTime.UtcNow, cancellationToken);
        IReadOnlyList<AIMemory> listed = rows
            .Where(m => m.Status == AIMemoryStatus.Active || (canSeeHeld && m.Status == AIMemoryStatus.Held))
            .ToList();

        return Attempt<IReadOnlyList<AIMemory>?, AIMemoryOperationStatus>.Succeed(AIMemoryOperationStatus.Success, listed);
    }

    /// <inheritdoc />
    public async Task<Attempt<AIMemory?, AIMemoryOperationStatus>> GetMemoryAsync(
        Guid id,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        var (memory, status) = await LoadAsync(id, userKey, write: false, DateTime.UtcNow, cancellationToken);
        if (memory is null)
        {
            return Fail(status);
        }

        // Read-only users never see a held memory, not even by id.
        if (memory.Status == AIMemoryStatus.Held
            && !await HasAccessAsync(SpaceOf(memory), userKey, write: true, cancellationToken))
        {
            return Fail(AIMemoryOperationStatus.NotFound);
        }

        return Succeed(memory);
    }

    /// <inheritdoc />
    public async Task<Attempt<AIMemory?, AIMemoryOperationStatus>> SaveMemoryAsync(
        AIMemorySaveRequest request,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        var space = request.Space;
        if (!await HasAccessAsync(space, userKey, write: true, cancellationToken))
        {
            return Fail(AIMemoryOperationStatus.NotFound);
        }

        var invalid = ValidateText(request.Text) ?? ValidateSpace(space);
        if (invalid is not null)
        {
            return Fail(invalid.Value);
        }

        if (request.Kind == AIMemoryKind.Lesson && space.SpaceType == AIMemorySpaceTypes.User)
        {
            return Fail(AIMemoryOperationStatus.LessonInAboutYou);
        }

        var now = DateTime.UtcNow;
        var rows = await ReadSpaceAsync(space, now, cancellationToken);

        var replaced = FindReplaced(rows, request.Replaces);
        if (replaced is null)
        {
            return Fail(AIMemoryOperationStatus.InvalidReplaces);
        }

        var held = request.HoldReason is not null;

        // A merge counts as one memory: the ones it replaces stop counting at once. A held save never
        // fills the layer, and so isn't checked until it is kept.
        if (!held && CountActive(rows) - replaced.Count + 1 > AIMemoryLimits.MaxActiveIn(space.SpaceType))
        {
            return Fail(AIMemoryOperationStatus.Full);
        }

        var memory = new AIMemory
        {
            Id = Guid.NewGuid(),
            SpaceType = space.SpaceType,
            SpaceKey = space.SpaceKey,
            AgentId = space.AgentId,
            Text = request.Text.Trim(),
            Kind = request.Kind,
            Status = held ? AIMemoryStatus.Held : AIMemoryStatus.Active,
            HoldReason = request.HoldReason,
            ExpiresAt = request.ExpiresAt,
            LastConfirmedAt = now,
            CreatedByUserKey = userKey,
            DateCreated = now,
            DateModified = now
        };

        var messages = new EventMessages();
        var saving = new AIMemorySavingNotification(memory, messages);
        await _eventAggregator.PublishAsync(saving, cancellationToken);
        if (saving.Cancel)
        {
            return Fail(AIMemoryOperationStatus.Cancelled);
        }

        await _repository.AddAsync(memory, cancellationToken);

        // An active save retires what it replaces. A held one only marks them, so a poisoned save can't
        // wipe out clean memories before someone keeps it: they stay active, linked to the held memory.
        foreach (var original in replaced)
        {
            original.ReplacedById = memory.Id;
            if (!held)
            {
                original.Status = AIMemoryStatus.Replaced;
                original.DateModified = now;
            }

            await _repository.UpdateAsync(original, cancellationToken);
        }

        await PublishSavedAsync(memory, messages, saving, cancellationToken);
        return Succeed(memory);
    }

    /// <inheritdoc />
    public async Task<Attempt<AIMemory?, AIMemoryOperationStatus>> UpdateMemoryAsync(
        Guid id,
        string text,
        DateTime? expiresAt,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var (existing, status) = await LoadAsync(id, userKey, write: true, now, cancellationToken);
        if (existing is null || existing.Status is not (AIMemoryStatus.Active or AIMemoryStatus.Held))
        {
            return Fail(existing is null ? status : AIMemoryOperationStatus.NotFound);
        }

        var invalid = ValidateText(text);
        if (invalid is not null)
        {
            return Fail(invalid.Value);
        }

        // A person typing has no outside content, so what the checks can still refuse is a secret, or what
        // the Decision check refuses. A "held" answer is for text from outside content, so it doesn't stop
        // a person's own edit.
        var trimmed = text.Trim();
        var check = await _saveChecks.CheckSaveAsync(
            new AIMemorySaveCheckContext(trimmed, SpaceOf(existing), AIMemoryOutsideContent.None, trimmed),
            cancellationToken);
        if (check.Outcome == AIMemorySaveCheckOutcome.NotSaved)
        {
            return Fail(check.Reason == AIMemoryHoldReasons.Secret
                ? AIMemoryOperationStatus.SecretRefused
                : AIMemoryOperationStatus.SaveRefused);
        }

        var memory = Copy(existing);
        memory.Text = trimmed;
        memory.ExpiresAt = expiresAt;
        memory.LastConfirmedAt = now;
        memory.DateModified = now;

        return await SaveChangeAsync(memory, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Attempt<AIMemory?, AIMemoryOperationStatus>> MoveMemoryAsync(
        Guid id,
        AIMemorySpace target,
        AIAgentMemoryMode agentMode,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var (existing, status) = await LoadAsync(id, userKey, write: true, now, cancellationToken);
        if (existing is null)
        {
            return Fail(status);
        }

        if (existing.Status == AIMemoryStatus.Held)
        {
            return Fail(AIMemoryOperationStatus.MemoryHeld);
        }

        if (existing.Status != AIMemoryStatus.Active || !await HasAccessAsync(target, userKey, write: true, cancellationToken))
        {
            return Fail(AIMemoryOperationStatus.NotFound);
        }

        var invalid = ValidateSpace(target);
        if (invalid is not null)
        {
            return Fail(invalid.Value);
        }

        if (target.SpaceType == AIMemorySpaceTypes.UserAgent && agentMode == AIAgentMemoryMode.Off)
        {
            return Fail(AIMemoryOperationStatus.AgentMemoryOff);
        }

        if (target.SpaceType == AIMemorySpaceTypes.User)
        {
            if (existing.Kind == AIMemoryKind.Lesson)
            {
                return Fail(AIMemoryOperationStatus.LessonInAboutYou);
            }

            var effective = await _effectiveMemoryResolver.ResolveAsync(agentMode, userKey, cancellationToken);
            if (!effective.UsesAboutYou)
            {
                return Fail(AIMemoryOperationStatus.AboutYouNotAllowed);
            }
        }

        var targetRows = await ReadSpaceAsync(target, now, cancellationToken);
        if (CountActive(targetRows, except: id) + 1 > AIMemoryLimits.MaxActiveIn(target.SpaceType))
        {
            return Fail(AIMemoryOperationStatus.Full);
        }

        var memory = Copy(existing);
        memory.SpaceType = target.SpaceType;
        memory.SpaceKey = target.SpaceKey;
        memory.AgentId = target.AgentId;
        memory.DateModified = now;

        // If it was waiting under a held memory, that merge no longer reaches it.
        memory.ReplacedById = null;

        var messages = new EventMessages();
        var saving = new AIMemorySavingNotification(memory, messages);
        await _eventAggregator.PublishAsync(saving, cancellationToken);
        if (saving.Cancel)
        {
            return Fail(AIMemoryOperationStatus.Cancelled);
        }

        // What this memory replaced stays in the layer it left. Drop the links so deleting this memory
        // never brings those rows back into a layer they aren't in.
        var sourceRows = await _repository.GetBySpaceAsync(SpaceOf(existing), cancellationToken);
        foreach (var original in sourceRows.Where(m => m.ReplacedById == id))
        {
            original.ReplacedById = null;
            await _repository.UpdateAsync(original, cancellationToken);
        }

        await _repository.UpdateAsync(memory, cancellationToken);
        await PublishSavedAsync(memory, messages, saving, cancellationToken);
        return Succeed(memory);
    }

    /// <inheritdoc />
    public async Task<Attempt<AIMemory?, AIMemoryOperationStatus>> KeepMemoryAsync(
        Guid id,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var (existing, status) = await LoadAsync(id, userKey, write: true, now, cancellationToken);
        if (existing is null || existing.Status != AIMemoryStatus.Held)
        {
            return Fail(existing is null ? status : AIMemoryOperationStatus.NotFound);
        }

        var rows = await ReadSpaceAsync(SpaceOf(existing), now, cancellationToken);
        var pending = rows.Where(m => m.Status == AIMemoryStatus.Active && m.ReplacedById == id).ToList();
        if (CountActive(rows) - pending.Count + 1 > AIMemoryLimits.MaxActiveIn(existing.SpaceType))
        {
            return Fail(AIMemoryOperationStatus.Full);
        }

        var memory = Copy(existing);
        memory.Status = AIMemoryStatus.Active;
        memory.HoldReason = null;
        memory.LastConfirmedAt = now;
        memory.DateModified = now;

        return await SaveChangeAsync(memory, cancellationToken, async () =>
        {
            foreach (var original in pending)
            {
                original.Status = AIMemoryStatus.Replaced;
                original.DateModified = now;
                await _repository.UpdateAsync(original, cancellationToken);
            }
        });
    }

    /// <inheritdoc />
    public async Task<Attempt<AIMemory?, AIMemoryOperationStatus>> ForgetMemoryAsync(
        Guid id,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var (existing, status) = await LoadAsync(id, userKey, write: true, now, cancellationToken);
        if (existing is null || existing.Status != AIMemoryStatus.Active)
        {
            return Fail(existing is null ? status : AIMemoryOperationStatus.NotFound);
        }

        var memory = Copy(existing);
        memory.Status = AIMemoryStatus.Forgotten;
        memory.DateModified = now;

        return await SaveChangeAsync(memory, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Attempt<AIMemory?, AIMemoryOperationStatus>> RestoreMemoryAsync(
        Guid id,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var (existing, status) = await LoadAsync(id, userKey, write: true, now, cancellationToken);
        if (existing is null || existing.Status != AIMemoryStatus.Forgotten)
        {
            return Fail(existing is null ? status : AIMemoryOperationStatus.NotFound);
        }

        var rows = await ReadSpaceAsync(SpaceOf(existing), now, cancellationToken);
        if (CountActive(rows) + 1 > AIMemoryLimits.MaxActiveIn(existing.SpaceType))
        {
            return Fail(AIMemoryOperationStatus.Full);
        }

        var memory = Copy(existing);
        memory.Status = AIMemoryStatus.Active;
        memory.DateModified = now;

        return await SaveChangeAsync(memory, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Attempt<AIMemory?, AIMemoryOperationStatus>> DeleteMemoryAsync(
        Guid id,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var (existing, status) = await LoadAsync(id, userKey, write: true, now, cancellationToken);
        if (existing is null)
        {
            return Fail(status);
        }

        // Undo: what this memory replaced comes back if it is still inside its 7 days. A held memory's
        // pending links (the originals are still active) are simply cleared.
        var rows = await ReadSpaceAsync(SpaceOf(existing), now, cancellationToken);
        var linked = rows.Where(m => m.ReplacedById == id).ToList();
        // Only an active memory's Undo brings its originals back.
        var restored = existing.Status == AIMemoryStatus.Active
            ? linked.Where(m => m.Status == AIMemoryStatus.Replaced).ToList()
            : [];
        if (restored.Count > 0
            && CountActive(rows, except: id) + restored.Count > AIMemoryLimits.MaxActiveIn(existing.SpaceType))
        {
            return Fail(AIMemoryOperationStatus.Full);
        }

        var messages = new EventMessages();
        var deleting = new AIMemoryDeletingNotification(existing.Id, messages);
        await _eventAggregator.PublishAsync(deleting, cancellationToken);
        if (deleting.Cancel)
        {
            return Fail(AIMemoryOperationStatus.Cancelled);
        }

        foreach (var original in linked)
        {
            original.ReplacedById = null;
            if (restored.Contains(original))
            {
                original.Status = AIMemoryStatus.Active;
                original.DateModified = now;
            }

            await _repository.UpdateAsync(original, cancellationToken);
        }

        await _repository.DeleteAsync(id, cancellationToken);

        var deleted = new AIMemoryDeletedNotification(existing.Id, messages).WithStateFrom(deleting);
        await _eventAggregator.PublishAsync(deleted, cancellationToken);
        return Succeed(existing);
    }

    /// <inheritdoc />
    public Task<int> DeleteMemoriesBySpaceAsync(AIMemorySpace space, CancellationToken cancellationToken = default)
        => _repository.DeleteBySpaceAsync(space, cancellationToken);

    /// <inheritdoc />
    public async Task<int> DeleteMemoriesByUserAsync(Guid userKey, CancellationToken cancellationToken = default)
        => await _repository.DeleteBySpaceKeyAsync(AIMemorySpaceTypes.User, userKey, cancellationToken)
           + await _repository.DeleteBySpaceKeyAsync(AIMemorySpaceTypes.UserAgent, userKey, cancellationToken);

    /// <inheritdoc />
    public Task<bool> GetPersonalMemorySwitchAsync(Guid userKey, CancellationToken cancellationToken = default)
        => _effectiveMemoryResolver.ResolvePersonalSwitchAsync(userKey, cancellationToken);

    /// <inheritdoc />
    public async Task<Attempt<AIMemoryOperationStatus>> SetPersonalMemorySwitchAsync(
        Guid userKey,
        bool enabled,
        CancellationToken cancellationToken = default)
    {
        var status = await _effectiveMemoryResolver.SetPersonalSwitchAsync(userKey, enabled, cancellationToken);
        return status == AIMemoryOperationStatus.Success
            ? Attempt.Succeed(status)
            : Attempt.Fail(status);
    }

    /// <inheritdoc />
    public Task<int> DeleteMemoriesByAgentAsync(Guid agentId, CancellationToken cancellationToken = default)
        => _repository.DeleteByAgentAsync(AIMemorySpaceTypes.UserAgent, agentId, cancellationToken);

    /// <summary>
    /// Publishes saving, writes the changed memory (and any side effects), then publishes saved.
    /// </summary>
    private async Task<Attempt<AIMemory?, AIMemoryOperationStatus>> SaveChangeAsync(
        AIMemory memory,
        CancellationToken cancellationToken,
        Func<Task>? sideEffects = null)
    {
        var messages = new EventMessages();
        var saving = new AIMemorySavingNotification(memory, messages);
        await _eventAggregator.PublishAsync(saving, cancellationToken);
        if (saving.Cancel)
        {
            return Fail(AIMemoryOperationStatus.Cancelled);
        }

        await _repository.UpdateAsync(memory, cancellationToken);
        if (sideEffects is not null)
        {
            await sideEffects();
        }

        await PublishSavedAsync(memory, messages, saving, cancellationToken);
        return Succeed(memory);
    }

    private Task PublishSavedAsync(
        AIMemory memory,
        EventMessages messages,
        AIMemorySavingNotification saving,
        CancellationToken cancellationToken)
        => _eventAggregator.PublishAsync(new AIMemorySavedNotification(memory, messages).WithStateFrom(saving), cancellationToken);

    /// <summary>
    /// Loads a memory that is still inside its life and that the user may read (or change). A row that has
    /// run out is deleted and reads as not found.
    /// </summary>
    private async Task<(AIMemory? Memory, AIMemoryOperationStatus Status)> LoadAsync(
        Guid id,
        Guid userKey,
        bool write,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var memory = await _repository.GetByIdAsync(id, cancellationToken);
        if (memory is null)
        {
            return (null, AIMemoryOperationStatus.NotFound);
        }

        if (IsGone(memory, now))
        {
            // Purge through the space read, so links to a held row that goes are cleared too.
            await ReadSpaceAsync(SpaceOf(memory), now, cancellationToken);
            return (null, AIMemoryOperationStatus.NotFound);
        }

        return await HasAccessAsync(SpaceOf(memory), userKey, write, cancellationToken)
            ? (memory, AIMemoryOperationStatus.Success)
            : (null, AIMemoryOperationStatus.NotFound);
    }

    /// <summary>
    /// Reads every memory in a space, first deleting the ones that ran out.
    /// </summary>
    private async Task<List<AIMemory>> ReadSpaceAsync(AIMemorySpace space, DateTime now, CancellationToken cancellationToken)
    {
        var rows = await _repository.GetBySpaceAsync(space, cancellationToken);
        var gone = rows.Where(m => IsGone(m, now)).ToList();
        if (gone.Count == 0)
        {
            return rows.ToList();
        }

        // The repository clears expired, replaced and forgotten rows in one statement; held ones are
        // deleted one by one.
        await _repository.DeleteStaleAsync(space, now, now - _retention, cancellationToken);
        foreach (var held in gone.Where(m => m.Status == AIMemoryStatus.Held && !IsExpired(m, now)))
        {
            await _repository.DeleteAsync(held.Id, cancellationToken);
        }

        // An original that was waiting under a held memory that is now gone stays active and unlinked.
        var goneIds = gone.Select(m => m.Id).ToHashSet();
        var remaining = rows.Except(gone).ToList();
        foreach (var waiting in remaining.Where(m => m.ReplacedById is { } by && goneIds.Contains(by) && m.Status == AIMemoryStatus.Active))
        {
            waiting.ReplacedById = null;
            await _repository.UpdateAsync(waiting, cancellationToken);
        }

        return remaining;
    }

    private async Task<bool> HasAccessAsync(AIMemorySpace space, Guid userKey, bool write, CancellationToken cancellationToken)
    {
        var owner = _resolvers.FindOwner(space.SpaceType);
        if (owner is null)
        {
            return false;
        }

        return write
            ? await owner.CanWriteSpaceAsync(space, userKey, cancellationToken)
            : await owner.CanReadSpaceAsync(space, userKey, cancellationToken);
    }

    /// <summary>
    /// Finds the active memories a save replaces, or <c>null</c> when the list is too long or names one
    /// that isn't an active, unclaimed memory in the same space.
    /// </summary>
    private static List<AIMemory>? FindReplaced(List<AIMemory> rows, IReadOnlyCollection<Guid> replaces)
    {
        var ids = replaces.Distinct().ToList();
        if (ids.Count > AIMemoryLimits.MaxReplaces)
        {
            return null;
        }

        // An original already waiting under another held memory can't be claimed a second time.
        var found = rows.Where(m => m.Status == AIMemoryStatus.Active && m.ReplacedById is null && ids.Contains(m.Id)).ToList();
        return found.Count == ids.Count ? found : null;
    }

    private static AIMemoryOperationStatus? ValidateText(string text)
    {
        var trimmed = text.Trim();
        if (trimmed.Length == 0)
        {
            return AIMemoryOperationStatus.EmptyText;
        }

        return trimmed.Length > AIMemoryLimits.MaxTextLength ? AIMemoryOperationStatus.TextTooLong : null;
    }

    // "About you" has no agent and "you + this agent" always has one; other space types are the resolver's call.
    private static AIMemoryOperationStatus? ValidateSpace(AIMemorySpace space)
        => (space.SpaceType == AIMemorySpaceTypes.User && space.AgentId is not null)
           || (space.SpaceType == AIMemorySpaceTypes.UserAgent && space.AgentId is null)
            ? AIMemoryOperationStatus.InvalidSpace
            : null;

    private static int CountActive(IEnumerable<AIMemory> rows, Guid? except = null)
        => rows.Count(m => m.Status == AIMemoryStatus.Active && m.Id != except);

    private static bool IsExpired(AIMemory memory, DateTime now)
        => memory.ExpiresAt is { } expiresAt && expiresAt <= now;

    // Mirrors the repository's stale rule, plus held rows, which expire 7 days after saving unless kept.
    private static bool IsGone(AIMemory memory, DateTime now)
        => IsExpired(memory, now)
           || (memory.Status != AIMemoryStatus.Active && memory.DateModified < now - _retention);

    private static AIMemorySpace SpaceOf(AIMemory memory)
        => new(memory.SpaceType, memory.SpaceKey, memory.AgentId);

    // Changes go on a copy, so a cancelled save leaves the stored memory as it was.
    private static AIMemory Copy(AIMemory memory) => new()
    {
        Id = memory.Id,
        SpaceType = memory.SpaceType,
        SpaceKey = memory.SpaceKey,
        AgentId = memory.AgentId,
        Text = memory.Text,
        Kind = memory.Kind,
        Status = memory.Status,
        HoldReason = memory.HoldReason,
        ReplacedById = memory.ReplacedById,
        ExpiresAt = memory.ExpiresAt,
        LastConfirmedAt = memory.LastConfirmedAt,
        CreatedByUserKey = memory.CreatedByUserKey,
        DateCreated = memory.DateCreated,
        DateModified = memory.DateModified
    };

    private static Attempt<AIMemory?, AIMemoryOperationStatus> Fail(AIMemoryOperationStatus status)
        => Attempt<AIMemory?, AIMemoryOperationStatus>.Fail(status);

    private static Attempt<AIMemory?, AIMemoryOperationStatus> Succeed(AIMemory memory)
        => Attempt<AIMemory?, AIMemoryOperationStatus>.Succeed(AIMemoryOperationStatus.Success, memory);
}
