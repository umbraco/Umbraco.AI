using System.Security.Claims;

using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

using Xunit;

using Level = Umbraco.AI.Agent.Conversations.Core.Access.AIConversationAccessLevel;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Hubs;

public class CopilotWorkspaceHubTests
{
    private readonly HubFixture _fixture = new();
    private readonly CopilotWorkspaceHubConnections _connections = new(NullLogger<CopilotWorkspaceHubConnections>.Instance);
    private readonly ManualClock _clock = new();
    private readonly CopilotWorkspaceTypingThrottle _throttle;
    private readonly List<(IReadOnlyList<string> Connections, CopilotWorkspaceTypingMessage Message)> _sent = [];
    private readonly HashSet<string> _failingConnections = [];
    private readonly Guid _chat = Guid.NewGuid();
    private bool _aborted;

    public CopilotWorkspaceHubTests() => _throttle = new CopilotWorkspaceTypingThrottle(_clock);

    private Guid Member(string name = "Priya Shah", Level level = Level.Collaborator)
    {
        var key = _fixture.AddUser(name);
        _fixture.Grant(_chat, key, level);
        return key;
    }

    private CopilotWorkspaceHub Hub(Guid userKey, string connectionId = "caller")
    {
        var context = new Mock<HubCallerContext>();
        context.Setup(c => c.ConnectionId).Returns(connectionId);
        context.Setup(c => c.User).Returns(
            new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", userKey.ToString())], "test")));
        context.Setup(c => c.Abort()).Callback(() => _aborted = true);

        var clients = new Mock<IHubCallerClients>();
        clients.Setup(c => c.Clients(It.IsAny<IReadOnlyList<string>>()))
            .Returns((IReadOnlyList<string> ids) =>
            {
                var proxy = new Mock<IClientProxy>();
                proxy.Setup(p => p.SendCoreAsync("typing", It.IsAny<object?[]>(), It.IsAny<CancellationToken>()))
                    .Returns((string _, object?[] args, CancellationToken _) =>
                    {
                        if (ids.Any(_failingConnections.Contains))
                        {
                            return Task.FromException(new IOException("send failed"));
                        }

                        _sent.Add((ids, (CopilotWorkspaceTypingMessage)args[0]!));
                        return Task.CompletedTask;
                    });
                return proxy.Object;
            });

        var access = new CopilotWorkspaceHubAccess(
            _fixture.Users.Object,
            new ServiceCollection()
                .AddScoped(_ => _fixture.Access.Object)
                .BuildServiceProvider()
                .GetRequiredService<IServiceScopeFactory>());

        return new CopilotWorkspaceHub(_connections, access, _throttle, NullLogger<CopilotWorkspaceHub>.Instance)
        {
            Context = context.Object,
            Clients = clients.Object,
        };
    }

    private void Watching(Guid userKey, string connectionId)
    {
        _connections.TryAdd(connectionId, userKey, () => { });
        _connections.Watch(connectionId, _chat);
    }

    private IEnumerable<string> Watchers()
        => _connections.GetWatchers(_chat).Values.SelectMany(ids => ids).Order();

    private static async Task<string?> RefusalAsync(Func<Task> call)
    {
        try
        {
            await call();
            return null;
        }
        catch (HubException ex)
        {
            return ex.Message;
        }
    }

    private async Task<bool> IsStoredAsync(Guid userKey)
    {
        await Hub(userKey).OnConnectedAsync();
        _connections.Watch("caller", _chat);
        return Watchers().Contains("caller");
    }

    [Fact]
    public async Task AUsableUsersConnectionIsStored() => (await IsStoredAsync(Member())).ShouldBeTrue();

    [Fact]
    public async Task AnUnusableUsersConnectionIsNotStored()
        => (await IsStoredAsync(_fixture.AddUser(lockedOut: true))).ShouldBeFalse();

    [Fact]
    public async Task AnUnusableUsersConnectionIsAborted()
    {
        await Hub(_fixture.AddUser(lockedOut: true)).OnConnectedAsync();

        _aborted.ShouldBeTrue();
    }

    [Fact]
    public async Task AConnectionOverTheCapIsAborted()
    {
        var user = Member();
        for (var i = 0; i < CopilotWorkspaceHubConnections.MaxConnectionsPerUser; i++)
        {
            _connections.TryAdd($"c{i}", user, () => { });
        }

        await Hub(user).OnConnectedAsync();

        _aborted.ShouldBeTrue();
    }

    [Fact]
    public async Task DisconnectRemovesTheConnection()
    {
        var user = Member();
        Watching(user, "caller");

        await Hub(user).OnDisconnectedAsync(null);

        Watchers().ShouldBeEmpty();
    }

    [Fact]
    public async Task AMemberCanWatch()
    {
        var user = Member();
        _connections.TryAdd("caller", user, () => { });

        await Hub(user).Watch(_chat);

        Watchers().ShouldBe(["caller"]);
    }

    [Fact]
    public async Task AViewerCannotWatch()
    {
        var user = Member(level: Level.Viewer);

        (await RefusalAsync(() => Hub(user).Watch(_chat))).ShouldBe(CopilotWorkspaceHub.RefusedMessage);
    }

    [Fact]
    public async Task AMissingChatIsRefusedLikeAForbiddenOne()
    {
        var user = Member(level: Level.None);
        var forbidden = await RefusalAsync(() => Hub(user).Watch(_chat));

        (await RefusalAsync(() => Hub(user).Watch(Guid.NewGuid()))).ShouldBe(forbidden);
    }

    [Fact]
    public async Task ARefusedWatchClearsTheEarlierWatchOfThatChat()
    {
        var user = Member();
        Watching(user, "caller");
        _fixture.Grant(_chat, user, Level.Viewer);

        await RefusalAsync(() => Hub(user).Watch(_chat));

        Watchers().ShouldBeEmpty();
    }

    [Fact]
    public async Task UnwatchRemovesOnlyTheCallersWatch()
    {
        var user = Member();
        Watching(user, "caller");
        Watching(user, "other-tab");

        await Hub(user).Unwatch(_chat);

        Watchers().ShouldBe(["other-tab"]);
    }

    [Fact]
    public async Task UnwatchOfAnyIdSucceeds()
        => (await RefusalAsync(() => Hub(Member()).Unwatch(Guid.NewGuid()))).ShouldBeNull();

    [Fact]
    public async Task TypingReachesOnlyOtherUsersWatchingTheChat()
    {
        var sender = Member("Sam Okafor");
        var other = Member();
        var elsewhere = Member();
        Watching(sender, "caller");
        Watching(sender, "senders-other-tab");
        Watching(other, "other");
        _connections.TryAdd("elsewhere", elsewhere, () => { });

        await Hub(sender).Typing(_chat);

        _sent.SelectMany(s => s.Connections).ShouldBe(["other"]);
    }

    [Fact]
    public async Task TypingCarriesTheChatAndTheSender()
    {
        var sender = Member("Sam Okafor");
        Watching(Member(), "other");

        await Hub(sender).Typing(_chat);

        _sent.Single().Message.ShouldBe(new CopilotWorkspaceTypingMessage(_chat, sender, "Sam Okafor"));
    }

    [Theory]
    [InlineData(Level.None)]
    [InlineData(Level.Viewer)]
    public async Task ARecipientWhoLostMembershipGetsNothing(Level level)
    {
        var sender = Member();
        var other = Member();
        Watching(other, "other");
        _fixture.Grant(_chat, other, level);

        await Hub(sender).Typing(_chat);

        _sent.ShouldBeEmpty();
    }

    [Fact]
    public async Task ARecipientWhoLostMembershipStopsWatching()
    {
        var sender = Member();
        var other = Member();
        Watching(other, "other");
        _fixture.RemoveUser(other);

        await Hub(sender).Typing(_chat);

        Watchers().ShouldBeEmpty();
    }

    [Fact]
    public async Task ANonMemberCannotType()
    {
        var user = Member(level: Level.Viewer);

        (await RefusalAsync(() => Hub(user).Typing(_chat))).ShouldBe(CopilotWorkspaceHub.RefusedMessage);
    }

    [Fact]
    public async Task ASecondTypingWithinASecondIsDropped()
    {
        var sender = Member();
        Watching(Member(), "other");
        await Hub(sender).Typing(_chat);
        _clock.Advance(TimeSpan.FromMilliseconds(900));

        await Hub(sender, "second-tab").Typing(_chat);

        _sent.Count.ShouldBe(1);
    }

    [Fact]
    public async Task TypingGoesThroughAgainAfterASecond()
    {
        var sender = Member();
        Watching(Member(), "other");
        await Hub(sender).Typing(_chat);
        _clock.Advance(TimeSpan.FromSeconds(1));

        await Hub(sender).Typing(_chat);

        _sent.Count.ShouldBe(2);
    }

    [Fact]
    public async Task AThrottledCallReturnsQuietlyWhateverTheId()
    {
        var sender = Member();
        await Hub(sender).Typing(_chat);

        (await RefusalAsync(() => Hub(sender).Typing(Guid.NewGuid()))).ShouldBeNull();
    }

    [Fact]
    public async Task AThrottledCallDoesNoLookup()
    {
        var sender = Member();
        await Hub(sender).Typing(_chat);
        _fixture.Users.Invocations.Clear();

        await Hub(sender).Typing(_chat);

        _fixture.Users.Invocations.ShouldBeEmpty();
    }

    [Fact]
    public async Task OneUsersThrottleDoesNotHoldBackAnother()
    {
        var first = Member();
        var second = Member();
        Watching(Member(), "other");
        await Hub(first).Typing(_chat);

        await Hub(second).Typing(_chat);

        _sent.Count.ShouldBe(2);
    }

    [Fact]
    public async Task AFailedSendDoesNotReachTheCallerOrStopTheOthers()
    {
        var sender = Member();
        Watching(Member(), "broken");
        Watching(Member(), "other");
        _failingConnections.Add("broken");

        await Hub(sender).Typing(_chat);

        _sent.SelectMany(s => s.Connections).ShouldBe(["other"]);
    }

    private sealed class ManualClock : TimeProvider
    {
        private long _timestamp;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _timestamp;

        public void Advance(TimeSpan by) => _timestamp += by.Ticks;
    }
}
