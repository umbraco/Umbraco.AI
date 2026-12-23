using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;

using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

/// <summary>
/// Maps <see cref="CopilotWorkspaceHub"/>, with the CMS's own transport settings for backoffice hubs.
/// </summary>
/// <remarks>
/// One server only: there is no SignalR backplane.
/// </remarks>
internal sealed class CopilotWorkspaceHubRoutes : SignalRRoutesBase
{
    // Under /umbraco/, the only path the backoffice token is read on.
    internal const string Path = "/umbraco/ai/copilot-workspace-hub";

    public CopilotWorkspaceHubRoutes(IRuntimeState runtimeState, IOptions<SignalRSettings> signalRSettings)
        : base(runtimeState, signalRSettings)
    {
    }

    public void CreateRoutes(IEndpointRouteBuilder endpoints)
    {
        if (RuntimeState.Level is RuntimeLevel.Install or RuntimeLevel.Upgrade or RuntimeLevel.Upgrading or RuntimeLevel.Run)
        {
            endpoints.MapHub<CopilotWorkspaceHub>(Path, ConfigureOptions);
        }
    }

    private void ConfigureOptions(HttpConnectionDispatcherOptions options)
    {
        ConfigureHubEndpoint(options);

        // A connection never outlives its token, which REST calls would refuse too.
        options.CloseOnAuthenticationExpiration = true;
    }
}
