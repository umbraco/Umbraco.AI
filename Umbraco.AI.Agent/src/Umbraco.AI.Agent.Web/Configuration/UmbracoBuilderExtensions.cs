using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;
using Umbraco.AI.Agent.Core.FileStore;
using Umbraco.AI.Agent.Web.Api.Management.File;
using Umbraco.AI.Agent.Web.Api.Management.Agent.Mapping;
using Umbraco.AI.Agent.Web.Api.Management.Memory.Mapping;
using Umbraco.AI.Agent.Web.Authorization;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Mapping;
using Umbraco.AI.Extensions;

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

        // Configure Management API
        builder.WithUmbracoAIManagementApi(Constants.ManagementApi.ApiName, options =>
        {
            options.SwaggerDoc(
                Constants.ManagementApi.ApiName,
                new OpenApiInfo
                {
                    Title = Constants.ManagementApi.ApiTitle,
                    Version = "Latest",
                    Description = $"Describes the {Constants.ManagementApi.ApiTitle} available for managing AI connections, profiles, and providers when authenticated as a backoffice user."
                });
        });

        return builder;
    }
}
