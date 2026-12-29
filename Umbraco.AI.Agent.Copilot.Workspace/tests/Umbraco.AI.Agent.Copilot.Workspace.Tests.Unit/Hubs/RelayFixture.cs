using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;
using Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;
using Umbraco.AI.Agent.Core.Memory;

using Level = Umbraco.AI.Agent.Conversations.Core.Access.AIConversationAccessLevel;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Hubs;

// The relay with its real connection map, access check, queues and redactor; users, chats, memories and the
// hub's clients are fakes.
internal sealed class RelayFixture
{
    public RelayFixture()
    {
        var access = new CopilotWorkspaceHubAccess(
            Hub.Users.Object,
            new ServiceCollection()
                .AddScoped(_ => Hub.Access.Object)
                .AddSingleton(Hub.Conversations.Object)
                .BuildServiceProvider()
                .GetRequiredService<IServiceScopeFactory>());

        Members = new CopilotWorkspaceHubMembers(access, Clock);
        Broadcaster = new CopilotWorkspaceHubBroadcaster(Connections, Members, Sink.Context);
        Queues = new CopilotWorkspaceQueues(
            Connections,
            access,
            Members,
            Broadcaster,
            Hub.Users.Object,
            Clock,
            NullLogger<CopilotWorkspaceQueues>.Instance);
        Relay = new CopilotWorkspaceRunRelay(
            Broadcaster,
            TestRedactor.Create(Memories.Object),
            Hub.Users.Object,
            RelayLog,
            Queues);
    }

    public CountingLogger RelayLog { get; } = new();

    public HubFixture Hub { get; } = new();

    public HubSink Sink { get; } = new();

    public ManualClock Clock { get; } = new();

    public Mock<IAIMemoryService> Memories { get; } = new();

    public CopilotWorkspaceHubConnections Connections { get; }
        = new(NullLogger<CopilotWorkspaceHubConnections>.Instance);

    public CopilotWorkspaceHubMembers Members { get; }

    public CopilotWorkspaceHubBroadcaster Broadcaster { get; }

    public CopilotWorkspaceQueues Queues { get; }

    public CopilotWorkspaceRunRelay Relay { get; }

    // A user with the given access to the chat, watching it on one connection.
    public Guid Watcher(Guid chat, string connectionId, Level level = Level.Collaborator, string name = "Priya Shah")
    {
        var key = Hub.AddUser(name);
        Hub.Grant(chat, key, level);
        Watching(chat, key, connectionId);
        return key;
    }

    public void Watching(Guid chat, Guid userKey, string connectionId)
    {
        Connections.TryAdd(connectionId, userKey, () => { });
        Connections.Watch(connectionId, chat);
    }

    public Task IdleAsync() => Connections.WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(10));
}

// Counts the warnings the relay logs.
internal sealed class CountingLogger : ILogger<CopilotWorkspaceRunRelay>
{
    public int Warnings { get; private set; }

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
        => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        if (logLevel == LogLevel.Warning)
        {
            Warnings++;
        }
    }
}

// Time moves only when a test says so, firing the timers that come due on the calling thread.
internal sealed class ManualClock : TimeProvider
{
    private readonly Lock _lock = new();
    private readonly List<ManualTimer> _timers = [];
    private long _timestamp;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => _timestamp;

    public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch.AddTicks(_timestamp);

    public bool FailTimerDispose { get; set; }

    public int ActiveTimers
    {
        get
        {
            lock (_lock)
            {
                return _timers.Count;
            }
        }
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(this, callback, state);
        timer.Change(dueTime, period);
        return timer;
    }

    public void Advance(TimeSpan by)
    {
        var target = _timestamp + by.Ticks;
        while (true)
        {
            ManualTimer? due;
            lock (_lock)
            {
                due = _timers.Where(t => t.Due <= target).MinBy(t => t.Due);
                if (due is null)
                {
                    break;
                }

                _timers.Remove(due);
                _timestamp = due.Due;
            }

            due.Fire();
        }

        _timestamp = target;
    }

    private sealed class ManualTimer(ManualClock clock, TimerCallback callback, object? state) : ITimer
    {
        public long Due { get; private set; }

        public void Fire() => callback(state);

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            lock (clock._lock)
            {
                clock._timers.Remove(this);
                if (dueTime != Timeout.InfiniteTimeSpan)
                {
                    Due = clock._timestamp + dueTime.Ticks;
                    clock._timers.Add(this);
                }
            }

            return true;
        }

        public void Dispose()
        {
            if (clock.FailTimerDispose)
            {
                throw new InvalidOperationException("boom");
            }

            lock (clock._lock)
            {
                clock._timers.Remove(this);
            }
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
