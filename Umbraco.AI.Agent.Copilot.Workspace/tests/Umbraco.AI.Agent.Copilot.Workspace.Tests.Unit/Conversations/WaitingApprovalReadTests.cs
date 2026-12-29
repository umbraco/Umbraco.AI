using System.Text.Json;
using System.Text.Json.Nodes;

using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Controllers;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;
using Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Api.Management.Conversations;
using Umbraco.AI.Core.Tools;
using Umbraco.Cms.Api.Common.ViewModels.Pagination;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Security;

using Xunit;

using static Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations.SharedChatHarness;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

/// <summary>What the person a tool call waits for is shown when they open the chat again.</summary>
public class WaitingApprovalReadTests
{
    private const string Title = "Add to counter";

    private static Task<SharedChatHarness> AnnaIsAskedAsync(IAITool? tool) => IsAskedAsync(Anna, tool);

    private static async Task<SharedChatHarness> IsAskedAsync(Guid asker, IAITool? tool)
    {
        var chat = new SharedChatHarness().Replies(Call("c1"));
        if (tool is not null)
        {
            chat.Tools.Add(tool);
        }

        await chat.SayAsync(asker, "add 5 to home");
        return chat;
    }

    private static Mock<IBackOfficeSecurityAccessor> SignedIn(Guid userKey)
    {
        var user = new Mock<IUser>();
        user.Setup(x => x.Key).Returns(userKey);
        var security = new Mock<IBackOfficeSecurityAccessor>();
        security.Setup(x => x.BackOfficeSecurity!.CurrentUser).Returns(user.Object);
        return security;
    }

    private static async Task<IReadOnlyList<MessageResponseModel>> ReadAsync(
        SharedChatHarness chat, Guid userKey, AIToolCollection tools, ILogger<ConversationMessagesController>? logger = null)
    {
        var security = SignedIn(userKey).Object;
        var service = new AIConversationService(
            chat.Repository,
            Mock.Of<Umbraco.AI.Agent.Core.FileStore.IAIFileStore>(),
            security,
            Mock.Of<IEventAggregator>(),
            ResentTurnFixtures.Repairer(chat.Repository),
            Mock.Of<IAIConversationAccessService>(a =>
                a.GetConversationAccessAsync(chat.ConversationId, userKey, It.IsAny<CancellationToken>())
                == Task.FromResult(userKey == Anna ? AIConversationAccessLevel.Owner : AIConversationAccessLevel.Collaborator)),
            TestRedactor.Create(),
            TestAttachmentGuard.Unused(),
            Mock.Of<IAIConversationRunLock>(), new Mock<ICoreScopeProvider>().Object);
        var controller = new ConversationMessagesController(
            service,
            ConversationEndpointFixture.Users((Anna, "Anna"), (Ben, "Ben")),
            ConversationEndpointFixture.Mapper(),
            security,
            tools,
            logger ?? NullLogger<ConversationMessagesController>.Instance);

        var result = await controller.GetMessages(chat.ConversationId);

        return result.ShouldBeOfType<OkObjectResult>().Value
            .ShouldBeOfType<PagedViewModel<MessageResponseModel>>().Items.ToList();
    }

    private static async Task<ToolApprovalResponseModel> ApprovalAsync(
        SharedChatHarness chat, Guid userKey, AIToolCollection? tools = null, ILogger<ConversationMessagesController>? logger = null)
        => (await ReadAsync(chat, userKey, tools ?? new AIToolCollection(() => chat.Tools), logger))
            .SelectMany(m => m.ToolApprovals)
            .Single();

    private static (string?, string?, string?) Details(ToolApprovalResponseModel approval)
        => (approval.Title, approval.Message, approval.ConfirmPhrase);

    [Fact]
    public async Task TheAsker_IsGivenTheTitleMessageAndPhrase()
    {
        var chat = await AnnaIsAskedAsync(new CounterTool());

        Details(await ApprovalAsync(chat, Anna)).ShouldBe((Title, "Add 5 to home.", "home"));
    }

    [Fact]
    public async Task TheValues_AreTheOnesTheLiveRunSent()
    {
        var chat = await AnnaIsAskedAsync(new CounterTool());
        var sent = chat.Wire.Split('\n')
            .Where(line => line.StartsWith("data:", StringComparison.Ordinal) && line.Contains("RUN_FINISHED", StringComparison.Ordinal))
            .Select(line => JsonNode.Parse(line["data:".Length..])!)
            .Single();
        var approval = await ApprovalAsync(chat, Anna);

        var live = sent.ToJsonString();
        foreach (var value in new[] { approval.Title, approval.Message, approval.ConfirmPhrase })
        {
            value.ShouldNotBeNull();
            live.ShouldContain(JsonSerializer.Serialize(value), Case.Sensitive);
        }
    }

    [Fact]
    public async Task ATool_ThatDoesNotDescribeItsCalls_GetsTheArgumentsAndNoPhrase()
    {
        var chat = await AnnaIsAskedAsync(new SilentTool());

        Details(await ApprovalAsync(chat, Anna))
            .ShouldBe((Title, "counter: \"home\", amount: 5", (string?)null));
    }

    [Fact]
    public async Task AnotherMember_IsNotGivenThem()
    {
        var chat = await AnnaIsAskedAsync(new CounterTool());

        Details(await ApprovalAsync(chat, Ben)).ShouldBe((null, null, null));
    }

    [Fact]
    public async Task TheOwner_IsNotGivenWhatWaitsForACollaborator()
    {
        var chat = await IsAskedAsync(Ben, new CounterTool());

        Details(await ApprovalAsync(chat, Anna)).ShouldBe((null, null, null));
        Details(await ApprovalAsync(chat, Ben)).ShouldBe((Title, "Add 5 to home.", "home"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AnAnsweredRequest_HasNone(bool approve)
    {
        var chat = await AnnaIsAskedAsync(new CounterTool());
        await chat.AnswerAsync(Anna, "c1", approve);

        Details(await ApprovalAsync(chat, Anna)).ShouldBe((null, null, null));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WithNothingWaitingForTheReader_NoToolIsResolved(bool answered)
    {
        var chat = await AnnaIsAskedAsync(new CounterTool());
        if (answered)
        {
            await chat.AnswerAsync(Anna, "c1", approve: true);
        }

        var resolved = false;
        var tools = new AIToolCollection(() =>
        {
            resolved = true;
            return chat.Tools;
        });

        await ReadAsync(chat, answered ? Anna : Ben, tools);

        resolved.ShouldBeFalse();
    }

    [Fact]
    public async Task AViewerOfASharedChat_IsGivenNone()
    {
        var chat = await AnnaIsAskedAsync(new CounterTool());
        var viewer = Guid.NewGuid();
        var shares = new Mock<IAIConversationShareRepository>();
        shares.Setup(r => r.GetActiveShareAsync(chat.ConversationId, viewer, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIConversationShare
            {
                ConversationId = chat.ConversationId,
                SharedWithUserKey = viewer,
                ScopeMode = AIConversationShareScopeMode.Live,
            });
        var service = new AIConversationShareReadService(
            shares.Object, chat.Repository, SignedIn(viewer).Object, TestRedactor.Create(), Mock.Of<IAIConversationAccessService>());
        var read = await service.GetSharedConversationAsync(chat.ConversationId);

        var models = await ConversationResponseModelFactory.MapMessagesAsync(
            ConversationEndpointFixture.Mapper(), ConversationEndpointFixture.Users(), read!.Value.Messages);

        Details(models.SelectMany(m => m.ToolApprovals).Single()).ShouldBe((null, null, null));
    }

    [Fact]
    public async Task AToolThatIsGone_LeavesAllThreeEmpty()
    {
        var chat = await AnnaIsAskedAsync(new CounterTool());

        Details(await ApprovalAsync(chat, Anna, new AIToolCollection(() => []))).ShouldBe((null, null, null));
    }

    [Theory]
    [InlineData(Fault.Phrase)]
    [InlineData(Fault.Description)]
    [InlineData(Fault.Arguments)]
    public async Task ALookupTheToolBaseSwallows_LeavesAllThreeEmpty(Fault fault)
    {
        var chat = await AnnaIsAskedAsync(new CounterTool());
        IAITool broken = fault == Fault.Arguments ? new WrongArgumentsTool() : new CounterTool { Fails = fault };

        Details(await ApprovalAsync(chat, Anna, new AIToolCollection(() => [broken]))).ShouldBe((null, null, null));
    }

    [Fact]
    public async Task AToolThatThrows_LeavesAllThreeEmptyAndIsLoggedWithoutArguments()
    {
        var chat = await AnnaIsAskedAsync(new CounterTool());
        var log = new CapturingLogger();

        var approval = await ApprovalAsync(chat, Anna, new AIToolCollection(() => [new ThrowingTool()]), log);

        Details(approval).ShouldBe((null, null, null));
        var entry = log.Entries.ShouldHaveSingleItem();
        entry.ShouldContain("add_to_counter");
        entry.ShouldNotContain("home");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ASlowTool_IsGivenUpOn(bool blocks)
    {
        var chat = await AnnaIsAskedAsync(new CounterTool());
        var release = new TaskCompletionSource<string?>();
        var tool = new SlowTool(release.Task, blocks);
        var messages = await StoredAsync(chat);
        var log = new CapturingLogger();

        var resolved = await AIWaitingApprovalPrompts
            .ResolveAsync(
                messages, Anna, new AIToolCollection(() => [tool]), log, TimeSpan.FromMilliseconds(100), new SemaphoreSlim(1), default)
            .WaitAsync(TimeSpan.FromSeconds(10));
        release.SetResult("late");

        resolved.ShouldBeEmpty();
        log.Entries.ShouldHaveSingleItem().ShouldContain("add_to_counter");
    }

    [Fact]
    public async Task OnceTheTimeIsSpent_NoFurtherToolIsAsked()
    {
        var release = new TaskCompletionSource<string?>();
        var later = new CountingTool { Id = "later" };

        await AIWaitingApprovalPrompts
            .ResolveAsync(
                [Waiting("add_to_counter", "later")],
                Anna,
                new AIToolCollection(() => [new SlowTool(release.Task, blocks: false), later]),
                new CapturingLogger(),
                TimeSpan.FromMilliseconds(100),
                new SemaphoreSlim(2),
                default)
            .WaitAsync(TimeSpan.FromSeconds(10));
        release.SetResult("late");

        later.Calls.ShouldBe(0);
    }

    [Fact]
    public async Task ALookupGivenUpOn_KeepsItsSlotUntilItEnds()
    {
        var lookups = new SemaphoreSlim(1);
        var release = new TaskCompletionSource<string?>();
        var next = new CountingTool { Id = "add_to_counter" };
        Task<IReadOnlyDictionary<AIToolApproval, Umbraco.AI.Agent.Core.AGUI.AIToolApprovalPrompt>> ReadAsync(IAITool tool)
            => AIWaitingApprovalPrompts.ResolveAsync(
                [Waiting("add_to_counter")],
                Anna,
                new AIToolCollection(() => [tool]),
                new CapturingLogger(),
                TimeSpan.FromMilliseconds(100),
                lookups,
                default);

        await ReadAsync(new SlowTool(release.Task, blocks: false));
        var whileRunning = await ReadAsync(next);
        var askedWhileRunning = next.Calls;
        release.SetResult("late");
        (await lookups.WaitAsync(TimeSpan.FromSeconds(10))).ShouldBeTrue();
        lookups.Release();
        var afterwards = await ReadAsync(next);

        whileRunning.ShouldBeEmpty();
        askedWhileRunning.ShouldBe(0);
        afterwards.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task AToolListThatFails_DoesNotFailTheRead()
    {
        var chat = await AnnaIsAskedAsync(new CounterTool());
        var tools = new AIToolCollection(() => throw new InvalidOperationException("Could not find home"));
        var log = new CapturingLogger();

        var approval = await ApprovalAsync(chat, Anna, tools, log);

        Details(approval).ShouldBe((null, null, null));
        log.Entries.ShouldHaveSingleItem().ShouldNotContain("home");
    }

    [Fact]
    public async Task ACallStoredWithoutArguments_IsDescribedAsHavingNone()
    {
        var prompts = await AIWaitingApprovalPrompts.ResolveAsync(
            [Waiting("add_to_counter")],
            Anna,
            new AIToolCollection(() => [new CounterTool()]),
            new CapturingLogger(),
            TimeSpan.FromSeconds(10),
            new SemaphoreSlim(1),
            default);

        prompts.ShouldHaveSingleItem().Value.Message.ShouldBe("Add 0 to .");
    }

    // One message with a call of each name waiting for Anna, stored with no arguments.
    private static AIMessage Waiting(params string[] toolNames)
        => new()
        {
            ToolApprovals = toolNames
                .Select((name, i) => new AIToolApproval
                {
                    ToolCallId = $"c{i}",
                    Status = AIToolApprovalStatus.Waiting,
                    UserKey = Anna,
                    Call = new FunctionCallContent($"c{i}", name),
                })
                .ToList(),
        };

    private static async Task<IReadOnlyList<AIMessage>> StoredAsync(SharedChatHarness chat)
    {
        var rows = (await chat.Repository.GetMessagesAsync(chat.ConversationId, default)).ToList();
        AIToolApprovals.Describe(rows, Anna);
        return rows;
    }

    public enum Fault
    {
        None,
        Description,
        Phrase,
        Arguments,
    }

    private sealed record CounterArgs(string Counter, int Amount);

    private sealed record WrongArgs(int Counter);

    [AITool("add_to_counter", Title, IsDestructive = true)]
    private sealed class CounterTool : AIToolBase<CounterArgs>
    {
        public Fault Fails { get; init; }

        public override string Description => "Adds to a counter.";

        protected override Task<object> ExecuteAsync(CounterArgs args, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("Reading a chat must never run a tool.");

        protected override string? DescribeInvocation(CounterArgs args)
            => Fails == Fault.Description ? throw new InvalidOperationException() : $"Add {args.Amount} to {args.Counter}.";

        protected override string? ResolveConfirmationPhrase(CounterArgs args)
            => Fails == Fault.Phrase ? throw new InvalidOperationException() : args.Counter;
    }

    [AITool("add_to_counter", Title, IsDestructive = true)]
    private sealed class SilentTool : AIToolBase<CounterArgs>
    {
        public override string Description => "Adds to a counter.";

        protected override Task<object> ExecuteAsync(CounterArgs args, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("Reading a chat must never run a tool.");
    }

    [AITool("add_to_counter", Title, IsDestructive = true)]
    private sealed class WrongArgumentsTool : AIToolBase<WrongArgs>
    {
        public override string Description => "Adds to a counter.";

        protected override Task<object> ExecuteAsync(WrongArgs args, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("Reading a chat must never run a tool.");
    }

    private sealed class CountingTool : PlainTool
    {
        private int _calls;

        public int Calls => _calls;

        public override Task<string?> DescribeInvocationAsync(object? args)
        {
            Interlocked.Increment(ref _calls);
            return Task.FromResult<string?>("Counted.");
        }
    }

    private abstract class PlainTool : IAITool
    {
        public string Id { get; init; } = "add_to_counter";
        public string Name => Title;
        public string Description => "Adds to a counter.";
        public string ScopeId => "test";
        public bool IsDestructive => true;
        public IReadOnlyList<string> Tags => [];
        public Type? ArgsType => null;

        public Task<object> ExecuteAsync(object? args, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("Reading a chat must never run a tool.");

        public abstract Task<string?> DescribeInvocationAsync(object? args);
    }

    private sealed class ThrowingTool : PlainTool
    {
        public override Task<string?> DescribeInvocationAsync(object? args)
            => throw new InvalidOperationException("Could not find home");
    }

    // Answers only when released, by holding its thread or by returning a task that hasn't finished.
    private sealed class SlowTool(Task<string?> release, bool blocks) : PlainTool
    {
        public override Task<string?> DescribeInvocationAsync(object? args)
        {
            if (blocks)
            {
                release.Wait(TimeSpan.FromSeconds(30));
            }

            return release;
        }
    }

    private sealed class CapturingLogger : ILogger<ConversationMessagesController>
    {
        public List<string> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
            => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Entries.Add(formatter(state, exception) + exception);
    }
}
