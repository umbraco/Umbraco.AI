using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

// Whether anyone besides the person running can write in a chat, asked of the real access service over mocked
// repositories.
public class AIConversationAudienceTests
{
    private readonly MemberAccessFixture _chat = new();

    public AIConversationAudienceTests()
    {
        _chat.Shares.Setup(r => r.GetActiveByConversationAsync(_chat.ConversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _chat.ProjectShares.Setup(r => r.GetActiveByProjectAsync(_chat.ProjectId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
    }

    private Task<bool> OthersCanWriteAsync(Guid runner)
    {
        var services = new ServiceCollection()
            .AddScoped<IAIConversationAccessService>(_ => _chat.Access)
            .AddScoped(_ => new AIConversationAudienceReader(
                _chat.Conversations.Object, _chat.Shares.Object, _chat.Projects.Object, _chat.ProjectShares.Object))
            .BuildServiceProvider();
        return new AIConversationAudience(
                services.GetRequiredService<IServiceScopeFactory>(), NullLogger<AIConversationAudience>.Instance)
            .OthersCanWriteAsync(_chat.ConversationId, runner);
    }

    private void ListShare(AIConversationShareScopeMode scopeMode)
    {
        _chat.ChatShared(scopeMode);
        _chat.Shares.Setup(r => r.GetActiveByConversationAsync(_chat.ConversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new AIConversationShare { SharedWithUserKey = _chat.UserKey, ScopeMode = scopeMode }]);
    }

    private void OwnProject()
        => _chat.Projects.Setup(r => r.GetByIdAsync(_chat.ProjectId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIProject { Id = _chat.ProjectId, UserKey = _chat.OwnerKey, Name = "Project" });

    private void ListProjectShare(AIConversationShareScopeMode scopeMode)
    {
        _chat.InProject().ProjectShared(scopeMode);
        _chat.ProjectShares.Setup(r => r.GetActiveByProjectAsync(_chat.ProjectId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new AIProjectShare { SharedWithUserKey = _chat.UserKey, ScopeMode = scopeMode }]);
        OwnProject();
    }

    [Fact]
    public async Task APrivateChat_HasNobodyElseWriting()
        => (await OthersCanWriteAsync(_chat.OwnerKey)).ShouldBeFalse();

    [Theory]
    [InlineData(AIConversationShareScopeMode.Collaborative, true)]
    [InlineData(AIConversationShareScopeMode.Live, false)]
    [InlineData(AIConversationShareScopeMode.Snapshot, false)]
    public async Task ASharedChat_HasOthersWritingOnlyWithACollaborator(AIConversationShareScopeMode scopeMode, bool expected)
    {
        ListShare(scopeMode);

        (await OthersCanWriteAsync(_chat.OwnerKey)).ShouldBe(expected);
    }

    [Theory]
    [InlineData(AIConversationShareScopeMode.Collaborative, true)]
    [InlineData(AIConversationShareScopeMode.Live, false)]
    public async Task AProjectChat_HasOthersWritingOnlyWhereTheProjectIsCollaborative(
        AIConversationShareScopeMode scopeMode, bool expected)
    {
        ListProjectShare(scopeMode);

        (await OthersCanWriteAsync(_chat.OwnerKey)).ShouldBe(expected);
    }

    [Fact]
    public async Task AChatInAProjectOnlyTheirs_HasNobodyElseWriting()
    {
        _chat.InProject();
        OwnProject();

        (await OthersCanWriteAsync(_chat.OwnerKey)).ShouldBeFalse();
    }

    // The chat's starter is the runner; the project it sits in is someone else's.
    [Fact]
    public async Task AChatInSomeoneElsesProject_HasTheProjectOwnerWriting()
    {
        var projectOwner = Guid.NewGuid();
        _chat.InProject().ProjectShared(AIConversationShareScopeMode.Collaborative);
        _chat.Conversations.Setup(r => r.GetByIdAsync(_chat.ConversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIConversation { Id = _chat.ConversationId, UserKey = _chat.UserKey, ProjectId = _chat.ProjectId });
        _chat.Projects.Setup(r => r.GetByIdAsync(_chat.ProjectId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIProject { Id = _chat.ProjectId, UserKey = projectOwner, Name = "Project" });
        _chat.Conversations.Setup(r => r.IsProjectConversationOwnerAsync(
                _chat.ProjectId, _chat.UserKey, _chat.UserKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        (await OthersCanWriteAsync(_chat.UserKey)).ShouldBeTrue();
    }

    [Fact]
    public async Task ACollaboratorsOwnRun_HasOthersWriting()
    {
        ListShare(AIConversationShareScopeMode.Collaborative);

        (await OthersCanWriteAsync(_chat.UserKey)).ShouldBeTrue();
    }

    [Fact]
    public async Task OnceTheCollaboratorIsRemoved_NobodyElseCanWrite()
    {
        ListShare(AIConversationShareScopeMode.Collaborative);
        var before = await OthersCanWriteAsync(_chat.OwnerKey);
        _chat.Shares.Setup(r => r.GetActiveByConversationAsync(_chat.ConversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _chat.Shares.Setup(r => r.GetActiveShareAsync(_chat.ConversationId, _chat.UserKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync((AIConversationShare?)null);

        (before, await OthersCanWriteAsync(_chat.OwnerKey)).ShouldBe((true, false));
    }

    [Fact]
    public async Task AChatThatIsNotTheirs_CountsAsOthersWriting()
        => (await OthersCanWriteAsync(Guid.NewGuid())).ShouldBeTrue();

    [Fact]
    public async Task AMissingChat_CountsAsOthersWriting()
    {
        _chat.Conversations.Setup(r => r.GetByIdAsync(_chat.ConversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((AIConversation?)null);

        (await OthersCanWriteAsync(_chat.OwnerKey)).ShouldBeTrue();
    }

    [Fact]
    public async Task WhenTheSharesCantBeRead_ItCountsAsOthersWriting()
    {
        _chat.Shares.Setup(r => r.GetActiveByConversationAsync(_chat.ConversationId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("down"));

        (await OthersCanWriteAsync(_chat.OwnerKey)).ShouldBeTrue();
    }
}
