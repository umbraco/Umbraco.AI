using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Common;
using Umbraco.AI.Agent.Copilot.Workspace.Core;
using Umbraco.AI.Agent.Copilot.Workspace.Core.Authorization;
using Umbraco.AI.Agent.Copilot.Workspace.Web.Authorization;
using Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;
using Umbraco.AI.Agent.Copilot.Workspace.Web.NotificationHandlers;
using Umbraco.AI.Extensions;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Web.Common.ApplicationBuilder;
using Umbraco.Extensions;

namespace Umbraco.AI.Agent.Copilot.Workspace.Web.Configuration;

/// <summary>
/// Extension methods for registering the Copilot Workspace web layer.
/// </summary>
public static class UmbracoBuilderExtensions
{
    /// <summary>
    /// Adds the Copilot Workspace web layer: the section-access authorization policy (which also gates
    /// the Conversations CRUD API — F-SEC), and (Phase 4) the section-gated persisted stream endpoint +
    /// authenticated file endpoint + the <c>ai-copilot-workspace-management</c> OpenAPI document.
    /// </summary>
    /// <param name="builder">The Umbraco builder.</param>
    /// <returns>The builder for chaining.</returns>
    public static IUmbracoBuilder AddUmbracoAICopilotWorkspaceWeb(this IUmbracoBuilder builder)
    {
        builder.Services.AddSingleton<IAuthorizationHandler, CopilotWorkspaceSectionAuthorizationHandler>();
        builder.Services.AddAuthorizationBuilder()
            .AddPolicy(CopilotWorkspaceAuthorizationPolicies.SectionAccessCopilotWorkspace, policy =>
            {
                policy.Requirements.Add(new CopilotWorkspaceSectionRequirement());
            });

        // Register the single product OpenAPI document. The Workspace stream/file controllers bind to it
        // via a compile-time [MapToApi]; the host-agnostic Conversations CRUD controllers are bound to it
        // (and gated behind the section policy) by the convention below (house one-doc-per-product).
        builder.WithUmbracoAIManagementApi(
            CopilotWorkspaceConstants.ManagementApi.ApiName,
            CopilotWorkspaceConstants.ManagementApi.ApiTitle,
            "Describes the Umbraco AI Copilot Workspace Management API for conversations, projects, and " +
            "persisted streaming, available when authenticated as a backoffice user with Copilot Workspace access.",
            configureOptions: options => options.AddSchemaTransformer<OptionalIsArchivedSchemaTransformer>());

        // Bind the reusable Conversations/Projects controllers into this product's document + section
        // policy at runtime, so the Conversations web assembly carries no Copilot Workspace dependency.
        builder.Services.Configure<MvcOptions>(options =>
            options.Conventions.Add(new CopilotWorkspaceConversationsApiConvention()));

        // Reject saving a conversation whose named agent can't run in Workspace. The check lives here, not
        // in the host-agnostic Conversations layer, because only the host knows its surface.
        builder.AddNotificationAsyncHandler<AIConversationSavingNotification, CopilotWorkspaceConversationAgentSavingNotificationHandler>();

        builder.AddCopilotWorkspaceHub();

        // Stream + file controllers are auto-discovered (their DI dependencies — conversation/project
        // services, the ConversationChatHistoryProvider, and the IAIFileStore — are registered by the
        // Conversations core and Agent layers).
        return builder;
    }

    private static void AddCopilotWorkspaceHub(this IUmbracoBuilder builder)
    {
        // The CMS adds SignalR itself; this is for a site that doesn't. Calling it twice is harmless.
        // A queued message of the longest allowed text must fit, however its characters are escaped.
        builder.Services.AddSignalR()
            .AddHubOptions<CopilotWorkspaceHub>(options => options.MaximumReceiveMessageSize = 128 * 1024);

        builder.Services.AddSingleton<CopilotWorkspaceHubConnections>();
        builder.Services.AddSingleton<ICopilotWorkspaceHubAccess, CopilotWorkspaceHubAccess>();
        builder.Services.AddSingleton(sp => new CopilotWorkspaceTypingThrottle(
            sp.GetService<TimeProvider>() ?? TimeProvider.System));

        // Live replies, to the other members watching a chat.
        builder.Services.AddSingleton(sp => new CopilotWorkspaceHubMembers(
            sp.GetRequiredService<ICopilotWorkspaceHubAccess>(),
            sp.GetService<TimeProvider>() ?? TimeProvider.System));
        builder.Services.AddSingleton<CopilotWorkspaceHubBroadcaster>();
        builder.Services.AddSingleton(sp => new CopilotWorkspaceQueues(
            sp.GetRequiredService<CopilotWorkspaceHubConnections>(),
            sp.GetRequiredService<ICopilotWorkspaceHubAccess>(),
            sp.GetRequiredService<CopilotWorkspaceHubMembers>(),
            sp.GetRequiredService<CopilotWorkspaceHubBroadcaster>(),
            sp.GetRequiredService<IUserService>(),
            sp.GetService<TimeProvider>() ?? TimeProvider.System,
            sp.GetRequiredService<ILogger<CopilotWorkspaceQueues>>()));
        builder.Services.AddSingleton(sp => new CopilotWorkspaceRunRelay(
            sp.GetRequiredService<CopilotWorkspaceHubBroadcaster>(),
            sp.GetRequiredService<AIMemoryTextRedactor>(),
            sp.GetRequiredService<IUserService>(),
            sp.GetRequiredService<ILogger<CopilotWorkspaceRunRelay>>(),
            sp.GetRequiredService<CopilotWorkspaceQueues>()));

        // Tells members' tabs when their lists are out of date.
        builder.AddNotificationHandler<AIConversationSavedNotification, CopilotWorkspaceHubListHandler>();
        builder.AddNotificationHandler<AIConversationShareCreatedNotification, CopilotWorkspaceHubListHandler>();
        builder.AddNotificationHandler<AIConversationMembersChangedNotification, CopilotWorkspaceHubListHandler>();
        builder.AddNotificationHandler<AIConversationDeletedNotification, CopilotWorkspaceHubListHandler>();
        builder.AddNotificationHandler<AIProjectSavedNotification, CopilotWorkspaceHubListHandler>();
        builder.AddNotificationHandler<AIProjectShareCreatedNotification, CopilotWorkspaceHubListHandler>();
        builder.AddNotificationHandler<AIProjectMembersChangedNotification, CopilotWorkspaceHubListHandler>();
        builder.AddNotificationHandler<AIProjectDeletedNotification, CopilotWorkspaceHubListHandler>();
        builder.AddNotificationAsyncHandler<AIConversationDeletingNotification, CopilotWorkspaceHubAudienceHandler>();
        builder.AddNotificationAsyncHandler<AIConversationSavingNotification, CopilotWorkspaceHubAudienceHandler>();
        builder.AddNotificationAsyncHandler<AIProjectDeletingNotification, CopilotWorkspaceHubAudienceHandler>();

        builder.Services.AddSingleton<IAuthorizationHandler, CopilotWorkspaceHubOriginHandler>();
        builder.Services.AddAuthorizationBuilder()
            .AddPolicy(CopilotWorkspaceHubOriginRequirement.PolicyName, policy =>
                policy.Requirements.Add(new CopilotWorkspaceHubOriginRequirement()));
        builder.AddNotificationAsyncHandler<UserLogoutSuccessNotification, CopilotWorkspaceHubSignOutHandler>();

        builder.Services.AddSingleton<CopilotWorkspaceHubRoutes>();
        builder.Services.Configure<UmbracoPipelineOptions>(options => options.AddFilter(
            new UmbracoPipelineFilter(nameof(CopilotWorkspaceHubRoutes))
            {
                PostMapEndpoints = endpoints =>
                    endpoints.ServiceProvider.GetRequiredService<CopilotWorkspaceHubRoutes>().CreateRoutes(endpoints),
            }));
    }
}
