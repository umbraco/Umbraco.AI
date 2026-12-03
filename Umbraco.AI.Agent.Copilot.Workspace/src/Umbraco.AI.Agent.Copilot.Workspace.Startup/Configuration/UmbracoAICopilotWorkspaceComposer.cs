using Umbraco.AI.Agent.Copilot.Workspace.Extensions;
using Umbraco.AI.Agent.Startup.Configuration;
using Umbraco.AI.Startup.Configuration;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;

namespace Umbraco.AI.Agent.Copilot.Workspace.Startup.Configuration;

/// <summary>
/// Umbraco Composer for auto-discovery and registration of Umbraco.AI.Agent.Copilot.Workspace services.
/// </summary>
/// <remarks>
/// Composes after the Agent composer so the memory space resolver collection it owns is registered
/// before the Workspace inserts its resolver ahead of the built-in fallback.
/// </remarks>
[ComposeAfter(typeof(UmbracoAIComposer))]
[ComposeAfter(typeof(UmbracoAIAgentComposer))]
public class UmbracoAICopilotWorkspaceComposer : IComposer
{
    /// <inheritdoc />
    public void Compose(IUmbracoBuilder builder)
    {
        builder.AddUmbracoAICopilotWorkspace();
    }
}
