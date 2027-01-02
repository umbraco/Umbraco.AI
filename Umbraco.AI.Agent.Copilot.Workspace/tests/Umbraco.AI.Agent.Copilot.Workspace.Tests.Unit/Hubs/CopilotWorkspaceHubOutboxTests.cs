using Microsoft.Extensions.Logging.Abstractions;

using Shouldly;

using Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Hubs;

public class CopilotWorkspaceHubOutboxTests
{
    private readonly CopilotWorkspaceHubOutbox _outbox = new(NullLogger.Instance);
    private readonly TaskCompletionSource _release = new();
    private readonly List<int> _sent = [];

    // Occupies the consumer, so what follows stays queued until released.
    private async Task StallAsync()
    {
        var started = new TaskCompletionSource();
        _outbox.TryPost(
            _ =>
            {
                started.SetResult();
                return _release.Task;
            },
            0,
            keep: false);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    private bool Post(int number, int bytes = 1, bool keep = false)
        => _outbox.TryPost(
            _ =>
            {
                _sent.Add(number);
                return Task.CompletedTask;
            },
            bytes,
            keep);

    private async Task DrainAsync()
    {
        _release.TrySetResult();
        await _outbox.Idle.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task SendsGoOutInOrder()
    {
        await StallAsync();
        Post(1);
        Post(2);

        await DrainAsync();

        _sent.ShouldBe([1, 2]);
    }

    [Fact]
    public async Task AQueueFullByCountDrops_ButKeepsWhatMustNotBeLost()
    {
        await StallAsync();
        for (var i = 0; i < CopilotWorkspaceHubOutbox.MaxItems; i++)
        {
            Post(i).ShouldBeTrue();
        }

        Post(-1).ShouldBeFalse();
        Post(-2, keep: true).ShouldBeTrue();
    }

    [Fact]
    public async Task AQueueFullBySizeDrops()
    {
        await StallAsync();
        Post(1, CopilotWorkspaceHubOutbox.MaxBytes);

        Post(2).ShouldBeFalse();
    }

    [Fact]
    public async Task WhatMustNotBeLostIsBoundedToo()
    {
        await StallAsync();
        for (var i = 0; i < CopilotWorkspaceHubOutbox.MaxKeptItems; i++)
        {
            Post(i, keep: true);
        }

        Post(-1, keep: true).ShouldBeFalse();
    }

    [Fact]
    public async Task AFailedSendDoesNotStopTheNext()
    {
        _outbox.TryPost(_ => throw new IOException(), 1, keep: false);
        Post(2);

        await DrainAsync();

        _sent.ShouldBe([2]);
    }

    [Fact]
    public async Task ClosingDropsWhatIsQueued_AndTakesNoMore()
    {
        await StallAsync();
        Post(1);

        _outbox.Close();
        var accepted = Post(2, keep: true);
        await DrainAsync();

        accepted.ShouldBeFalse();
        _sent.ShouldBeEmpty();
    }
}
