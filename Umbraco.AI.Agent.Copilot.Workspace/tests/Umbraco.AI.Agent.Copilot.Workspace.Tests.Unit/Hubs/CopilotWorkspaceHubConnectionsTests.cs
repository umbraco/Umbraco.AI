using Microsoft.Extensions.Logging.Abstractions;

using Shouldly;

using Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Hubs;

public class CopilotWorkspaceHubConnectionsTests
{
    private readonly CopilotWorkspaceHubConnections _connections = new(NullLogger<CopilotWorkspaceHubConnections>.Instance);
    private readonly Guid _user = Guid.NewGuid();
    private readonly Guid _chat = Guid.NewGuid();

    private void Add(string connectionId, Guid? userKey = null, Action? abort = null)
        => _connections.TryAdd(connectionId, userKey ?? _user, abort ?? (() => { }));

    private IEnumerable<string> Watching(Guid chat)
        => _connections.GetWatchers(chat).Values.SelectMany(ids => ids).Order();

    [Fact]
    public void SeveralTabsOfOneUserAreGroupedTogether()
    {
        Add("a");
        Add("b");
        _connections.Watch("a", _chat);
        _connections.Watch("b", _chat);

        _connections.GetWatchers(_chat)[_user].Order().ShouldBe(["a", "b"]);
    }

    [Fact]
    public void ANewWatchReplacesTheOld()
    {
        Add("a");
        _connections.Watch("a", _chat);
        _connections.Watch("a", Guid.NewGuid());

        Watching(_chat).ShouldBeEmpty();
    }

    [Fact]
    public void UnwatchingAnotherChatKeepsTheWatch()
    {
        Add("a");
        _connections.Watch("a", _chat);
        _connections.Unwatch("a", Guid.NewGuid());

        Watching(_chat).ShouldBe(["a"]);
    }

    [Fact]
    public void UnwatchStopsTheWatch()
    {
        Add("a");
        _connections.Watch("a", _chat);
        _connections.Unwatch("a", _chat);

        Watching(_chat).ShouldBeEmpty();
    }

    [Fact]
    public void WatchOnAnUnknownConnectionDoesNothing()
    {
        _connections.Watch("gone", _chat);

        Watching(_chat).ShouldBeEmpty();
    }

    [Fact]
    public void RemoveDropsTheConnection()
    {
        Add("a");
        _connections.Watch("a", _chat);
        _connections.Remove("a");

        Watching(_chat).ShouldBeEmpty();
    }

    private bool FillToTheCap()
        => Enumerable.Range(0, CopilotWorkspaceHubConnections.MaxConnectionsPerUser)
            .All(i => _connections.TryAdd($"c{i}", _user, () => { }));

    [Fact]
    public void AUserCanFillTheCap() => FillToTheCap().ShouldBeTrue();

    [Fact]
    public void AConnectionOverTheCapIsRefused()
    {
        FillToTheCap();

        _connections.TryAdd("over", _user, () => { }).ShouldBeFalse();
    }

    [Fact]
    public void ARefusedConnectionIsNotStored()
    {
        FillToTheCap();
        Add("over");
        _connections.Watch("over", _chat);

        Watching(_chat).ShouldBeEmpty();
    }

    [Fact]
    public void TheCapIsPerUser()
    {
        FillToTheCap();

        _connections.TryAdd("other", Guid.NewGuid(), () => { }).ShouldBeTrue();
    }

    [Fact]
    public void RemovingFreesAPlaceUnderTheCap()
    {
        FillToTheCap();
        _connections.Remove("c0");

        _connections.TryAdd("again", _user, () => { }).ShouldBeTrue();
    }

    [Fact]
    public void AbortUserClosesOnlyThatUsersConnections()
    {
        List<string> aborted = [];
        Add("a", abort: () => aborted.Add("a"));
        Add("b", abort: () => aborted.Add("b"));
        Add("other", Guid.NewGuid(), () => aborted.Add("other"));

        _connections.AbortUser(_user);

        aborted.Order().ShouldBe(["a", "b"]);
    }

    [Fact]
    public void AbortUserRemovesTheConnections()
    {
        Add("a");
        _connections.Watch("a", _chat);

        _connections.AbortUser(_user);

        Watching(_chat).ShouldBeEmpty();
    }

    [Fact]
    public void AFailingAbortDoesNotStopTheOthers()
    {
        var aborted = 0;
        Add("a", abort: () => throw new InvalidOperationException());
        Add("b", abort: () => aborted++);

        _connections.AbortUser(_user);

        aborted.ShouldBe(1);
    }

    [Fact]
    public void ConcurrentChangesLeaveNothingBehind()
    {
        Parallel.For(0, 2000, i =>
        {
            var user = Guid.NewGuid();
            var id = $"c{i}";
            _connections.TryAdd(id, user, () => { });
            _connections.Watch(id, _chat);
            _ = _connections.GetWatchers(_chat);
            if (i % 2 == 0)
            {
                _connections.Remove(id);
            }
            else
            {
                _connections.AbortUser(user);
            }
        });

        _connections.GetWatchers(_chat).ShouldBeEmpty();
    }
}
