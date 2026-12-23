using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Controllers;
using Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Api.Management.Conversations;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Security;

using Xunit;

using static Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations.SharedChatHarness;

using Status = Umbraco.AI.Agent.Conversations.Core.Conversations.AIToolApprovalStatus;
using Why = Umbraco.AI.Agent.Conversations.Core.Conversations.AIToolApprovalCancelReason;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

/// <summary>What a chat opened later is told about each tool call that asked for approval.</summary>
public class ApprovalReadTests
{
    private static async Task<IReadOnlyList<AIMessage>> ReadAsync(SharedChatHarness chat, int take = 100)
    {
        var user = new Mock<IUser>();
        user.Setup(x => x.Key).Returns(Ben);
        var security = new Mock<IBackOfficeSecurityAccessor>();
        security.Setup(x => x.BackOfficeSecurity!.CurrentUser).Returns(user.Object);

        var service = new AIConversationService(
            chat.Repository,
            Mock.Of<Umbraco.AI.Agent.Core.FileStore.IAIFileStore>(),
            security.Object,
            Mock.Of<IEventAggregator>(),
            ResentTurnFixtures.Repairer(chat.Repository),
            Mock.Of<IAIConversationAccessService>(a =>
                a.GetConversationAccessAsync(chat.ConversationId, Ben, It.IsAny<CancellationToken>())
                == Task.FromResult(AIConversationAccessLevel.Collaborator)),
            TestRedactor.Create(),
            TestAttachmentGuard.Unused(),
            Mock.Of<IAIConversationRunLock>(), new Mock<ICoreScopeProvider>().Object);

        return (await service.GetMessagesPagedAsync(chat.ConversationId, 0, take)).Items;
    }

    private static async Task<List<(string, Status, Why?, Guid)>> ApprovalsAsync(SharedChatHarness chat)
        => (await ReadAsync(chat))
            .SelectMany(m => m.ToolApprovals)
            .Select(a => (a.ToolCallId, a.Status, a.CancelReason, a.UserKey))
            .ToList();

    private static async Task<SharedChatHarness> AnnaIsAskedAsync()
    {
        var chat = new SharedChatHarness().Replies(Call("c1"));
        await chat.SayAsync(Anna, "add 5 to home");
        return chat;
    }

    [Fact]
    public async Task AWaitingRequest_SaysWhoItWaitsFor()
    {
        var chat = await AnnaIsAskedAsync();

        (await ApprovalsAsync(chat)).ShouldBe([("c1", Status.Waiting, null, Anna)]);
    }

    [Theory]
    [InlineData(true, Status.Approved)]
    [InlineData(false, Status.Denied)]
    public async Task AnAnsweredRequest_SaysHow(bool approve, Status expected)
    {
        var chat = await AnnaIsAskedAsync();
        await chat.AnswerAsync(Anna, "c1", approve);

        (await ApprovalsAsync(chat)).ShouldBe([("c1", expected, null, Anna)]);
    }

    [Fact]
    public async Task ARequestTheirNewMessageCancelled_SaysSo()
    {
        var chat = await AnnaIsAskedAsync();
        await chat.SayAsync(Anna, "never mind");

        (await ApprovalsAsync(chat)).ShouldBe([("c1", Status.Cancelled, Why.NotAnswered, Anna)]);
    }

    [Fact]
    public async Task ARequestRunElsewhere_SaysSo()
    {
        var chat = await AnnaIsAskedAsync();
        chat.Replies(Call("c2"));
        await chat.SayAsync(Ben, "add 5 to home");
        await chat.AnswerAsync(Ben, "c2", approve: true);

        (await ApprovalsAsync(chat)).ShouldBe(
            [("c1", Status.Cancelled, Why.SameAction, Anna), ("c2", Status.Approved, null, Ben)]);
    }

    [Fact]
    public async Task AnApprovalWhoseRunSavedNothing_IsUnconfirmed()
    {
        var chat = await AnnaIsAskedAsync();
        chat.IsBlocked();
        await chat.AnswerAsync(Anna, "c1", approve: true);

        (await ApprovalsAsync(chat)).ShouldBe([("c1", Status.Unconfirmed, null, Anna)]);
    }

    [Fact]
    public async Task AnAnswerOnALaterPage_IsStillKnown()
    {
        var chat = await AnnaIsAskedAsync();
        await chat.SayAsync(Ben, "question");
        await chat.AnswerAsync(Anna, "c1", approve: true);

        // The user's message and the reply that asked.
        var page = await ReadAsync(chat, take: 2);

        page.SelectMany(m => m.ToolApprovals).Single().Status.ShouldBe(Status.Approved);
    }

    [Fact]
    public async Task TheResponse_NamesTheAsker()
    {
        var chat = await AnnaIsAskedAsync();

        var models = await ConversationResponseModelFactory.MapMessagesAsync(
            ConversationEndpointFixture.Mapper(),
            ConversationEndpointFixture.Users((Anna, "Anna")),
            await ReadAsync(chat));

        var approval = models.SelectMany(m => m.ToolApprovals).Single();
        (approval.ToolCallId, approval.Status, approval.CancelReason, approval.UserKey, approval.UserName)
            .ShouldBe(("c1", "Waiting", null, Anna, "Anna"));
    }

    [Theory]
    [InlineData(AIConversationShareScopeMode.Live, 1)]
    [InlineData(AIConversationShareScopeMode.Snapshot, 0)]
    public async Task AViewer_IsToldWhereARequestStands_UnlessTheyReadASnapshot(AIConversationShareScopeMode mode, int told)
    {
        var chat = await AnnaIsAskedAsync();
        // The mark is news from after a snapshot was taken, like the status.
        chat.Close(new Dictionary<string, AIToolApprovalClosure> { ["ficc_c1"] = AIToolApprovalClosure.AccessChanged });
        var viewer = Guid.NewGuid();
        var shares = new Mock<IAIConversationShareRepository>();
        shares.Setup(r => r.GetActiveShareAsync(chat.ConversationId, viewer, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIConversationShare
            {
                ConversationId = chat.ConversationId,
                SharedWithUserKey = viewer,
                ScopeMode = mode,
                CutoffMessageId = chat.Rows[^1].Id,
            });
        var user = new Mock<IUser>();
        user.Setup(x => x.Key).Returns(viewer);
        var security = new Mock<IBackOfficeSecurityAccessor>();
        security.Setup(x => x.BackOfficeSecurity!.CurrentUser).Returns(user.Object);
        var service = new AIConversationShareReadService(
            shares.Object, chat.Repository, security.Object, TestRedactor.Create(), Mock.Of<IAIConversationAccessService>());

        var read = await service.GetSharedConversationAsync(chat.ConversationId);

        read.ShouldNotBeNull().Messages.SelectMany(m => m.ToolApprovals).Count().ShouldBe(told);
        string.Join("", read!.Value.Messages.Select(m => m.ContentJson))
            .Contains("approvalClosed", StringComparison.Ordinal)
            .ShouldBe(told == 1);
    }
}
