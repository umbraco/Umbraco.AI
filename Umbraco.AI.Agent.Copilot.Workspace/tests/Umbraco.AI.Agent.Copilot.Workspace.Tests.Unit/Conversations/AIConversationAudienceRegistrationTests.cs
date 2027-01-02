using Microsoft.Extensions.DependencyInjection;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Extensions;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Core.Chat;
using Umbraco.Cms.Core.DependencyInjection;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

/// <summary>
/// The agent's memory finds out who can write in a chat only if the chat store registers the answer.
/// </summary>
public class AIConversationAudienceRegistrationTests
{
    [Fact]
    public void TheConversationsCore_RegistersWhoCanWrite()
    {
        var services = new ServiceCollection();
        var builder = new Mock<IUmbracoBuilder>();
        builder.Setup(b => b.Services).Returns(services);
        builder.Setup(b => b.WithCollectionBuilder<AIChatMiddlewareCollectionBuilder>())
            .Returns(new AIChatMiddlewareCollectionBuilder());

        builder.Object.AddUmbracoAIConversationsCore();

        services.Single(s => s.ServiceType == typeof(IAIConversationAudience))
            .ImplementationType.ShouldBe(typeof(AIConversationAudience));
    }
}
