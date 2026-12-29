using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;

using Xunit;

using Mode = Umbraco.AI.Agent.Conversations.Core.Conversations.AIConversationShareScopeMode;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

/// <summary>
/// Only the owner manages who a chat is shared with (SPEC R1): someone it is shared with, whatever their role,
/// is refused each change and nothing is stored.
/// </summary>
public sealed class ShareManagementRefusalTests : IAsyncLifetime
{
    private readonly Guid _caller = Guid.NewGuid();
    private readonly Guid _collaborator = Guid.NewGuid();
    private StarterLeftFixture _f = null!;
    private Guid _chatId;
    private Guid _messageId;

    public async Task InitializeAsync()
    {
        _f = await StarterLeftFixture.CreateAsync();

        // Outside the fixture's project, so the shares on the chat are the only way in.
        _chatId = (await _f.Conversations.CreateAsync(new AIConversation { UserKey = _f.Starter })).Id;
        _messageId = Guid.NewGuid();
        await _f.Conversations.AddMessagesAsync(
            _chatId,
            [new AIMessage { Id = _messageId, Role = "user", ContentJson = "{}", SenderUserKey = _f.Starter }]);
        await ShareAsync(_collaborator, Mode.Collaborative);
    }

    public Task DisposeAsync()
    {
        _f.Dispose();
        return Task.CompletedTask;
    }

    private Task ShareAsync(Guid userKey, Mode mode)
        => _f.Shares.SaveAsync(new AIConversationShare
        {
            ConversationId = _chatId,
            SharedWithUserKey = userKey,
            SharedByUserKey = _f.Starter,
            ScopeMode = mode,
            CutoffMessageId = mode == Mode.Snapshot ? _messageId : null,
        });

    private async Task<List<(Guid, Guid, Mode, Guid?)>> SharesAsync()
        => (await _f.Shares.GetActiveByConversationAsync(_chatId))
            .Select(s => (s.SharedWithUserKey, s.SharedByUserKey, s.ScopeMode, s.CutoffMessageId))
            .OrderBy(s => s.SharedWithUserKey)
            .ToList();

    private async Task AssertRefusedAsync(Mode callerRole, Func<AIConversationShareService, Task> change)
    {
        await ShareAsync(_caller, callerRole);
        var shares = await SharesAsync();
        _f.SignIn(_caller);

        var refusal = await Should.ThrowAsync<InvalidOperationException>(() => change(_f.ShareService));

        // The ownership refusal itself, not one of the validation errors that derive from it.
        refusal.GetType().ShouldBe(typeof(InvalidOperationException));
        refusal.Message.ShouldContain("was not found");
        (await SharesAsync()).ShouldBe(shares);
        (await _f.Conversations.GetByIdAsync(_chatId))!.UserKey.ShouldBe(_f.Starter);
    }

    [Theory]
    [InlineData(Mode.Collaborative)]
    [InlineData(Mode.Live)]
    [InlineData(Mode.Snapshot)]
    public Task AMemberCannotAddSomeone(Mode callerRole)
        => AssertRefusedAsync(
            callerRole,
            service => service.ShareConversationAsync(_chatId, [Guid.NewGuid()], Mode.Collaborative));

    [Theory]
    [InlineData(Mode.Collaborative)]
    [InlineData(Mode.Live)]
    [InlineData(Mode.Snapshot)]
    public Task AMemberCannotChangeSomeonesRole(Mode callerRole)
        => AssertRefusedAsync(
            callerRole,
            service => service.ShareConversationAsync(_chatId, [_collaborator], Mode.Live));

    [Theory]
    [InlineData(Mode.Live)]
    [InlineData(Mode.Snapshot)]
    public Task AViewerCannotMakeThemselvesACollaborator(Mode callerRole)
        => AssertRefusedAsync(
            callerRole,
            service => service.ShareConversationAsync(_chatId, [_caller], Mode.Collaborative));

    [Theory]
    [InlineData(Mode.Collaborative)]
    [InlineData(Mode.Live)]
    [InlineData(Mode.Snapshot)]
    public Task AMemberCannotRemoveSomeoneElse(Mode callerRole)
        => AssertRefusedAsync(callerRole, service => service.RevokeConversationShareAsync(_chatId, _collaborator));

    [Theory]
    [InlineData(Mode.Collaborative)]
    [InlineData(Mode.Live)]
    [InlineData(Mode.Snapshot)]
    public Task AMemberCannotStopSharing(Mode callerRole)
        => AssertRefusedAsync(callerRole, service => service.StopSharingConversationAsync(_chatId));

    [Theory]
    [InlineData(Mode.Collaborative)]
    [InlineData(Mode.Live)]
    [InlineData(Mode.Snapshot)]
    public Task AMemberCannotHandTheChatToAnotherCollaborator(Mode callerRole)
        => AssertRefusedAsync(
            callerRole,
            service => service.TransferConversationOwnerAsync(_chatId, _collaborator, leave: false));

    [Theory]
    [InlineData(Mode.Collaborative)]
    [InlineData(Mode.Live)]
    [InlineData(Mode.Snapshot)]
    public Task AMemberCannotTakeTheChatOver(Mode callerRole)
        => AssertRefusedAsync(
            callerRole,
            service => service.TransferConversationOwnerAsync(_chatId, _caller, leave: false));
}
