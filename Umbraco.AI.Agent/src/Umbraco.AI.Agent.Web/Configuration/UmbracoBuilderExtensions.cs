using Microsoft.Extensions.DependencyInjection;
using Umbraco.AI.Agent.Core.FileStore;
using Umbraco.AI.Agent.Web.Api.Management.Agent.Mapping;
using Umbraco.AI.Agent.Web.Api.Management.File;
using Umbraco.AI.Agent.Web.Api.Management.Memory.Mapping;
using Umbraco.AI.Agent.Web.Authorization;
using Umbraco.AI.Extensions;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Mapping;

namespace Umbraco.AI.Agent.Web.Configuration;

/// <summary>
/// Extension methods for configuring Umbraco.AI.Agent.Web services.
/// </summary>
public static class UmbracoBuilderExtensions
{
    /// <summary>
    /// Adds Umbraco.AI.Agent web services to the builder.
    /// </summary>
    /// <param name="builder">The Umbraco builder.</param>
    /// <returns>The builder for chaining.</returns>
    public static IUmbracoBuilder AddUmbracoAIAgentWeb(this IUmbracoBuilder builder)
    {
        // Register file URL provider for serving uploaded files
        builder.Services.AddSingleton<IAIFileUrlProvider, AIFileUrlProvider>();

        // Declare this add-on's own permission policy; core keeps no list of add-on rights
        builder.Services.AddAuthorization(AIAgentAuthorizationPolicies.Register);

        // Register map definitions
        builder.WithCollectionBuilder<MapDefinitionCollectionBuilder>()
            .Add<AgentMapDefinition>()
            .Add<MemoryMapDefinition>();

        // Participate in the shared Umbraco AI Management API document. The core Umbraco.AI.Web caller
        // registers the document; this call ensures named JSON options are applied for our controllers.
        builder.WithUmbracoAIManagementApi(
            Constants.ManagementApi.ApiName,
            Constants.ManagementApi.ApiTitle,
            $"Describes the {Constants.ManagementApi.ApiTitle} available for managing AI connections, profiles, and providers when authenticated as a backoffice user.");

        return builder;
    }
}
