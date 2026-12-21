using Microsoft.Extensions.DependencyInjection;

using Shouldly;

using Umbraco.AI.Agent.Copilot.Workspace.Core.Memory;
using Umbraco.AI.Agent.Copilot.Workspace.Extensions;
using Umbraco.AI.Agent.Core.Memory;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Memory;

/// <summary>
/// MEM-14 AC1 / MEM-15 AC1: the Workspace resolver is consulted before the built-in user-agent fallback.
/// </summary>
public class WorkspaceMemoryRegistrationTests
{
    [Fact]
    public void WorkspaceResolver_IsRegisteredBeforeTheUserAgentFallback()
    {
        // The built-in registration (the fallback appended), then the Workspace's, as the composers run.
        var builder = new AIMemorySpaceResolverCollectionBuilder();
        builder.Append<UserAgentMemorySpaceResolver>();
        UmbracoBuilderExtensions.AddWorkspaceMemorySpaceResolvers(builder);

        // Scope validation on, as the host has it in Development: a singleton resolver holding a scoped service fails here.
        var services = new ServiceCollection();
        new WorkspaceMemoryFixture().RegisterServices(services);
        builder.RegisterWith(services);
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

        var types = provider.GetRequiredService<AIMemorySpaceResolverCollection>()
            .Select(r => r.GetType());

        types.ShouldBe([typeof(WorkspaceMemorySpaceResolver), typeof(UserAgentMemorySpaceResolver)]);
    }
}
