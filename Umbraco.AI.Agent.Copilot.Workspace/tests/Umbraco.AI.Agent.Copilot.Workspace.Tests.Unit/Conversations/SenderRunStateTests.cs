// R24 - Saved session state and tool approvals are kept per sender
using System.Text.Json;

using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Core.FileStore;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

using Xunit;

using static Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations.ResentTurnFixtures;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

public class SenderRunStateTests
{
    private static readonly Guid ConversationId = Guid.NewGuid();
    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly Guid Member = Guid.NewGuid();

    private readonly AIConversation _conversation = new() { Id = ConversationId, UserKey = Owner };
    private readonly Mock<IAIConversationRepository> _repository = new();
    private readonly List<AIMessage> _rows = [];
    private string? _stored;
    private Guid _signedIn = Member;

    public SenderRunStateTests()
    {
        _repository.Setup(x => x.GetByIdAsync(ConversationId, It.IsAny<CancellationToken>())).ReturnsAsync(_conversation);
        _repository.Setup(x => x.GetMessagesAsync(ConversationId, It.IsAny<CancellationToken>())).ReturnsAsync(() => _rows.ToList());
        _repository.Setup(x => x.GetSessionStateJsonAsync(ConversationId, It.IsAny<CancellationToken>())).ReturnsAsync(() => _stored);
        _repository
            .Setup(x => x.UpdateSessionStateJsonAsync(ConversationId, It.IsAny<Func<string?, Guid, string?>>(), It.IsAny<CancellationToken>()))
            .Callback((Guid _, Func<string?, Guid, string?> update, CancellationToken _) => _stored = update(_stored, _conversation.UserKey))
            .Returns(Task.CompletedTask);
    }

    private ConversationChatHistoryProvider Provider
    {
        get
        {
            var security = new Mock<IBackOfficeSecurity>();
            security.SetupGet(x => x.CurrentUser).Returns(() => Mock.Of<IUser>(u => u.Key == _signedIn));
            return new ConversationChatHistoryProvider(
                _repository.Object,
                Mock.Of<IAIFileStore>(),
                Mock.Of<IAIRuntimeContextAccessor>(),
                NullLogger<ConversationChatHistoryProvider>.Instance,
                Repairer(_repository.Object),
                Mock.Of<IBackOfficeSecurityAccessor>(a => a.BackOfficeSecurity == security.Object),
                Mock.Of<IUserService>(),
                TestRedactor.Create());
        }
    }

    private static JsonElement State(string mark) => JsonSerializer.SerializeToElement(new { mark });

    private async Task<string?> LoadedByAsync(Guid sender)
    {
        _signedIn = sender;
        return (await Provider.GetSessionStateAsync(ConversationId))?.GetProperty("mark").GetString();
    }

    private async Task SaveByAsync(Guid sender, string mark)
    {
        _signedIn = sender;
        await Provider.SaveSessionStateAsync(ConversationId, State(mark));
    }

    [Fact]
    public async Task EachSender_LoadsTheirOwnState()
    {
        await SaveByAsync(Owner, "owner");
        await SaveByAsync(Member, "member");

        (await LoadedByAsync(Owner)).ShouldBe("owner");
    }

    [Fact]
    public async Task ASenderWithNoRunYet_LoadsNoState()
    {
        await SaveByAsync(Owner, "owner");

        (await LoadedByAsync(Member)).ShouldBeNull();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StateStoredBeforeSenders_IsTheOwners(bool asOwner)
    {
        _stored = """{"mark":"old"}""";

        (await LoadedByAsync(asOwner ? Owner : Member)).ShouldBe(asOwner ? "old" : null);
    }

    [Fact]
    public async Task StateStoredBeforeSenders_StaysTheOwnersWhenAMemberSaves()
    {
        _stored = """{"mark":"old"}""";

        await SaveByAsync(Member, "member");

        (await LoadedByAsync(Owner)).ShouldBe("old");
    }

    [Fact]
    public async Task StateKeptAtAHandOver_IsNotTheNewOwners()
    {
        _stored = AIConversationSessionStates.KeepUnderOwner("""{"mark":"old"}""", Owner);
        _conversation.UserKey = Member;

        (await LoadedByAsync(Member)).ShouldBeNull();
    }

    private void StoredApprovalRequestBy(Guid sender, bool answered = false)
    {
        var request = new ToolApprovalRequestContent("req-1", new FunctionCallContent("call-1", "delete_umbraco_content"));
        var user = Row(User("u1", "Delete it"), 1);
        user.SenderUserKey = sender;
        _rows.Add(user);
        _rows.Add(Row(new ChatMessage(ChatRole.Assistant, [request]), 2));
        if (answered)
        {
            _rows.Add(Row(new ChatMessage(ChatRole.User, [request.CreateResponse(approved: true)]), 3));
        }
    }

    private async Task<int> ApprovalsForAsync(Guid sender)
    {
        _signedIn = sender;
        return (await Provider.GetApprovalToolCallsAsync(ConversationId, ["call-1"])).Count;
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task APendingApproval_IsFoundOnlyForTheSenderWhoseRunAsked(bool own, int expected)
    {
        StoredApprovalRequestBy(Member);

        (await ApprovalsForAsync(own ? Member : Owner)).ShouldBe(expected);
    }

    [Fact]
    public async Task AnAnsweredApproval_IsNotFoundAgain()
    {
        StoredApprovalRequestBy(Member, answered: true);

        (await ApprovalsForAsync(Member)).ShouldBe(0);
    }

    [Fact]
    public async Task APendingApprovalFromBeforeSenders_IsNotTheNewOwners()
    {
        var request = new ToolApprovalRequestContent("req-1", new FunctionCallContent("call-1", "delete_umbraco_content"))
        {
            AdditionalProperties = new() { ["umbraco.ai.runSender"] = Owner.ToString() },
        };
        _rows.Add(Row(new ChatMessage(ChatRole.Assistant, [request]), 1));
        _conversation.UserKey = Member;

        (await ApprovalsForAsync(Member)).ShouldBe(0);
    }
}
