using Moq;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Copilot.Workspace.Core;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Hubs;

// Users and their access to chats, behind mocks of the two services the hub asks.
internal sealed class HubFixture
{
    private readonly Dictionary<Guid, IUser> _users = [];
    private readonly Dictionary<(Guid Conversation, Guid User), AIConversationAccessLevel> _levels = [];

    public HubFixture()
    {
        Users.Setup(s => s.GetAsync(It.IsAny<Guid>()))
            .ReturnsAsync((Guid key) => _users.GetValueOrDefault(key));
        Access.Setup(a => a.GetConversationAccessAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid conversationId, Guid userKey, CancellationToken _)
                => _levels.GetValueOrDefault((conversationId, userKey)));
        Conversations.Setup(r => r.GetOpenApprovalsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid conversationId, CancellationToken _)
                => (IReadOnlyCollection<AIOpenApproval>)(OpenApprovals.GetValueOrDefault(conversationId)?.ToArray() ?? []));
    }

    public Mock<IUserService> Users { get; } = new();

    public Mock<IAIConversationAccessService> Access { get; } = new();

    public Mock<IAIConversationRepository> Conversations { get; } = new();

    /// <summary>The approval requests waiting, by chat.</summary>
    public Dictionary<Guid, List<AIOpenApproval>> OpenApprovals { get; } = [];

    public Guid AddUser(string name = "Priya Shah", bool approved = true, bool lockedOut = false, bool section = true)
    {
        var key = Guid.NewGuid();
        var user = new Mock<IUser>();
        user.Setup(u => u.Key).Returns(key);
        user.Setup(u => u.Name).Returns(name);
        user.Setup(u => u.IsApproved).Returns(approved);
        user.Setup(u => u.IsLockedOut).Returns(lockedOut);
        user.Setup(u => u.AllowedSections)
            .Returns(section ? [CopilotWorkspaceConstants.Sections.CopilotWorkspace] : ["content"]);
        _users[key] = user.Object;
        return key;
    }

    public IUser? User(Guid key) => _users.GetValueOrDefault(key);

    public void RemoveUser(Guid key) => _users.Remove(key);

    public void Grant(Guid conversationId, Guid userKey, AIConversationAccessLevel level)
        => _levels[(conversationId, userKey)] = level;
}
