using Microsoft.Extensions.DependencyInjection;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Conversations.Persistence.Conversations;
using Umbraco.AI.Agent.Conversations.Persistence.Notifications;
using Umbraco.AI.Agent.Conversations.Persistence.Projects;
using Umbraco.AI.Agent.Extensions;
using Umbraco.AI.Core.Configuration;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Persistence.EFCore.Scoping;
using Umbraco.Extensions;

namespace Umbraco.AI.Agent.Conversations.Persistence.Configuration;

/// <summary>
/// Extension methods for registering Umbraco.AI.Agent.Conversations persistence.
/// </summary>
public static class UmbracoBuilderExtensions
{
    /// <summary>
    /// Adds the Conversations EF Core persistence (DbContext + migration notification handler).
    /// </summary>
    /// <param name="builder">The Umbraco builder.</param>
    /// <returns>The builder for chaining.</returns>
    public static IUmbracoBuilder AddUmbracoAIConversationsPersistence(this IUmbracoBuilder builder)
    {
        // Resolve AI connection string upfront (falls back to Umbraco CMS connection).
        var (aiConnectionString, aiProviderName) = AIConnectionStringResolver.Resolve(builder.Config);

        builder.Services.AddUmbracoDbContext<UmbracoAIConversationsDbContext>(
            (options, connectionString, providerName, serviceProvider) =>
            {
                UmbracoAIConversationsDbContext.ConfigureProvider(options, aiConnectionString ?? connectionString, aiProviderName ?? providerName);
            },
            shareUmbracoConnection: aiConnectionString is null);

        // Conversation/message repository (EF Core) + its factory, which reuses the core resource-type
        // collection and editable-model serializer for schema-driven settings (de)serialization.
        builder.Services.AddSingleton<AIConversationEntityFactory>();
        builder.Services.AddSingleton<IAIConversationRepository, EFCoreAIConversationRepository>();

        // Conversation share repository (EF Core) — see IAIConversationShareRepository's doc comment
        // for why this stays separate from the conversation repository above.
        builder.Services.AddSingleton<IAIConversationShareRepository, EFCoreAIConversationShareRepository>();

        // One reply at a time per conversation. The clock is the registered TimeProvider, if a host has one.
        builder.Services.AddSingleton<IAIConversationRunLock>(sp => new AIConversationRunLock(
            sp.GetRequiredService<IEFCoreScopeProvider<UmbracoAIConversationsDbContext>>(),
            sp.GetService<TimeProvider>() ?? TimeProvider.System));

        // Tell the file store's retention sweep that a persisted conversation's attachments should not
        // age out on a fixed clock — see ConversationFileThreadLifecycleProvider.
        builder.AIFileThreadLifecycleProviders().Append<ConversationFileThreadLifecycleProvider>();

        // Project repository (EF Core) + its factory, which reuses the core resource-type collection
        // and editable-model serializer for schema-driven settings (de)serialization.
        builder.Services.AddSingleton<AIProjectFactory>();
        builder.Services.AddSingleton<IAIProjectRepository, EFCoreAIProjectRepository>();
        builder.Services.AddSingleton<IAIProjectShareRepository, EFCoreAIProjectShareRepository>();

        // Register migration notification handler.
        builder.AddNotificationAsyncHandler<PostRuntimePremigrationsUpgradeNotification, RunConversationsMigrationNotificationHandler>();

        return builder;
    }
}
