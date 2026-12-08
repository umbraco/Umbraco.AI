using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Security;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

/// <summary>
/// MEM-15 AC1/AC2 (service side) — <see cref="IAIConversationShareService.ConversationHasEverBeenSharedAsync"/>
/// counts every share row, revoked ones included, and needs no acting user or ownership.
/// </summary>
public class ConversationHasEverBeenSharedTests
{
    [Fact]
    public async Task ConversationHasEverBeenSharedAsync_ChatWithAShare_ReturnsTrue()
    {
        // AC1
        var conversationId = Guid.NewGuid();
        var (service, shares) = BuildService();
        shares.Setup(r => r.AnyByConversationAsync(conversationId, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        (await service.ConversationHasEverBeenSharedAsync(conversationId)).ShouldBeTrue();
    }

    [Fact]
    public async Task ConversationHasEverBeenSharedAsync_ChatWhoseOnlyShareWasRevoked_ReturnsTrue()
    {
        // AC2 - the any-row lookup (revoked included) is what counts.
        var conversationId = Guid.NewGuid();
        var (service, shares) = BuildService();
        shares.Setup(r => r.AnyByConversationAsync(conversationId, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        (await service.ConversationHasEverBeenSharedAsync(conversationId)).ShouldBeTrue();
    }

    [Fact]
    public async Task ConversationHasEverBeenSharedAsync_NeverSharedChat_ReturnsFalse()
    {
        var conversationId = Guid.NewGuid();
        var (service, shares) = BuildService();
        shares.Setup(r => r.AnyByConversationAsync(conversationId, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        (await service.ConversationHasEverBeenSharedAsync(conversationId)).ShouldBeFalse();
    }

    [Fact]
    public async Task ConversationHasEverBeenSharedAsync_ImplementationWithoutOverride_ThrowsNotSupported()
    {
        IAIConversationShareService legacy = new LegacyShareService();

        await Should.ThrowAsync<NotSupportedException>(() => legacy.ConversationHasEverBeenSharedAsync(Guid.NewGuid()));
    }

    [Theory]
    [InlineData(AIConversationShareScopeMode.Live, true)]
    [InlineData(AIConversationShareScopeMode.Snapshot, false)]
    public async Task UserHasActiveLiveShareAsync_ActiveShare_IsTrueOnlyForLive(AIConversationShareScopeMode mode, bool expected)
    {
        var conversationId = Guid.NewGuid();
        var userKey = Guid.NewGuid();
        var (service, shares) = BuildService();
        shares.Setup(r => r.GetActiveShareAsync(conversationId, userKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AIConversationShare { ConversationId = conversationId, SharedWithUserKey = userKey, ScopeMode = mode });

        (await service.UserHasActiveLiveShareAsync(conversationId, userKey)).ShouldBe(expected);
    }

    [Fact]
    public async Task UserHasActiveLiveShareAsync_NoActiveShareForThatUser_ReturnsFalse()
    {
        // A revoked share or another user's share: the active-share lookup for this user finds nothing.
        var (service, shares) = BuildService();
        shares.Setup(r => r.GetActiveShareAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AIConversationShare?)null);

        (await service.UserHasActiveLiveShareAsync(Guid.NewGuid(), Guid.NewGuid())).ShouldBeFalse();
    }

    [Fact]
    public async Task UserHasActiveLiveShareAsync_ImplementationWithoutOverride_ThrowsNotSupported()
    {
        IAIConversationShareService legacy = new LegacyShareService();

        await Should.ThrowAsync<NotSupportedException>(() => legacy.UserHasActiveLiveShareAsync(Guid.NewGuid(), Guid.NewGuid()));
    }

    private static (AIConversationShareService Service, Mock<IAIConversationShareRepository> Shares) BuildService()
    {
        var shares = new Mock<IAIConversationShareRepository>();
        var service = new AIConversationShareService(
            shares.Object,
            Mock.Of<IAIConversationService>(),
            Mock.Of<IBackOfficeSecurityAccessor>(),
            Mock.Of<IEventAggregator>());
        return (service, shares);
    }

    // Implements only the pre-existing members, like a third-party implementer compiled before T21.
    private sealed class LegacyShareService : IAIConversationShareService
    {
        public Task<IReadOnlyList<AIConversationShare>> ShareConversationAsync(
            Guid conversationId, IReadOnlyList<Guid> recipientUserKeys, AIConversationShareScopeMode scopeMode,
            CancellationToken cancellationToken = default) => throw new NotImplementedException();

        public Task<IReadOnlyList<AIConversationShare>> GetConversationSharesAsync(
            Guid conversationId, CancellationToken cancellationToken = default) => throw new NotImplementedException();

        public Task RevokeConversationShareAsync(
            Guid conversationId, Guid recipientUserKey, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();
    }
}
