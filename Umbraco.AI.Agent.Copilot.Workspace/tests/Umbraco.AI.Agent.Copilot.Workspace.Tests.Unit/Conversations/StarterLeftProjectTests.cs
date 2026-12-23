using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Controllers;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Mapping;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Scoping;

using Xunit;

using Level = Umbraco.AI.Agent.Conversations.Core.Access.AIConversationAccessLevel;
using Mode = Umbraco.AI.Agent.Conversations.Core.Conversations.AIConversationShareScopeMode;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;

/// <summary>
/// A chat stays with its project (SPEC R21): while its starter isn't a collaborator there, the project's owner
/// has the owner's controls, apart from handing it over and moving it out.
/// </summary>
public sealed class StarterLeftProjectTests : IAsyncLifetime
{
    private StarterLeftFixture _f = null!;

    public async Task InitializeAsync() => _f = await StarterLeftFixture.CreateAsync();

    public Task DisposeAsync()
    {
        _f.Dispose();
        return Task.CompletedTask;
    }

    private Task<Level> AccessAsync(Guid userKey) => _f.Access.GetConversationAccessAsync(_f.ChatId, userKey);

    private async Task<AIConversation> StoredAsync() => (await _f.Conversations.GetByIdAsync(_f.ChatId))!;

    private static AIConversation Change(AIConversation stored, string title) => new()
    {
        Id = stored.Id,
        ProjectId = stored.ProjectId,
        Title = title,
    };

    private async Task StandInAsync()
    {
        await _f.DepartAsync(Departure.Removed);
        _f.SignIn(_f.ProjectOwner);
    }

    private static Task RefusedAsync(Func<Task> action) => Should.ThrowAsync<InvalidOperationException>(action);

    // --- Who has what ---

    [Fact]
    public async Task WhileTheStarterCollaboratesTheyOwnTheChatAndTheProjectOwnerDoesNot()
    {
        (await AccessAsync(_f.Starter)).ShouldBe(Level.Owner);
        (await AccessAsync(_f.ProjectOwner)).ShouldBe(Level.Collaborator);
        (await _f.SignIn(_f.ProjectOwner).Service.GetConversationAsync(_f.ChatId)).ShouldBeNull();
    }

    [Theory]
    [InlineData(Departure.Left, Level.None)]
    [InlineData(Departure.Removed, Level.None)]
    [InlineData(Departure.SharingStopped, Level.None)]
    [InlineData(Departure.MadeViewer, Level.Viewer)]
    public async Task AStarterWhoIsNoLongerACollaboratorKeepsOnlyWhatTheyStillHave(Departure departure, Level expected)
    {
        await _f.DepartAsync(departure);

        (await AccessAsync(_f.Starter)).ShouldBe(expected);
    }

    [Theory]
    [InlineData(Departure.Left)]
    [InlineData(Departure.Removed)]
    [InlineData(Departure.SharingStopped)]
    [InlineData(Departure.MadeViewer)]
    public async Task TheProjectOwnerStandsInForTheStarter(Departure departure)
    {
        await _f.DepartAsync(departure);

        (await AccessAsync(_f.ProjectOwner)).ShouldBe(Level.Owner);
        (await _f.SignIn(_f.ProjectOwner).Service.GetConversationAsync(_f.ChatId)).ShouldNotBeNull();
    }

    [Theory]
    [InlineData(Departure.Left, Level.Collaborator)]
    [InlineData(Departure.Removed, Level.Collaborator)]
    [InlineData(Departure.SharingStopped, Level.None)]
    [InlineData(Departure.MadeViewer, Level.Collaborator)]
    public async Task AnotherMemberGainsNothing(Departure departure, Level expected)
    {
        await _f.DepartAsync(departure);

        (await AccessAsync(_f.Member)).ShouldBe(expected);
        (await _f.SignIn(_f.Member).Service.GetConversationAsync(_f.ChatId)).ShouldBeNull();
        await RefusedAsync(() => _f.Service.DeleteConversationAsync(_f.ChatId));
    }

    [Theory]
    [InlineData(Departure.Left)]
    [InlineData(Departure.Removed)]
    [InlineData(Departure.SharingStopped)]
    [InlineData(Departure.MadeViewer)]
    public async Task TheStarterCannotReadOrListIt(Departure departure)
    {
        await _f.DepartAsync(departure);
        _f.SignIn(_f.Starter);

        (await _f.Service.GetConversationAsync(_f.ChatId)).ShouldBeNull();
        (await _f.Service.GetConversationForMemberAsync(_f.ChatId)).ShouldBeNull();
        // A project Viewer still has it in their list, to read like any Viewer.
        (await _f.Service.GetConversationsPagedAsync(0, 10)).Items.Select(c => c.Access)
            .ShouldBe(departure == Departure.MadeViewer ? [Level.Viewer] : []);
        (await _f.Service.ConversationsExistInProjectAsync(_f.ProjectId)).ShouldBeFalse();
        await RefusedAsync(() => _f.Service.GetMessagesPagedAsync(_f.ChatId, 0, 10));
        await RefusedAsync(() => _f.Service.GetLastUserMessageTextAsync(_f.ChatId));
        await RefusedAsync(() => _f.Service.GetLastAssistantAgentIdAsync(_f.ChatId));
    }

    [Theory]
    [InlineData(Departure.Left)]
    [InlineData(Departure.Removed)]
    [InlineData(Departure.SharingStopped)]
    [InlineData(Departure.MadeViewer)]
    public async Task TheStarterCannotChangeIt(Departure departure)
    {
        await _f.DepartAsync(departure);
        _f.SignIn(_f.Starter);
        var stored = await StoredAsync();

        await RefusedAsync(() => _f.Service.UpdateConversationAsync(Change(stored, "Mine")));
        await RefusedAsync(() => _f.Service.UpdateConversationAttachmentsAsync(_f.ChatId, [], []));
        await RefusedAsync(() => _f.Service.TruncateAfterLastUserMessageAsync(_f.ChatId));
        await RefusedAsync(() => _f.Service.DeleteConversationAsync(_f.ChatId));

        (await StoredAsync()).Title.ShouldBe("Chat");
    }

    [Fact]
    public async Task TheStarterCannotManageSharesHandItOverOrLeaveIt()
    {
        await _f.DepartAsync(Departure.Removed);
        _f.SignIn(_f.Starter);

        await RefusedAsync(() => _f.ShareService.ShareConversationAsync(_f.ChatId, [_f.Member], Mode.Live));
        await RefusedAsync(() => _f.ShareService.GetConversationSharesAsync(_f.ChatId));
        await RefusedAsync(() => _f.ShareService.RevokeConversationShareAsync(_f.ChatId, _f.Member));
        await RefusedAsync(() => _f.ShareService.StopSharingConversationAsync(_f.ChatId));
        await RefusedAsync(() => _f.ShareService.TransferConversationOwnerAsync(_f.ChatId, _f.Member, leave: false));
        // Not the "owner can't leave" refusal: they aren't the owner while they're away.
        (await Should.ThrowAsync<InvalidOperationException>(() => _f.ShareService.LeaveConversationAsync(_f.ChatId)))
            .ShouldNotBeOfType<AIConversationOwnerCannotLeaveException>();
    }

    // --- What the project's owner can do meanwhile ---

    [Fact]
    public async Task TheStandInListsReadsAndRenamesItWithoutTakingItOver()
    {
        await StandInAsync();

        (await _f.ListAsync(_f.ProjectOwner)).ShouldBe([_f.ChatId]);
        (await _f.Service.GetMessagesPagedAsync(_f.ChatId, 0, 10)).Total.ShouldBe(1);
        await _f.Service.UpdateConversationAsync(Change(await StoredAsync(), "Renamed"));

        var stored = await StoredAsync();
        stored.Title.ShouldBe("Renamed");
        stored.UserKey.ShouldBe(_f.Starter);
        (await _f.Conversations.GetMessagesAsync(_f.ChatId)).ShouldHaveSingleItem().SenderUserKey.ShouldBe(_f.Starter);
    }

    [Fact]
    public async Task TheStandInCanArchiveAndPickTheAgent()
    {
        await StandInAsync();
        var change = Change(await StoredAsync(), "Chat");
        change.IsArchived = true;
        change.AgentIdOrAlias = "helper";

        await _f.Service.UpdateConversationAsync(change);

        var stored = await StoredAsync();
        stored.IsArchived.ShouldBeTrue();
        stored.AgentIdOrAlias.ShouldBe("helper");
    }

    [Fact]
    public async Task TheStandInCanTruncate()
    {
        await _f.Conversations.AddMessagesAsync(
            _f.ChatId, [new AIMessage { Id = Guid.NewGuid(), Role = "assistant", ContentJson = "{}" }]);
        await StandInAsync();

        (await _f.Service.TruncateAfterLastUserMessageAsync(_f.ChatId)).ShouldBe(1);
    }

    [Fact]
    public async Task TheStandInCanRemoveWhatTheStarterAttachedAndKeepsTheRestInTheStartersName()
    {
        Guid removed = Guid.NewGuid();
        Guid kept = Guid.NewGuid();
        await _f.Conversations.UpdateAttachmentsAsync(_f.ChatId, _f.Starter, (stored, _) =>
        {
            stored.ContextIds = [removed, kept];
            stored.ContextAddedBy = new Dictionary<Guid, Guid> { [kept] = _f.Starter };
        });
        await StandInAsync();

        var updated = await _f.Service.UpdateConversationAttachmentsAsync(_f.ChatId, [kept], []);

        updated.ContextIds.ShouldBe([kept]);
        updated.ContextAddedBy[kept].ShouldBe(_f.Starter);
    }

    [Fact]
    public async Task TheStandInManagesTheChatsShares()
    {
        Guid viewer = Guid.NewGuid();
        await StandInAsync();

        (await _f.ShareService.ShareConversationAsync(_f.ChatId, [viewer], Mode.Live))
            .ShouldHaveSingleItem().SharedByUserKey.ShouldBe(_f.ProjectOwner);
        (await _f.ShareService.GetConversationSharesAsync(_f.ChatId)).Count.ShouldBe(1);
        await _f.ShareService.RevokeConversationShareAsync(_f.ChatId, viewer);
        await _f.ShareService.ShareConversationAsync(_f.ChatId, [viewer], Mode.Live);
        await _f.ShareService.StopSharingConversationAsync(_f.ChatId);

        (await _f.Shares.GetActiveByConversationAsync(_f.ChatId)).ShouldBeEmpty();
    }

    [Fact]
    public async Task TheStandInCannotShareItWithItsStarter()
    {
        await StandInAsync();

        await RefusedAsync(() => _f.ShareService.ShareConversationAsync(_f.ChatId, [_f.Starter], Mode.Collaborative));

        (await _f.Shares.GetActiveByConversationAsync(_f.ChatId)).ShouldBeEmpty();
    }

    [Fact]
    public async Task TheStandInCannotHandItOver()
    {
        await StandInAsync();

        await RefusedAsync(() => _f.ShareService.TransferConversationOwnerAsync(_f.ChatId, _f.Member, leave: false));

        (await StoredAsync()).UserKey.ShouldBe(_f.Starter);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TheStandInCannotMoveItOutOfTheProject(bool intoAnotherProject)
    {
        Guid? target = intoAnotherProject
            ? (await _f.Projects.SaveAsync(new AIProject { Name = "Q", UserKey = _f.ProjectOwner }, _ => { })).Id
            : null;
        await StandInAsync();
        var change = Change(await StoredAsync(), "Moved");
        change.ProjectId = target;

        await RefusedAsync(() => _f.Service.UpdateConversationAsync(change));

        var stored = await StoredAsync();
        stored.ProjectId.ShouldBe(_f.ProjectId);
        stored.Title.ShouldBe("Chat");
    }

    [Fact]
    public async Task MovingItOutAsTheStandInAnswers403()
    {
        await StandInAsync();
        var mapper = new UmbracoMapper(
            new MapDefinitionCollection(() => new IMapDefinition[] { new ConversationMapDefinition() }),
            Mock.Of<ICoreScopeProvider>(),
            NullLogger<UmbracoMapper>.Instance);

        var result = await new UpdateConversationController(_f.Service, mapper)
            .Update(_f.ChatId, new UpdateConversationRequestModel { Title = "Moved" });

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task TheStandInDeletesItAndThenTheProject()
    {
        await StandInAsync();

        await _f.Service.DeleteConversationAsync(_f.ChatId);
        await _f.ProjectService.DeleteProjectAsync(_f.ProjectId);

        (await _f.Projects.GetByIdAsync(_f.ProjectId)).ShouldBeNull();
    }

    [Fact]
    public async Task ACurrentMembersChatStillBlocksTheProjectDelete()
    {
        _f.SignIn(_f.ProjectOwner);

        await RefusedAsync(() => _f.Service.DeleteConversationAsync(_f.ChatId));
        await Should.ThrowAsync<AIProjectInUseException>(() => _f.ProjectService.DeleteProjectAsync(_f.ProjectId));
    }

    [Fact]
    public async Task ARunInFlightWhenItsSenderIsRemovedStillSavesUnderTheirName()
    {
        await _f.DepartAsync(Departure.Removed);

        await _f.Conversations.AddMessagesAsync(
            _f.ChatId,
            [new AIMessage { Id = Guid.NewGuid(), Role = "user", ContentJson = "{}", SenderUserKey = _f.Starter }]);

        (await _f.Conversations.GetMessagesAsync(_f.ChatId))[^1].SenderUserKey.ShouldBe(_f.Starter);
    }

    // --- Coming back ---

    [Theory]
    [InlineData(Departure.Left)]
    [InlineData(Departure.Removed)]
    [InlineData(Departure.SharingStopped)]
    [InlineData(Departure.MadeViewer)]
    public async Task AddedBackTheStarterOwnsItAgain(Departure departure)
    {
        await _f.DepartAsync(departure);

        await _f.ShareProjectAsync(_f.Starter);

        (await AccessAsync(_f.Starter)).ShouldBe(Level.Owner);
        (await AccessAsync(_f.ProjectOwner)).ShouldBe(Level.Collaborator);
        (await _f.ListAsync(_f.Starter)).ShouldBe([_f.ChatId]);
        (await _f.SignIn(_f.ProjectOwner).Service.GetConversationAsync(_f.ChatId)).ShouldBeNull();
        (await _f.SignIn(_f.Starter).Service.GetConversationAsync(_f.ChatId)).ShouldNotBeNull();
    }

    // --- Project hand-over ---

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HandingOverTheProjectMovesTheOldOwnersChatsOnlyWhenTheyLeave(bool leave)
    {
        var mine = (await _f.Conversations.CreateAsync(
            new AIConversation { UserKey = _f.ProjectOwner, ProjectId = _f.ProjectId })).Id;

        await _f.ProjectShares.TransferOwnerAsync(_f.ProjectId, _f.ProjectOwner, _f.Member, leave);

        (await _f.Access.GetConversationAccessAsync(mine, _f.ProjectOwner)).ShouldBe(leave ? Level.None : Level.Owner);
        (await _f.Access.GetConversationAccessAsync(mine, _f.Member)).ShouldBe(leave ? Level.Owner : Level.Collaborator);
    }

    [Fact]
    public async Task TheNewProjectOwnerStandsInAndTheOldOneNoLongerDoes()
    {
        await _f.DepartAsync(Departure.Removed);

        await _f.ProjectShares.TransferOwnerAsync(_f.ProjectId, _f.ProjectOwner, _f.Member, leave: false);

        (await AccessAsync(_f.Member)).ShouldBe(Level.Owner);
        (await AccessAsync(_f.ProjectOwner)).ShouldBe(Level.Collaborator);
    }

    // --- Who it can be handed to ---

    [Fact]
    public async Task AProjectChatCannotBeHandedToSomeoneOutsideTheProject()
    {
        // They would not be its owner: the project's owner would stand in at once.
        Guid outsider = Guid.NewGuid();
        _f.SignIn(_f.Starter);
        await _f.ShareService.ShareConversationAsync(_f.ChatId, [outsider], Mode.Collaborative);

        await Should.ThrowAsync<AIConversationNewOwnerInvalidException>(
            () => _f.ShareService.TransferConversationOwnerAsync(_f.ChatId, outsider, leave: false));
    }

    // --- Outside the rule ---

    [Fact]
    public async Task AChatOutsideAProjectStaysItsStarters()
    {
        var chat = (await _f.Conversations.CreateAsync(new AIConversation { UserKey = _f.Starter })).Id;

        await _f.DepartAsync(Departure.Removed);

        (await _f.Access.GetConversationAccessAsync(chat, _f.Starter)).ShouldBe(Level.Owner);
        (await _f.Access.GetConversationAccessAsync(chat, _f.ProjectOwner)).ShouldBe(Level.None);
        (await _f.ListAsync(_f.Starter)).ShouldBe([chat]);
    }
}
