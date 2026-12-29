using System.Security.Claims;

using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

using Xunit;

using Level = Umbraco.AI.Agent.Conversations.Core.Access.AIConversationAccessLevel;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Hubs;

public class CopilotWorkspaceHubTests
{
    private readonly RelayFixture _relay = new();
    private readonly HubFixture _fixture;
    private readonly CopilotWorkspaceHubConnections _connections;
    private readonly ManualClock _clock;
    private readonly CopilotWorkspaceTypingThrottle _throttle;
    private readonly Guid _chat = Guid.NewGuid();
    private bool _aborted;

    public CopilotWorkspaceHubTests()
    {
        _fixture = _relay.Hub;
        _connections = _relay.Connections;
        _clock = _relay.Clock;
        _throttle = new CopilotWorkspaceTypingThrottle(_clock);
    }

    private IReadOnlyList<(string ConnectionId, CopilotWorkspaceTypingMessage Message)> Sent
        => _relay.Sink.Sent.Select(s => (s.ConnectionId, (CopilotWorkspaceTypingMessage)s.Message)).ToList();

    // Typing only queues, so wait for the queues before looking at what was sent.
    private async Task TypeAsync(Guid userKey, Guid? chat = null, string connectionId = "caller")
    {
        await Hub(userKey, connectionId).Typing(chat ?? _chat);
        await _relay.IdleAsync();
    }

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

        var access = new CopilotWorkspaceHubAccess(
            _fixture.Users.Object,
            new ServiceCollection()
                .AddScoped(_ => _fixture.Access.Object)
                .AddSingleton(_fixture.Conversations.Object)
                .BuildServiceProvider()
                .GetRequiredService<IServiceScopeFactory>());

        return new CopilotWorkspaceHub(_connections, access, _throttle, _relay.Broadcaster, _relay.Queues)
        {
            Context = context.Object,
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

        await TypeAsync(sender);

        Sent.Select(s => s.ConnectionId).ShouldBe(["other"]);
    }

    [Fact]
    public async Task TypingCarriesTheChatAndTheSender()
    {
        var sender = Member("Sam Okafor");
        Watching(Member(), "other");

        await TypeAsync(sender);

        Sent.Single().Message.ShouldBe(new CopilotWorkspaceTypingMessage(_chat, sender, "Sam Okafor"));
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

        await TypeAsync(sender);

        Sent.ShouldBeEmpty();
    }

    [Fact]
    public async Task ARecipientWhoLostMembershipStopsWatching()
    {
        var sender = Member();
        var other = Member();
        Watching(other, "other");
        _fixture.RemoveUser(other);

        await TypeAsync(sender);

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
        await TypeAsync(sender);
        _clock.Advance(TimeSpan.FromMilliseconds(900));

        await TypeAsync(sender, connectionId: "second-tab");

        Sent.Count.ShouldBe(1);
    }

    [Fact]
    public async Task TypingGoesThroughAgainAfterASecond()
    {
        var sender = Member();
        Watching(Member(), "other");
        await TypeAsync(sender);
        _clock.Advance(TimeSpan.FromSeconds(1));

        await TypeAsync(sender);

        Sent.Count.ShouldBe(2);
    }

    [Fact]
    public async Task AThrottledCallReturnsQuietlyWhateverTheId()
    {
        var sender = Member();
        await TypeAsync(sender);

        (await RefusalAsync(() => Hub(sender).Typing(Guid.NewGuid()))).ShouldBeNull();
    }

    [Fact]
    public async Task AThrottledCallDoesNoLookup()
    {
        var sender = Member();
        await TypeAsync(sender);
        _fixture.Users.Invocations.Clear();

        await TypeAsync(sender);

        _fixture.Users.Invocations.ShouldBeEmpty();
    }

    [Fact]
    public async Task OneUsersThrottleDoesNotHoldBackAnother()
    {
        var first = Member();
        var second = Member();
        Watching(Member(), "other");
        await TypeAsync(first);

        await TypeAsync(second);

        Sent.Count.ShouldBe(2);
    }

    [Fact]
    public async Task AFailedSendDoesNotReachTheCallerOrStopTheOthers()
    {
        var sender = Member();
        Watching(Member(), "broken");
        Watching(Member(), "other");
        _relay.Sink.Failing.Add("broken");

        await TypeAsync(sender);

        Sent.Select(s => s.ConnectionId).ShouldBe(["other"]);
    }

    [Fact]
    public async Task AStalledRecipientDoesNotHoldBackTheCallerOrTheOthers()
    {
        var sender = Member();
        Watching(Member(), "stalled");
        Watching(Member(), "other");
        var release = new TaskCompletionSource();
        _relay.Sink.Stalled["stalled"] = release;

        await Hub(sender).Typing(_chat).WaitAsync(TimeSpan.FromSeconds(10));

        SpinWait.SpinUntil(() => _relay.Sink.To("other").Count == 1, TimeSpan.FromSeconds(10)).ShouldBeTrue();
        release.SetResult();
    }
}
