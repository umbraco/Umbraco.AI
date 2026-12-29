using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Extensions;
using Umbraco.AI.Core.Chat;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

/// <summary>
/// The stream controller's public constructor can't take the internal run coordinator, so it asks the
/// application's root provider for it, which refuses a scoped service.
/// </summary>
public class RunCoordinatorRegistrationTests
{
    [Fact]
    public void TheRunCoordinator_ResolvesFromTheRootProvider()
    {
        var services = new ServiceCollection();
        var builder = new Mock<IUmbracoBuilder>();
        builder.Setup(b => b.Services).Returns(services);
        builder.Setup(b => b.WithCollectionBuilder<AIChatMiddlewareCollectionBuilder>())
            .Returns(new AIChatMiddlewareCollectionBuilder());
        builder.Object.AddUmbracoAIConversationsCore();

        // Only the coordinator's own registration, with stand-ins for what it needs.
        var registration = services.Single(s => s.ServiceType == typeof(AIConversationRunCoordinator));
        var root = new ServiceCollection()
            .AddSingleton(Mock.Of<IAIConversationRepository>())
            .AddSingleton(Mock.Of<IAIConversationRunLock>())
            .AddSingleton(Mock.Of<IBackOfficeSecurityAccessor>())
            .AddSingleton(Mock.Of<IUserService>())
            .AddSingleton<ILogger<AIConversationRunCoordinator>>(NullLogger<AIConversationRunCoordinator>.Instance);
        root.Add(registration);

        using var provider = root.BuildServiceProvider(validateScopes: true);

        provider.GetRequiredService<AIConversationRunCoordinator>().ShouldNotBeNull();
    }
}
