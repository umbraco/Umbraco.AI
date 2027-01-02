using Microsoft.Extensions.DependencyInjection;

using Moq;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Copilot.Workspace.Core;
using Umbraco.AI.Agent.Copilot.Workspace.Core.Memory;
using Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Memory;

/// <summary>
/// The memory resolver over the real access service and mocked repositories: one chat and one project, and
/// one user (<see cref="MemberAccessFixture.UserKey"/>) whose shares each spec sets up.
/// </summary>
internal sealed class MemoryAccessFixture
{
    private readonly Mock<IUserService> _users = new();

    public MemberAccessFixture Members { get; } = new();

    public AIMemorySpace ChatSpace => new(WorkspaceMemorySpaceTypes.Conversation, Members.ConversationId);

    public AIMemorySpace ProjectSpace => new(WorkspaceMemorySpaceTypes.Project, Members.ProjectId);

    public WorkspaceMemorySpaceResolver Resolver
    {
        get
        {
            var services = new ServiceCollection();
            services.AddScoped<IAIConversationAccessService>(_ => Members.Access);
            var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            return new(provider.GetRequiredService<IServiceScopeFactory>(), _users.Object);
        }
    }

    public MemoryAccessFixture WithSection(Guid userKey, bool hasWorkspaceSection = true)
    {
        var user = new Mock<IUser>();
        user.SetupGet(u => u.AllowedSections)
            .Returns(hasWorkspaceSection ? [CopilotWorkspaceConstants.Sections.CopilotWorkspace] : ["content"]);
        _users.Setup(s => s.GetAsync(userKey)).ReturnsAsync(user.Object);
        return this;
    }

    /// <summary>The chat is in the project and its starter has been removed from it.</summary>
    public MemoryAccessFixture StarterRemoved()
    {
        Members.Conversation.ProjectId = Members.ProjectId;
        Members.Conversations.Setup(r => r.IsProjectConversationOwnerAsync(
                Members.ProjectId, Members.OwnerKey, Members.ProjectOwnerKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        return this;
    }

    public async Task<(bool Read, bool Write)> AccessAsync(AIMemorySpace space, Guid userKey)
    {
        var resolver = Resolver;
        return (await resolver.CanReadSpaceAsync(space, userKey), await resolver.CanWriteSpaceAsync(space, userKey));
    }
}
