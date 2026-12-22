// R24 - A chat's files open for whoever can read the chat, and nobody else
using Microsoft.Extensions.DependencyInjection;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Copilot.Workspace.Core;
using Umbraco.AI.Agent.Copilot.Workspace.Core.Files;
using Umbraco.AI.Agent.Core.FileStore;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;

using Xunit;

using Mode = Umbraco.AI.Agent.Conversations.Core.Conversations.AIConversationShareScopeMode;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

public class ConversationFileAccessTests
{
    private readonly MemberAccessFixture _fixture = new();

    private async Task<AIFileThreadAccess> AccessAsync(Guid userKey, string fileId = "file-1", bool hasSection = true, string? threadId = null)
    {
        var services = new ServiceCollection()
            .AddSingleton<IAIConversationAccessService>(_fixture.Access)
            .AddSingleton(_fixture.Shares.Object)
            .BuildServiceProvider();
        var user = Mock.Of<IUser>(u => u.AllowedSections == (hasSection
            ? new[] { CopilotWorkspaceConstants.Sections.CopilotWorkspace }
            : Array.Empty<string>()));
        var users = new Mock<IUserService>();
        users.Setup(x => x.GetAsync(userKey)).ReturnsAsync(user);
        var provider = new WorkspaceConversationFileAccessProvider(
            new ConversationFileAccess(_fixture.Conversations.Object, services.GetRequiredService<IServiceScopeFactory>()),
            users.Object);

        return await provider.GetAccessAsync(threadId ?? _fixture.ConversationId.ToString(), fileId, userKey);
    }

    [Fact]
    public async Task TheOwnerCanOpenThem() => (await AccessAsync(_fixture.OwnerKey)).ShouldBe(AIFileThreadAccess.Allowed);

    [Theory]
    [InlineData(Mode.Collaborative)]
    [InlineData(Mode.Live)]
    public async Task AChatMemberCanOpenThem(Mode mode)
    {
        _fixture.ChatShared(mode);

        (await AccessAsync(_fixture.UserKey)).ShouldBe(AIFileThreadAccess.Allowed);
    }

    [Fact]
    public async Task AProjectMemberCanOpenThem()
    {
        _fixture.InProject().ProjectShared(Mode.Live);

        (await AccessAsync(_fixture.UserKey)).ShouldBe(AIFileThreadAccess.Allowed);
    }

    // Their own uploads included: the answer doesn't depend on who uploaded the file.
    [Fact]
    public async Task ARemovedMemberCannotOpenThem()
    {
        _fixture.ChatShared(Mode.Collaborative, revoked: true);

        (await AccessAsync(_fixture.UserKey)).ShouldBe(AIFileThreadAccess.Denied);
    }

    [Fact]
    public async Task SomeoneWithoutTheSectionCannotOpenThem()
        => (await AccessAsync(_fixture.OwnerKey, hasSection: false)).ShouldBe(AIFileThreadAccess.Denied);

    [Fact]
    public async Task AfterAHandOver_AnOldOwnerWithNoShareCannotOpenThem()
    {
        var oldOwner = _fixture.OwnerKey;
        _fixture.Conversation.UserKey = _fixture.UserKey;

        (await AccessAsync(oldOwner)).ShouldBe(AIFileThreadAccess.Denied);
    }

    [Fact]
    public async Task AThreadThatIsNoStoredChatIsNotClaimed()
        => (await AccessAsync(_fixture.UserKey, threadId: Guid.NewGuid().ToString())).ShouldBe(AIFileThreadAccess.Unclaimed);

    [Theory]
    [InlineData("file-1", AIFileThreadAccess.Allowed)]
    [InlineData("file-2", AIFileThreadAccess.Denied)]
    public async Task ASnapshotViewerOpensOnlyFilesInTheirSnapshot(string fileId, AIFileThreadAccess expected)
    {
        var cutoff = Guid.NewGuid();
        _fixture.Shares.Setup(r => r.GetActiveShareAsync(_fixture.ConversationId, _fixture.UserKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIConversationShare
            {
                ConversationId = _fixture.ConversationId,
                SharedWithUserKey = _fixture.UserKey,
                ScopeMode = Mode.Snapshot,
                CutoffMessageId = cutoff,
            });
        _fixture.Conversations.Setup(r => r.GetMessagesAsync(_fixture.ConversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
            [
                new AIMessage { Id = cutoff, Sequence = 1, ContentJson = "\"urn:umbraco-ai-agent-file:file-1\"" },
                new AIMessage { Sequence = 2, ContentJson = "\"urn:umbraco-ai-agent-file:file-2\"" },
            ]);

        (await AccessAsync(_fixture.UserKey, fileId)).ShouldBe(expected);
    }
}
