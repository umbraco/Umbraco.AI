using System.Text.Json;

using Microsoft.Extensions.AI;

using Moq;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Core.FileStore;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Security;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

// One chat owned by OwnerKey, optionally in a project owned by ProjectOwnerKey, with the real access
// service, conversation service and share service over mocked repositories.
internal sealed class MemberAccessFixture
{
    public const string HeldText = "Always sign off emails with Best regards, Anna";

    public Guid OwnerKey { get; } = Guid.NewGuid();

    public Guid ProjectOwnerKey { get; } = Guid.NewGuid();

    public Guid UserKey { get; } = Guid.NewGuid();

    public Guid ConversationId { get; } = Guid.NewGuid();

    public Guid ProjectId { get; } = Guid.NewGuid();

    public Mock<IAIConversationRepository> Conversations { get; } = new();

    public Mock<IAIConversationShareRepository> Shares { get; } = new();

    public Mock<IAIProjectRepository> Projects { get; } = new();

    public Mock<IAIProjectShareRepository> ProjectShares { get; } = new();

    public AIConversation Conversation { get; }

    private readonly Mock<IUser> _user = new();

    public MemberAccessFixture()
    {
        Conversation = new AIConversation { Id = ConversationId, UserKey = OwnerKey };
        Conversations.Setup(r => r.GetByIdAsync(ConversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Conversation);
        Conversations.Setup(r => r.GetMessagesAsync(ConversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        Projects.Setup(r => r.GetByIdAsync(ProjectId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIProject { Id = ProjectId, UserKey = ProjectOwnerKey, Name = "Project" });
        SignIn(UserKey);
    }

    public void SignIn(Guid userKey) => _user.Setup(u => u.Key).Returns(userKey);

    public MemberAccessFixture ChatShared(AIConversationShareScopeMode scopeMode, bool revoked = false)
    {
        Shares.Setup(r => r.GetActiveShareAsync(ConversationId, UserKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIConversationShare
            {
                ConversationId = ConversationId,
                SharedWithUserKey = UserKey,
                ScopeMode = scopeMode,
                DateRevoked = revoked ? DateTime.UtcNow : null,
            });
        return this;
    }

    // The starter still collaborates on the project, so they keep the owner's controls.
    public MemberAccessFixture InProject()
    {
        Conversation.ProjectId = ProjectId;
        Conversations.Setup(r => r.IsProjectConversationOwnerAsync(
                ProjectId, OwnerKey, OwnerKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        return this;
    }

    public MemberAccessFixture ProjectShared(AIConversationShareScopeMode scopeMode, bool revoked = false)
    {
        ProjectShares.Setup(r => r.GetActiveShareAsync(ProjectId, UserKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIProjectShare
            {
                ProjectId = ProjectId,
                SharedWithUserKey = UserKey,
                ScopeMode = scopeMode,
                DateRevoked = revoked ? DateTime.UtcNow : null,
            });
        return this;
    }

    public AIConversationAccessService Access =>
        new(Conversations.Object, Shares.Object, Projects.Object, ProjectShares.Object);

    private IBackOfficeSecurityAccessor Accessor
    {
        get
        {
            var security = new Mock<IBackOfficeSecurity>();
            security.Setup(s => s.CurrentUser).Returns(_user.Object);
            var accessor = new Mock<IBackOfficeSecurityAccessor>();
            accessor.Setup(a => a.BackOfficeSecurity).Returns(security.Object);
            return accessor.Object;
        }
    }

    // Who can change the held memory's space. To anyone else it is invisible, as IAIMemoryService answers.
    public HashSet<Guid> CanChangeHeldMemory { get; } = [];

    public AIConversationService Service
    {
        get
        {
            var memories = new Mock<IAIMemoryService>();
            memories.Setup(s => s.GetMemoryAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((Guid _, Guid userKey, CancellationToken _) => CanChangeHeldMemory.Contains(userKey)
                    ? Attempt<AIMemory?, AIMemoryOperationStatus>.Succeed(
                        AIMemoryOperationStatus.Success,
                        new AIMemory { Text = HeldText, SpaceType = "conversation", Status = AIMemoryStatus.Held })
                    : Attempt<AIMemory?, AIMemoryOperationStatus>.Fail(AIMemoryOperationStatus.NotFound));

            return new AIConversationService(
                Conversations.Object,
                Mock.Of<IAIFileStore>(),
                Accessor,
                Mock.Of<IEventAggregator>(),
                ResentTurnFixtures.Repairer(Conversations.Object),
                Access,
                TestRedactor.Create(memories.Object),
                TestAttachmentGuard.Unused(), TestRunLock.Free(), new Mock<ICoreScopeProvider>().Object);
        }
    }

    public AIConversationShareService ShareService =>
        ShareServiceFactory.Create(Shares.Object, Service, Accessor, Mock.Of<IEventAggregator>());

    public void Stores(params ChatMessage[] messages)
    {
        var rows = messages
            .Select((message, index) => AIStoredMessageMapper.WithMessage(
                new AIMessage
                {
                    Id = Guid.NewGuid(),
                    ConversationId = ConversationId,
                    Sequence = index + 1,
                    Role = message.Role.Value,
                },
                message))
            .ToList();
        Conversations.Setup(r => r.GetMessagesAsync(ConversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(rows);
    }

    // A remember call and its held result, then one more message.
    public void StoresAHeldMemory()
        => Stores(
            new ChatMessage(ChatRole.Assistant,
            [
                new FunctionCallContent("call-1", AIMemoryTools.RememberName,
                    new Dictionary<string, object?> { ["text"] = HeldText }),
            ]),
            new ChatMessage(ChatRole.Tool,
            [
                new FunctionResultContent("call-1",
                    JsonSerializer.Serialize(new { status = "held", memory = new { id = Guid.NewGuid(), text = HeldText } })),
            ]),
            new ChatMessage(ChatRole.User, "Thanks"));

    public void StoresARepeatedTurn()
    {
        var rows = ResentTurnFixtures.Rows(
            ResentTurnFixtures.User("u1"),
            ResentTurnFixtures.Call("a1", "C"),
            ResentTurnFixtures.Result("t1", ("C", ResentTurnFixtures.StandIn)),
            ResentTurnFixtures.User("u1"),
            ResentTurnFixtures.Call("a2", "C"),
            ResentTurnFixtures.Result("t2", ("C", "real")));
        Conversations.Setup(r => r.GetMessagesAsync(ConversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(rows);
    }

}
