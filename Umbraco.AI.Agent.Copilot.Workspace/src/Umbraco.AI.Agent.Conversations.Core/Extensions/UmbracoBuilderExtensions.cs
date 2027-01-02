using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Attachments;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Core.FileStore;
using Umbraco.AI.Agent.Core.Memory;
using Umbraco.AI.Core.Guardrails.Middleware;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.AI.Core.Tools;
using Umbraco.AI.Core.UserData;
using Umbraco.AI.Extensions;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;
using Umbraco.Extensions;

namespace Umbraco.AI.Agent.Conversations.Extensions;

/// <summary>
/// Extension methods for registering Umbraco.AI.Agent.Conversations core services.
/// </summary>
public static class UmbracoBuilderExtensions
{
    /// <summary>
    /// Adds the Conversations core services, including the <see cref="ConversationChatHistoryProvider"/>
    /// persistence bridge.
    /// </summary>
    /// <param name="builder">The Umbraco builder.</param>
    /// <returns>The builder for chaining.</returns>
    public static IUmbracoBuilder AddUmbracoAIConversationsCore(this IUmbracoBuilder builder)
    {
        // Prevent duplicate registration.
        if (builder.Services.Any(x => x.ServiceType == typeof(ConversationChatHistoryProvider)))
        {
            return builder;
        }

        // Records what a run produces, so a stopped or failed one can still be saved. Just outside the guardrails,
        // where it sees only what they let through.
        if (builder.AIChatMiddleware().Has<AIGuardrailChatMiddleware>())
        {
            builder.AIChatMiddleware().InsertAfter<AIGuardrailChatMiddleware, AIRunRecorderChatMiddleware>();
        }
        else
        {
            builder.AIChatMiddleware().Append<AIRunRecorderChatMiddleware>();
        }

        // A single shared instance (holds no session-specific state) — the repository (registered by
        // the persistence layer) and file store (registered by Umbraco.AI.Agent) are resolved lazily.
        // Registered via a factory because the provider's constructor takes the internal
        // IAIConversationRepository.
        builder.Services.AddSingleton<AIRepeatedTurnRepairer>();
        builder.Services.AddSingleton(sp =>
            new ConversationChatHistoryProvider(
                sp.GetRequiredService<IAIConversationRepository>(),
                sp.GetRequiredService<IAIFileStore>(),
                sp.GetRequiredService<IAIRuntimeContextAccessor>(),
                sp.GetRequiredService<ILogger<ConversationChatHistoryProvider>>(),
                sp.GetRequiredService<AIRepeatedTurnRepairer>(),
                sp.GetRequiredService<IBackOfficeSecurityAccessor>(),
                sp.GetRequiredService<IUserService>(),
                sp.GetRequiredService<AIMemoryTextRedactor>(),
                // Registered by the agent's web layer, so absent in a host without it.
                sp.GetService<IAIFileUrlProvider>(),
                sp.GetRequiredService<AIToolCollection>()));

        // What a host's run endpoint asks before a reply: may this user send, and is another reply running.
        // Singleton (it holds nothing per request), so the stream controller's public constructor can resolve it.
        builder.Services.AddSingleton(sp =>
            new AIConversationRunCoordinator(
                sp.GetRequiredService<IAIConversationRepository>(),
                sp.GetRequiredService<IAIConversationRunLock>(),
                sp.GetRequiredService<IBackOfficeSecurityAccessor>(),
                sp.GetRequiredService<IUserService>(),
                sp.GetRequiredService<ILogger<AIConversationRunCoordinator>>()));

        // Answers who can do what with a chat or a project (owner, its shares, its project's shares).
        builder.Services.AddScoped<IAIConversationAccessService, AIConversationAccessService>();

        // One person's list row of one chat, for telling them about it live.
        builder.Services.AddScoped<AIConversationListReader>();
        builder.Services.AddScoped<AIConversationAudienceReader>();

        // Checks what a member adds to someone else's chat or project against their own access.
        builder.Services.AddScoped<AIAttachmentAccessGuard>();

        // Ownership-enforcing services over the internal repositories (repos registered by the
        // persistence layer). Controllers and the stream endpoint go through these, never the repos.
        builder.Services.AddScoped<IAIConversationService, AIConversationService>();
        builder.Services.AddScoped<IAIProjectService, AIProjectService>();

        // Scoped (not singleton) because it uses IBackOfficeSecurityAccessor, which is per-request —
        // same reason the two services above are scoped.
        builder.Services.AddScoped<IAIConversationShareService, AIConversationShareService>();
        builder.Services.AddScoped<IAIProjectShareService, AIProjectShareService>();

        // The recipient-side read path — a separate service from IAIConversationShareService (owner
        // writes) and AIConversationService (owner reads), per ARCHITECTURE.md decision 1. Scoped for
        // the same IBackOfficeSecurityAccessor reason as the services above.
        builder.Services.AddScoped<IAIConversationShareReadService, AIConversationShareReadService>();

        // Blanks memory text out of the messages a person reads or their run sends to the model. Stateless, and the
        // history provider that uses it is a singleton.
        builder.Services.AddSingleton<AIMemoryTextRedactor>();

        // Whether others can write in a chat, which decides whether its runs load personal notes.
        builder.Services.AddSingleton<IAIConversationAudience, AIConversationAudience>();
        builder.Services.AddSingleton<ConversationFileAccess>();

        // Block deleting a project that still owns conversations (mirrors the connection/profile guard).
        builder.AddNotificationAsyncHandler<AIProjectDeletingNotification, AIProjectDeletingNotificationHandler>();

        // A user's pins and own archives go when they do.
        builder.AddNotificationAsyncHandler<UserDeletedNotification, AIUserDeletedConversationStateHandler>();
        builder.AddNotificationAsyncHandler<AIUserDataErasingNotification, AIUserDataErasingConversationStateHandler>();

        return builder;
    }
}
