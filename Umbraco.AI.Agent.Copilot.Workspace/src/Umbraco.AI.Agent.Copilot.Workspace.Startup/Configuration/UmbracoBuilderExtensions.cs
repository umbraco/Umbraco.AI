using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Conversations.Extensions;
using Umbraco.AI.Agent.Conversations.Persistence.Configuration;
using Umbraco.AI.Agent.Conversations.Web.Configuration;
using Umbraco.AI.Agent.Copilot.Workspace.Core.Configuration;
using Umbraco.AI.Agent.Copilot.Workspace.Core.Memory;
using Umbraco.AI.Agent.Copilot.Workspace.Web.Configuration;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Agent.Extensions;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Extensions;

namespace Umbraco.AI.Agent.Copilot.Workspace.Extensions;

/// <summary>
/// Extension methods for adding all Umbraco.AI.Agent.Copilot.Workspace services (the Workspace surface/UI
/// plus its Conversations persistence backend).
/// </summary>
public static class UmbracoBuilderExtensions
{
    /// <summary>
    /// Adds all Copilot Workspace services to the builder.
    /// </summary>
    /// <param name="builder">The Umbraco builder.</param>
    /// <returns>The builder for chaining.</returns>
    public static IUmbracoBuilder AddUmbracoAICopilotWorkspace(this IUmbracoBuilder builder)
    {
        // Conversations backend (reusable persistence sub-packages).
        builder.AddUmbracoAIConversationsCore();
        builder.AddUmbracoAIConversationsPersistence();
        builder.AddUmbracoAIConversationsWeb();

        // Copilot Workspace surface + web layer.
        builder.AddUmbracoAICopilotWorkspaceCore();
        builder.AddUmbracoAICopilotWorkspaceWeb();

        // Project and shared-chat memory spaces: ahead of the built-in user-agent fallback so it stays last.
        AddWorkspaceMemorySpaceResolvers(builder.AIMemorySpaceResolvers());

        // Memory goes with the project or shared chat it belongs to.
        builder.AddNotificationAsyncHandler<AIProjectDeletedNotification, ProjectDeletedMemoryHandler>();
        builder.AddNotificationAsyncHandler<AIConversationDeletedNotification, ConversationDeletedMemoryHandler>();

        return builder;
    }

    /// <summary>
    /// Inserts the Workspace resolver ahead of the built-in user-agent fallback so the fallback stays last.
    /// </summary>
    /// <remarks>
    /// Extracted so a test can assert on the real registration order.
    /// </remarks>
    internal static void AddWorkspaceMemorySpaceResolvers(AIMemorySpaceResolverCollectionBuilder resolvers)
        => resolvers.InsertBefore<UserAgentMemorySpaceResolver, WorkspaceMemorySpaceResolver>();
}
