using Shouldly;

using Umbraco.AI.Agent.Copilot.Workspace.Core.Memory;
using Umbraco.AI.Agent.Core.Memory;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Memory;

// Others can write in a chat only through a share on it or through its project. Either way the Workspace resolver
// claims the run, so the "you + this agent" space is never the run's space there, and the memory provider needs no
// check of its own for it.
public class PersonalSpaceInChatsOthersWriteInTests
{
    private static Task<AIMemorySpace?> ResolveAsync(WorkspaceMemoryFixture fixture, AIMemorySpaceRunContext run)
        => new AIMemorySpaceResolverCollection(() => [fixture.Resolver, new UserAgentMemorySpaceResolver()])
            .ResolveSpaceAsync(run);

    [Fact]
    public async Task ASharedChatsRun_UsesTheChatsSpace()
    {
        var conversationId = Guid.NewGuid();
        var fixture = new WorkspaceMemoryFixture().WithConversation(conversationId, Guid.NewGuid(), Guid.NewGuid(), everShared: true);

        var space = await ResolveAsync(fixture, WorkspaceMemoryFixture.Run(conversationId: conversationId));

        space!.SpaceType.ShouldBe(WorkspaceMemorySpaceTypes.Conversation);
    }

    [Fact]
    public async Task AProjectChatsRun_UsesTheProjectsSpace()
    {
        var conversationId = Guid.NewGuid();
        var fixture = new WorkspaceMemoryFixture().WithConversation(conversationId, Guid.NewGuid(), Guid.NewGuid(), everShared: false);

        var space = await ResolveAsync(fixture, WorkspaceMemoryFixture.Run(projectId: Guid.NewGuid(), conversationId: conversationId));

        space!.SpaceType.ShouldBe(WorkspaceMemorySpaceTypes.Project);
    }
}
