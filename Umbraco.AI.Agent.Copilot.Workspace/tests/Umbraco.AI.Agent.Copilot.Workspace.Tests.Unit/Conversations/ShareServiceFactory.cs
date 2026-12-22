using Moq;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

// The share service with every user known, nobody left with access after a removal and no ambient scope,
// unless a test passes its own.
internal static class ShareServiceFactory
{
    public static AIConversationShareService Create(
        IAIConversationShareRepository shares,
        IAIConversationService conversations,
        IBackOfficeSecurityAccessor accessor,
        IEventAggregator aggregator,
        IAIConversationRepository? repository = null,
        IAIConversationAccessService? access = null,
        IUserService? users = null,
        ICoreScopeProvider? scopes = null)
        => new(
            shares,
            repository ?? Mock.Of<IAIConversationRepository>(),
            conversations,
            access ?? Mock.Of<IAIConversationAccessService>(a =>
                a.GetConversationAccessAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>())
                == Task.FromResult(AIConversationAccessLevel.None)),
            users ?? EveryUser(),
            accessor,
            aggregator,
            scopes ?? Mock.Of<ICoreScopeProvider>());

    private static IUserService EveryUser()
    {
        var users = new Mock<IUserService>();
        users.Setup(u => u.GetAsync(It.IsAny<Guid>())).ReturnsAsync(Mock.Of<IUser>(u => u.IsApproved));
        return users.Object;
    }
}
