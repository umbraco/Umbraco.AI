using Shouldly;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

/// <summary>
/// Feature: a project Viewer reads every chat in the project, so their list has them.
/// </summary>
public sealed class ProjectViewerListTests
{
    [Fact]
    public async Task AProjectViewersList_HasTheProjectsChats()
    {
        using StarterLeftFixture fixture = await StarterLeftFixture.CreateAsync();
        Guid viewer = Guid.NewGuid();
        await fixture.ShareProjectAsync(viewer, Agent.Conversations.Core.Conversations.AIConversationShareScopeMode.Live);

        (await fixture.ListAsync(viewer)).ShouldBe([fixture.ChatId]);
    }
}
