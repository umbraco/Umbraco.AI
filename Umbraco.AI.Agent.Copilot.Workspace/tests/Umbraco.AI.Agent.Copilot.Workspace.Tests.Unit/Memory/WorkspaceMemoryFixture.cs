using Microsoft.Extensions.DependencyInjection;

using Moq;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Copilot.Workspace.Core;
using Umbraco.AI.Agent.Copilot.Workspace.Core.Memory;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;

using AgentConstants = Umbraco.AI.Agent.Core.Constants;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Memory;

/// <summary>
/// The resolver over its services mocked at their interfaces, for the MEM-14 / MEM-15 specs.
/// </summary>
internal sealed class WorkspaceMemoryFixture
{
    public Mock<IAIProjectService> Projects { get; } = new();
    public Mock<IAIConversationService> Conversations { get; } = new();
    public Mock<IAIConversationShareService> Shares { get; } = new();
    public Mock<IUserService> Users { get; } = new();
    public Mock<IAIConversationAccessService> Access { get; } = new();

    /// <summary>
    /// Registers the mocks with the lifetimes the real services have: the conversation services scoped,
    /// the user service singleton. A provider built with scope validation then rejects a singleton
    /// that holds a scoped service.
    /// </summary>
    public void RegisterServices(IServiceCollection services)
    {
        services.AddScoped(_ => Projects.Object);
        services.AddScoped(_ => Conversations.Object);
        services.AddScoped(_ => Shares.Object);
        services.AddScoped(_ => Access.Object);
        services.AddSingleton(Users.Object);
    }

    public WorkspaceMemorySpaceResolver Resolver
    {
        get
        {
            var services = new ServiceCollection();
            RegisterServices(services);
            var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
            return new(provider.GetRequiredService<IServiceScopeFactory>(), Users.Object);
        }
    }

    public WorkspaceMemoryFixture WithUser(Guid userKey, bool hasWorkspaceSection = true)
    {
        var user = new Mock<IUser>();
        user.SetupGet(u => u.AllowedSections)
            .Returns(hasWorkspaceSection ? [CopilotWorkspaceConstants.Sections.CopilotWorkspace] : ["content"]);
        Users.Setup(s => s.GetAsync(userKey)).ReturnsAsync(user.Object);
        return this;
    }

    /// <summary>The project exists for the acting user only when they own it (the real service's rule).</summary>
    public WorkspaceMemoryFixture WithProject(Guid projectId, Guid ownerKey, Guid actingUserKey)
    {
        Projects.Setup(s => s.GetProjectAsync(projectId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ownerKey == actingUserKey ? new AIProject { Id = projectId, UserKey = ownerKey } : null);
        return this;
    }

    public WorkspaceMemoryFixture WithConversation(Guid conversationId, Guid ownerKey, Guid actingUserKey, bool everShared = true)
    {
        Conversations.Setup(s => s.GetConversationAsync(conversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ownerKey == actingUserKey ? new AIConversation { Id = conversationId, UserKey = ownerKey } : null);
        WithOwnerControls(conversationId, ownerKey);
        Shares.Setup(s => s.ConversationHasEverBeenSharedAsync(conversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(everShared);
        return this;
    }

    /// <summary>The user has the owner's controls on the chat, whether or not they started it.</summary>
    public WorkspaceMemoryFixture WithOwnerControls(Guid conversationId, Guid userKey)
    {
        Access.Setup(a => a.GetConversationAccessAsync(conversationId, userKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(AIConversationAccessLevel.Owner);
        return this;
    }

    /// <summary>The user's share on the chat: only an active Live share counts (Snapshot, revoked or none is false).</summary>
    public WorkspaceMemoryFixture WithShare(Guid conversationId, Guid userKey, AIConversationShareScopeMode? activeScopeMode)
    {
        Shares.Setup(s => s.UserHasActiveLiveShareAsync(conversationId, userKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(activeScopeMode == AIConversationShareScopeMode.Live);
        return this;
    }

    public static AIMemorySpaceRunContext Run(Guid? projectId = null, Guid? conversationId = null, Guid? userKey = null)
    {
        var runtime = new AIRuntimeContext([]);
        if (projectId is { } project)
        {
            runtime.SetValue(WorkspaceMemoryContextKeys.ProjectId, project);
        }

        if (conversationId is { } conversation)
        {
            runtime.SetValue(AgentConstants.ContextKeys.ConversationId, conversation);
        }

        return new AIMemorySpaceRunContext { AgentId = Guid.NewGuid(), UserKey = userKey ?? Guid.NewGuid(), RuntimeContext = runtime };
    }
}
