using Microsoft.Extensions.Logging;

using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

/// <summary>
/// The messages waiting in each chat for the running reply to end, and whose turn it is. It only hands out
/// turns: the tab holding a message sends it as a normal run, and the run lock decides. A sender whose own
/// tool approval request is waiting gets no turn, as their message would cancel it.
/// </summary>
/// <remarks>
/// Held in this server's memory, with no SignalR backplane. It is a copy of what members' tabs hold, so after
/// a restart it fills again as they queue again.
/// </remarks>
internal sealed class CopilotWorkspaceQueues
{
    internal const string QueueChangedMethod = "queueChanged";
    internal const string YourTurnMethod = "yourTurn";

    internal const int MaxContentLength = 16_000;
    internal const int MaxItemsPerUserInChat = 10;
    internal const int MaxItemsPerChat = 50;
    internal const int MaxItemsPerUser = 50;
    internal const int MaxMissedTurns = 3;
    internal const int MaxSeenRequests = 50;
    internal const int MaxSeenRequestLength = 256;

    // Spaced a turn window apart, so more than a lock no run keeps alive takes to go stale.
    internal const int MaxRefusedTurns = 8;

    // Past this many put-off turns the sender goes behind everyone else who can.
    internal const int MaxDeferredTurns = 8;

    internal const string EmptyMessage = "A queued message needs an id and some text.";
    internal const string TooLongMessage = "A queued message can be at most 16,000 characters.";
    internal const string IdTakenMessage = "That message id is already in this queue.";
    internal const string UserInChatFullMessage = "You can queue at most 10 messages in a chat.";
    internal const string ChatFullMessage = "This chat's queue is full. It holds 50 messages.";
    internal const string UserFullMessage = "You can queue at most 50 messages across your chats.";

    /// <summary>How long an item waits for its tab to connect again before it is removed.</summary>
    internal static readonly TimeSpan ReconnectGrace = TimeSpan.FromSeconds(60);

    /// <summary>How long a turn waits for its run to start.</summary>
    internal static readonly TimeSpan TurnWindow = TimeSpan.FromSeconds(15);

    /// <summary>
    /// How often a held message is looked at again, for a request that went away with no run and no change of
    /// access, such as with its messages.
    /// </summary>
    internal static readonly TimeSpan HoldCheck = TimeSpan.FromSeconds(30);

    private const int MessageBytes = 256;

    private readonly Lock _lock = new();
    private readonly Dictionary<Guid, Chat> _chats = [];
    private readonly CopilotWorkspaceHubConnections _connections;
    private readonly ICopilotWorkspaceHubAccess _access;
    private readonly CopilotWorkspaceHubMembers _members;
    private readonly CopilotWorkspaceHubBroadcaster _broadcaster;
    private readonly IUserService _userService;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<CopilotWorkspaceQueues> _logger;
    private Task _rechecking = Task.CompletedTask;

    public CopilotWorkspaceQueues(
        CopilotWorkspaceHubConnections connections,
        ICopilotWorkspaceHubAccess access,
        CopilotWorkspaceHubMembers members,
        CopilotWorkspaceHubBroadcaster broadcaster,
        IUserService userService,
        TimeProvider timeProvider,
        ILogger<CopilotWorkspaceQueues> logger)
    {
        _connections = connections;
        _access = access;
        _members = members;
        _broadcaster = broadcaster;
        _userService = userService;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <summary>How many chats have something held for them.</summary>
    internal int ChatCount
    {
        get
        {
            lock (_lock)
            {
                return _chats.Count;
            }
        }
    }

    /// <summary>
    /// Adds a message to a chat's queue, or, for an id its user already queued there, moves it to this
    /// connection and leaves the rest as it was. The caller has checked that the user may send to the chat.
    /// </summary>
    /// <returns>Why it was refused, or <c>null</c>.</returns>
    public string? Add(Guid conversationId, Guid userKey, string userName, string connectionId, CopilotWorkspaceQueueItem request)
    {
        if (request.Id == Guid.Empty || string.IsNullOrWhiteSpace(request.Content))
        {
            return EmptyMessage;
        }

        if (request.Content.Length > MaxContentLength)
        {
            return TooLongMessage;
        }

        lock (_lock)
        {
            // Closed while its access was being checked: nothing would ever let go of the item.
            if (!_connections.IsOpen(connectionId))
            {
                return null;
            }

            _chats.TryGetValue(conversationId, out var chat);
            if (chat?.Items.Find(i => i.Id == request.Id) is { } held)
            {
                if (held.UserKey != userKey)
                {
                    return IdTakenMessage;
                }

                // Kept as first queued: what had been seen then doesn't change on reconnect.
                Rebind(conversationId, chat, held, connectionId);
                return null;
            }

            if (chat?.Items.Count(i => i.UserKey == userKey) >= MaxItemsPerUserInChat)
            {
                return UserInChatFullMessage;
            }

            if (chat?.Items.Count >= MaxItemsPerChat)
            {
                return ChatFullMessage;
            }

            if (_chats.Values.Sum(c => c.Items.Count(i => i.UserKey == userKey)) >= MaxItemsPerUser)
            {
                return UserFullMessage;
            }

            chat ??= GetOrAddChat(conversationId);
            chat.Items.Add(new Item(
                request.Id, userKey, userName, request.Content, _timeProvider.GetUtcNow(), connectionId)
            {
                Seen = (request.SeenRequests ?? [])
                    .Where(id => id is { Length: > 0 and <= MaxSeenRequestLength })
                    .Take(MaxSeenRequests)
                    .ToHashSet(StringComparer.Ordinal),
            });
            NotifyChanged(conversationId);
            Advance(conversationId, chat);
            return null;
        }
    }

    /// <summary>Takes a user's own message out of a chat's queue. Does nothing for any other id.</summary>
    public void Remove(Guid conversationId, Guid userKey, Guid itemId)
    {
        lock (_lock)
        {
            if (!_chats.TryGetValue(conversationId, out var chat)
                || chat.Items.Find(i => i.Id == itemId && i.UserKey == userKey) is not { } item)
            {
                return;
            }

            Discard(chat, item);

            // Without it, an older message with a turn out may be held again.
            if (chat.Turn is { } turn && IsHeld(chat, turn.Item))
            {
                CancelTurn(chat);
            }

            NotifyChanged(conversationId);
            Advance(conversationId, chat);
        }
    }

    /// <summary>
    /// Drops the messages of senders who may no longer send, without waiting for the check. Call it when access
    /// changes, so nobody goes on seeing them until the queue next changes.
    /// </summary>
    /// <param name="conversationId">The one chat to check, or <c>null</c> for every chat with a queue.</param>
    public void Recheck(Guid? conversationId = null)
    {
        lock (_lock)
        {
            var held = _chats
                .Where(c => conversationId is null || c.Key == conversationId)
                .SelectMany(c => c.Value.Items.Select(i => (ConversationId: c.Key, i.UserKey)))
                .Distinct()
                .ToList();
            if (held.Count == 0)
            {
                return;
            }

            var previous = _rechecking;
            using (SuppressFlow())
            {
                _rechecking = Task.Run(() => RecheckAsync(previous, held));
            }
        }
    }

    /// <summary>
    /// Keeps a closed connection's messages for <see cref="ReconnectGrace"/>, without giving them turns. Call it
    /// after the connection has been removed from the connection map.
    /// </summary>
    public void Disconnected(string connectionId)
    {
        lock (_lock)
        {
            foreach (var (conversationId, chat) in _chats)
            {
                foreach (var item in chat.Items.Where(i => i.ConnectionId == connectionId))
                {
                    item.ConnectionId = null;
                    item.Grace = StartTimer(ReconnectGrace, timer => GraceEnded(conversationId, item, timer));
                }
            }
        }
    }

    /// <summary>
    /// Records that a run holds the chat's lock. It cancels any turn given out, and takes the sender's messages
    /// it carries out of the queue.
    /// </summary>
    /// <param name="conversationId">The chat.</param>
    /// <param name="senderUserKey">Whose run it is.</param>
    /// <param name="messageIds">The AG-UI ids of the user messages the run was sent with.</param>
    public CopilotWorkspaceQueuedRun Start(Guid conversationId, Guid senderUserKey, IReadOnlyCollection<Guid> messageIds)
    {
        var run = new CopilotWorkspaceQueuedRun(this, conversationId, senderUserKey, Guid.NewGuid().ToString());

        lock (_lock)
        {
            var chat = GetOrAddChat(conversationId);
            chat.Run = new Run(run.RunId, senderUserKey);
            CancelTurn(chat);
            CancelRetry(chat);
            chat.Passed.Clear();
            chat.Items.ForEach(i => i.Refusals = 0);

            // Their own run is past whatever their tab was putting turns off for.
            foreach (var item in chat.Items.Where(i => i.UserKey == senderUserKey))
            {
                CancelPutOff(item);
                item.Deferrals = 0;
            }
            chat.Changes++;
            CancelHoldCheck(chat);

            var held = HeldIds(chat);
            // Their own run may answer or cancel their request, so what was read about it no longer counts.
            if (chat.Askers?.ContainsKey(senderUserKey) == true)
            {
                chat.Askers = null;
            }

            var sent = chat.Items.Where(i => i.UserKey == senderUserKey && messageIds.Contains(i.Id)).ToList();
            foreach (var item in sent)
            {
                Discard(chat, item);
            }

            if (sent.Count > 0 || !held.SetEquals(HeldIds(chat)))
            {
                NotifyChanged(conversationId);
            }
        }

        return run;
    }

    /// <summary>
    /// Records that a send found the chat's lock held. If it was the message whose turn it is, its tab did
    /// answer, so the turn isn't missed: it is given again a <see cref="TurnWindow"/> later. That happens at
    /// most <see cref="MaxRefusedTurns"/> times between runs, so no message holds the turn for ever.
    /// </summary>
    /// <param name="conversationId">The chat.</param>
    /// <param name="senderUserKey">Whose send it was.</param>
    /// <param name="messageIds">The AG-UI ids of the user messages it was sent with.</param>
    public void Refused(Guid conversationId, Guid senderUserKey, IReadOnlyCollection<Guid> messageIds)
    {
        lock (_lock)
        {
            if (!_chats.TryGetValue(conversationId, out var chat)
                || chat.Turn?.Item is not { } item
                || item.UserKey != senderUserKey
                || !messageIds.Contains(item.Id)
                || item.Refusals >= MaxRefusedTurns)
            {
                return;
            }

            item.Refusals++;
            CancelTurn(chat);

            // Given again at once, it would only be refused again.
            chat.Retry = StartTimer(TurnWindow, timer => RetryDue(conversationId, chat, timer));
        }
    }

    /// <summary>
    /// Takes back a turn its tab won't use yet, as its chat still shows an approval request. Nothing is counted
    /// as missed and the requests are read again. Its sender gets no turn for a <see cref="TurnWindow"/>, while
    /// others go on; after <see cref="MaxDeferredTurns"/> they also go behind everyone else.
    /// </summary>
    public void Defer(Guid conversationId, Guid userKey, Guid itemId)
    {
        lock (_lock)
        {
            if (!_chats.TryGetValue(conversationId, out var chat)
                || chat.Turn?.Item is not { } item
                || item.Id != itemId
                || item.UserKey != userKey)
            {
                return;
            }

            CancelTurn(chat);
            item.Deferrals = Math.Min(item.Deferrals + 1, MaxDeferredTurns);
            chat.Changes++;
            chat.Askers = null;

            // Given again at once, the same tab would only put it off again. Only its sender waits for that.
            CancelPutOff(item);
            item.PutOff = StartTimer(TurnWindow, timer => PutOffDue(conversationId, item, timer));
            Advance(conversationId, chat);
        }
    }

    public void Show(CopilotWorkspaceQueuedRun run)
    {
        lock (_lock)
        {
            if (_chats.TryGetValue(run.ConversationId, out var chat) && chat.Run?.RunId == run.RunId)
            {
                chat.Run = chat.Run with { IsShown = true };
            }
        }
    }

    public void Sent(CopilotWorkspaceQueuedRun run, IReadOnlyList<CopilotWorkspaceSentMessage> messages)
    {
        lock (_lock)
        {
            if (_chats.TryGetValue(run.ConversationId, out var chat) && chat.Run?.RunId == run.RunId)
            {
                chat.Run = chat.Run with { Messages = messages };
            }
        }
    }

    public void End(CopilotWorkspaceQueuedRun run)
    {
        lock (_lock)
        {
            if (!_chats.TryGetValue(run.ConversationId, out var chat))
            {
                return;
            }

            // Only a reply that finished with nothing to answer can't have left a request behind.
            chat.Changes++;
            if (!run.AskedNothing)
            {
                chat.Askers = null;
            }

            // A run that took the lock over since has its own entry.
            if (chat.Run?.RunId == run.RunId)
            {
                chat.Run = null;
                chat.Passed.Clear();
                Advance(run.ConversationId, chat);
            }
        }
    }

    /// <summary>The chat's running reply and queue. The caller has checked that they may see them.</summary>
    public async Task<CopilotWorkspaceWatchState> GetStateAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        // No kept answers: each sender is checked now.
        var queue = await ReadAsync(conversationId, _ => Task.FromResult<bool?>(null), cancellationToken);

        Run? run;
        lock (_lock)
        {
            run = _chats.GetValueOrDefault(conversationId)?.Run;
        }

        if (run is not { IsShown: true })
        {
            return new CopilotWorkspaceWatchState(null, queue);
        }

        var sender = await _userService.GetAsync(run.UserKey);
        return new CopilotWorkspaceWatchState(
            new CopilotWorkspaceActiveRun(run.RunId, run.UserKey, sender?.Name ?? string.Empty, run.Messages), queue);
    }

    /// <summary>Completes when no access is being checked and no turn is being worked out.</summary>
    internal async Task WhenIdleAsync()
    {
        Task rechecking;
        lock (_lock)
        {
            rechecking = _rechecking;
        }

        await rechecking;

        Task advancing;
        lock (_lock)
        {
            advancing = Task.WhenAll(_chats.Values.Select(c => c.Advancing).ToList());
        }

        await advancing;
    }

    // One recheck at a time, so WhenIdleAsync covers them all.
    private async Task RecheckAsync(Task previous, IReadOnlyList<(Guid ConversationId, Guid UserKey)> held)
    {
        await previous;
        foreach (var (conversationId, userKey) in held)
        {
            try
            {
                if (await _access.GetChatMemberAsync(conversationId, userKey, CancellationToken.None) is null)
                {
                    Drop(conversationId, userKey);
                }
            }
            catch (Exception ex)
            {
                // The next read of the queue checks again.
                _logger.LogWarning(ex, "Couldn't check a queue in conversation {ConversationId}", conversationId);
            }
        }

        // A change of access can cancel a request, which lets a held message go.
        foreach (var conversationId in held.Select(h => h.ConversationId).Distinct())
        {
            lock (_lock)
            {
                if (_chats.TryGetValue(conversationId, out var chat))
                {
                    chat.Changes++;
                    Advance(conversationId, chat);
                }
            }
        }
    }

    // The queue, without the messages of senders who may no longer send to the chat, which are dropped. The list
    // is taken after the last check, so it is never older than the call that asked for it.
    private async Task<IReadOnlyList<CopilotWorkspaceQueuedMessage>> ReadAsync(
        Guid conversationId,
        Func<Guid, Task<bool?>> isMember,
        CancellationToken cancellationToken)
    {
        var answers = new Dictionary<Guid, bool>();
        while (true)
        {
            Guid sender;
            lock (_lock)
            {
                var items = _chats.GetValueOrDefault(conversationId)?.Items ?? [];
                if (items.Find(i => !answers.ContainsKey(i.UserKey)) is not { } next)
                {
                    return items
                        .Where(i => answers[i.UserKey])
                        .Select(i => new CopilotWorkspaceQueuedMessage(
                            i.Id, i.UserKey, i.SenderName, i.Content, i.DateQueued, IsHeld(_chats[conversationId], i)))
                        .ToList();
                }

                sender = next.UserKey;
            }

            // A disabled user publishes nothing, so only a fresh no drops anything.
            var allowed = await isMember(sender) == true
                          || await _access.GetChatMemberAsync(conversationId, sender, cancellationToken) is not null;
            answers[sender] = allowed;
            if (!allowed)
            {
                Drop(conversationId, sender);
            }
        }
    }

    private void Drop(Guid conversationId, Guid userKey)
    {
        lock (_lock)
        {
            if (!_chats.TryGetValue(conversationId, out var chat))
            {
                return;
            }

            var theirs = chat.Items.Where(i => i.UserKey == userKey).ToList();
            if (theirs.Count == 0)
            {
                return;
            }

            foreach (var item in theirs)
            {
                Discard(chat, item);
            }

            NotifyChanged(conversationId);
            Advance(conversationId, chat);
        }
    }

    // Under the lock.
    private void Rebind(Guid conversationId, Chat chat, Item item, string connectionId)
    {
        if (item.ConnectionId == connectionId)
        {
            return;
        }

        item.Grace?.Dispose();
        item.Grace = null;
        item.ConnectionId = connectionId;

        // The turn's window isn't restarted, or connecting again and again would hold the queue.
        if (chat.Turn?.Item == item)
        {
            SendYourTurn(conversationId, item);
        }
        else
        {
            Advance(conversationId, chat);
        }
    }

    // Under the lock.
    private Chat GetOrAddChat(Guid conversationId)
    {
        if (!_chats.TryGetValue(conversationId, out var chat))
        {
            _chats[conversationId] = chat = new Chat();
        }

        return chat;
    }

    // Under the lock. Gives the next turn when none is out, and forgets a chat with nothing left to hold.
    private void Advance(Guid conversationId, Chat chat)
    {
        if (chat.IsAdvancing)
        {
            // It looks again before it stops.
            return;
        }

        // Held ones count: whether they still are is only known by looking.
        if (chat.IsWaiting || !chat.Items.Exists(i => i.ConnectionId is not null))
        {
            ForgetIfEmpty(conversationId, chat);
            return;
        }

        chat.IsAdvancing = true;
        using (SuppressFlow())
        {
            chat.Advancing = Task.Run(() => AdvanceAsync(conversationId, chat));
        }
    }

    // Outside the lock only for the two reads: who waits to approve something, and the sender's access.
    private async Task AdvanceAsync(Guid conversationId, Chat chat)
    {
        // The value of Changes when the open requests were last read by this pass.
        int? readAt = null;
        while (true)
        {
            Item? next = null;
            int changes;
            bool mustRead;
            lock (_lock)
            {
                changes = chat.Changes;

                // Nothing waiting can't turn into something without a run, which clears the answer.
                mustRead = readAt != changes && chat.Askers is not { Count: 0 };

                if (chat.IsWaiting
                    || !chat.Items.Exists(i => i.ConnectionId is not null)
                    || (!mustRead && (next = Next(chat)) is null))
                {
                    StopAdvancing(conversationId, chat);
                    return;
                }
            }

            try
            {
                if (mustRead)
                {
                    var open = await _access.GetOpenApprovalsAsync(conversationId, CancellationToken.None);
                    lock (_lock)
                    {
                        // A run since then may have asked or been answered, so this is out of date.
                        if (chat.Changes == changes)
                        {
                            var held = HeldIds(chat);
                            chat.Askers = open.ToLookup(a => a.AskerUserKey, a => a.ToolCallId)
                                .ToDictionary(g => g.Key, g => g.ToList());
                            readAt = changes;
                            if (!held.SetEquals(HeldIds(chat)))
                            {
                                NotifyChanged(conversationId);
                            }
                        }
                    }

                    continue;
                }

                var isMember = await _access.GetChatMemberAsync(conversationId, next!.UserKey, CancellationToken.None) is not null;

                if (!isMember)
                {
                    Drop(conversationId, next.UserKey);
                    continue;
                }

                lock (_lock)
                {
                    // Anything may have changed while access was read.
                    if (!chat.IsWaiting && chat.Changes == changes && Next(chat) == next)
                    {
                        GiveTurn(conversationId, chat, next);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Couldn't give out a turn in conversation {ConversationId}", conversationId);
                lock (_lock)
                {
                    chat.Retry ??= StartTimer(TurnWindow, timer => RetryDue(conversationId, chat, timer));
                    StopAdvancing(conversationId, chat);
                    return;
                }
            }
        }
    }

    // Under the lock.
    private void StopAdvancing(Guid conversationId, Chat chat)
    {
        chat.IsAdvancing = false;

        // A running reply's end looks again by itself.
        if (chat.Run is null && chat.HoldTimer is null
            && chat.Items.Exists(i => i.ConnectionId is not null && IsHeld(chat, i)))
        {
            chat.HoldTimer = StartTimer(HoldCheck, timer => HoldCheckDue(conversationId, chat, timer));
        }

        ForgetIfEmpty(conversationId, chat);
    }

    // The sender has a request to answer, and none of their messages was typed having seen all that are waiting.
    // One that was releases them all, oldest first, so their own order is kept.
    private static bool IsHeld(Chat chat, Item item)
        => chat.Askers is not null
           && chat.Askers.TryGetValue(item.UserKey, out var open)
           && !chat.Items.Exists(i => i.UserKey == item.UserKey
                                      && open.TrueForAll(id => id is not null && i.Seen.Contains(id)));

    private static HashSet<Guid> HeldIds(Chat chat)
        => chat.Items.Where(i => IsHeld(chat, i)).Select(i => i.Id).ToHashSet();

    // The oldest item with a connected tab that isn't held or put off and hasn't just missed its turn; when all
    // have missed, the oldest again. A sender who has put off too many turns comes after everyone else.
    private static Item? Next(Chat chat)
        => chat.Items
            .Where(i => i.ConnectionId is not null && !IsHeld(chat, i)
                        && !chat.Items.Exists(o => o.UserKey == i.UserKey && o.PutOff is not null))
            .OrderBy(i => chat.Items.Exists(o => o.UserKey == i.UserKey && o.Deferrals >= MaxDeferredTurns))
            .ThenBy(i => chat.Passed.Contains(i.Id))
            .FirstOrDefault();

    // Under the lock.
    private void GiveTurn(Guid conversationId, Chat chat, Item item)
    {
        if (chat.Passed.Contains(item.Id))
        {
            chat.Passed.Clear();
        }

        var turn = new Turn(item);
        chat.Turn = turn;
        turn.Timer = StartTimer(TurnWindow, _ => TurnMissed(conversationId, turn));
        SendYourTurn(conversationId, item);
    }

    private void TurnMissed(Guid conversationId, Turn turn)
    {
        lock (_lock)
        {
            if (!_chats.TryGetValue(conversationId, out var chat) || chat.Turn != turn)
            {
                return;
            }

            CancelTurn(chat);
            var item = turn.Item;
            chat.Passed.Add(item.Id);

            // A tab that is away missed nothing: its grace period decides.
            if (item.ConnectionId is not null && ++item.Misses >= MaxMissedTurns)
            {
                Discard(chat, item);
                NotifyChanged(conversationId);
            }

            Advance(conversationId, chat);
        }
    }

    private void PutOffDue(Guid conversationId, Item item, ITimer timer)
    {
        lock (_lock)
        {
            if (!_chats.TryGetValue(conversationId, out var chat) || item.PutOff != timer)
            {
                return;
            }

            CancelPutOff(item);
            Advance(conversationId, chat);
        }
    }

    private void GraceEnded(Guid conversationId, Item item, ITimer timer)
    {
        lock (_lock)
        {
            // Connected again, or gone, since the timer was set.
            if (!_chats.TryGetValue(conversationId, out var chat) || item.Grace != timer || !chat.Items.Contains(item))
            {
                return;
            }

            Discard(chat, item);
            NotifyChanged(conversationId);
            Advance(conversationId, chat);
        }
    }

    private void RetryDue(Guid conversationId, Chat chat, ITimer timer)
    {
        lock (_lock)
        {
            if (chat.Retry != timer)
            {
                return;
            }

            CancelRetry(chat);
            Advance(conversationId, chat);
        }
    }

    private void HoldCheckDue(Guid conversationId, Chat chat, ITimer timer)
    {
        lock (_lock)
        {
            if (chat.HoldTimer != timer)
            {
                return;
            }

            CancelHoldCheck(chat);
            Advance(conversationId, chat);
        }
    }

    // Under the lock.
    private static void Discard(Chat chat, Item item)
    {
        item.Grace?.Dispose();
        item.Grace = null;
        CancelPutOff(item);
        chat.Items.Remove(item);
        chat.Passed.Remove(item.Id);

        if (chat.Turn?.Item == item)
        {
            CancelTurn(chat);
        }
    }

    private static void CancelPutOff(Item item)
    {
        item.PutOff?.Dispose();
        item.PutOff = null;
    }

    private static void CancelTurn(Chat chat)
    {
        chat.Turn?.Timer?.Dispose();
        chat.Turn = null;
    }

    private static void CancelRetry(Chat chat)
    {
        chat.Retry?.Dispose();
        chat.Retry = null;
    }

    private static void CancelHoldCheck(Chat chat)
    {
        chat.HoldTimer?.Dispose();
        chat.HoldTimer = null;
    }

    // Under the lock.
    private void ForgetIfEmpty(Guid conversationId, Chat chat)
    {
        if (chat.Items.Count == 0 && chat.Run is null && !chat.IsAdvancing
            && _chats.GetValueOrDefault(conversationId) == chat)
        {
            CancelRetry(chat);
            CancelHoldCheck(chat);
            _chats.Remove(conversationId);
        }
    }

    // Built when it is sent, so the last one a tab gets is never behind. Access is checked for every send, and a
    // connection that isn't a member's gets nothing.
    private void NotifyChanged(Guid conversationId)
        => _broadcaster.Send(
            _broadcaster.GetRecipients(conversationId, Guid.Empty),
            conversationId,
            QueueChangedMethod,
            async (_, cancellationToken) => new CopilotWorkspaceQueueChangedMessage(
                conversationId,
                await ReadAsync(
                    conversationId,
                    userKey => _members.IsMemberAsync(conversationId, userKey, cancellationToken),
                    cancellationToken)),
            MessageBytes,
            keep: true,
            onlyLatest: true);

    private void SendYourTurn(Guid conversationId, Item item)
    {
        var message = new CopilotWorkspaceYourTurnMessage(conversationId, item.Id);

        _broadcaster.Send(
            [new CopilotWorkspaceHubRecipient(item.UserKey, item.ConnectionId!)],
            conversationId,
            YourTurnMethod,
            (_, _) => Task.FromResult<object>(message),
            MessageBytes,
            keep: true);
    }

    // The callback gets its own timer, to tell whether it is still the one that counts.
    private ITimer StartTimer(TimeSpan due, Action<ITimer> callback)
    {
        ITimer? timer = null;

        // Without the flow, the callback would share the caller's request and database scope.
        using (SuppressFlow())
        {
            timer = _timeProvider.CreateTimer(
                _ =>
                {
                    // Anything thrown on a timer's thread stops the process.
                    try
                    {
                        callback(timer!);
                        timer!.Dispose();
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "A Copilot Workspace queue timer failed");
                    }
                },
                null,
                Timeout.InfiniteTimeSpan,
                Timeout.InfiniteTimeSpan);
        }

        // Started only once the callback can see it.
        timer.Change(due, Timeout.InfiniteTimeSpan);
        return timer;
    }

    private static IDisposable? SuppressFlow()
        => ExecutionContext.IsFlowSuppressed() ? null : ExecutionContext.SuppressFlow();

    private sealed record Run(
        string RunId,
        Guid UserKey,
        bool IsShown = false,
        IReadOnlyList<CopilotWorkspaceSentMessage>? Messages = null);

    private sealed class Turn(Item item)
    {
        public Item Item { get; } = item;

        public ITimer? Timer { get; set; }
    }

    private sealed class Item(
        Guid id,
        Guid userKey,
        string senderName,
        string content,
        DateTimeOffset dateQueued,
        string connectionId)
    {
        public Guid Id { get; } = id;

        public Guid UserKey { get; } = userKey;

        public string SenderName { get; } = senderName;

        public string Content { get; } = content;

        public DateTimeOffset DateQueued { get; } = dateQueued;

        /// <summary>The connection that holds it, or <c>null</c> while it waits for one.</summary>
        public string? ConnectionId { get; set; } = connectionId;

        public ITimer? Grace { get; set; }

        public int Misses { get; set; }

        public int Refusals { get; set; }

        public int Deferrals { get; set; }

        /// <summary>Set while its tab has put a turn off.</summary>
        public ITimer? PutOff { get; set; }

        /// <summary>Its sender typed it with their waiting request on screen, so it may cancel it.</summary>
        public required IReadOnlySet<string> Seen { get; init; }
    }

    private sealed class Chat
    {
        // Oldest first.
        public List<Item> Items { get; } = [];

        // Missed their turn since the last run.
        public HashSet<Guid> Passed { get; } = [];

        public Run? Run { get; set; }

        public Turn? Turn { get; set; }

        public ITimer? Retry { get; set; }

        public bool IsAdvancing { get; set; }

        public Task Advancing { get; set; } = Task.CompletedTask;

        /// <summary>Who has a tool approval request to answer, or <c>null</c> when that isn't known.</summary>
        public Dictionary<Guid, List<string?>>? Askers { get; set; }

        /// <summary>Counts what can change <see cref="Askers"/>, so a read it overtook is thrown away.</summary>
        public int Changes { get; set; }

        public ITimer? HoldTimer { get; set; }

        // No turn is given while a reply runs, a turn is out, or a failed one waits to be tried again.
        public bool IsWaiting => Run is not null || Turn is not null || Retry is not null;
    }
}
