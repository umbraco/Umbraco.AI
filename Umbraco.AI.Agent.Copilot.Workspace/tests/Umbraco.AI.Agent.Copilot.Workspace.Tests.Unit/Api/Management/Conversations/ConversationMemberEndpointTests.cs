using System.Text.Json;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Controllers;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;
using Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;
using Umbraco.AI.Core.Tools;
using Umbraco.Cms.Api.Common.ViewModels.Pagination;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

using Xunit;

using Level = Umbraco.AI.Agent.Conversations.Core.Access.AIConversationAccessLevel;
using Mode = Umbraco.AI.Agent.Conversations.Core.Conversations.AIConversationShareScopeMode;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Api.Management.Conversations;

/// <summary>
/// Feature: the conversation endpoints for members and readers, over the real services and repositories.
/// The fixture's chat is in a project: ProjectOwner owns the project, Starter the chat, Member takes part.
/// </summary>
public sealed class ConversationMemberEndpointTests : IAsyncLifetime
{
    private readonly Guid _viewer = Guid.NewGuid();
    private readonly Guid _stranger = Guid.NewGuid();
    private readonly IUmbracoMapper _mapper = ConversationEndpointFixture.Mapper();
    private StarterLeftFixture _f = null!;
    private IUserService _users = null!;

    public async Task InitializeAsync()
    {
        _f = await StarterLeftFixture.CreateAsync();
        await _f.ShareProjectAsync(_viewer, Mode.Live);
        _users = ConversationEndpointFixture.Users((_f.Starter, "Sam"), (_f.Member, "Jo"));
    }

    public Task DisposeAsync()
    {
        _f.Dispose();
        return Task.CompletedTask;
    }

    private Task<IActionResult> GetByIdAsync(Guid userKey)
        => new ByIdConversationController(_f.SignIn(userKey).Service, _users, _mapper).GetById(_f.ChatId);

    private async Task<IReadOnlyList<ConversationResponseModel>> ListAsync(Guid userKey)
    {
        var result = await new AllConversationsController(_f.SignIn(userKey).Service, _users, _mapper).GetAll();
        return result.Result.ShouldBeOfType<OkObjectResult>().Value
            .ShouldBeOfType<PagedViewModel<ConversationResponseModel>>().Items.ToList();
    }

    private Task<IActionResult> MessagesAsync(Guid userKey)
        => new ConversationMessagesController(
                _f.SignIn(userKey).Service,
                _users,
                _mapper,
                Mock.Of<IBackOfficeSecurityAccessor>(),
                new AIToolCollection(() => []),
                NullLogger<ConversationMessagesController>.Instance)
            .GetMessages(_f.ChatId);

    private Task<IActionResult> SharedViewAsync(Guid userKey)
        => new SharedViewConversationController(ConversationEndpointFixture.ReadService(_f, userKey), _users, _mapper)
            .GetSharedView(_f.ChatId);

    private Task<IActionResult> LeaveAsync(Guid userKey)
    {
        _f.SignIn(userKey);
        return new LeaveConversationController(_f.ShareService).Leave(_f.ChatId);
    }

    private Task<IActionResult> StopSharingAsync(Guid userKey)
    {
        _f.SignIn(userKey);
        return new StopSharingConversationController(_f.ShareService).StopSharing(_f.ChatId);
    }

    private Task<IActionResult> SaveNoAttachmentsAsync(Guid userKey)
        => new UpdateConversationAttachmentsController(_f.SignIn(userKey).Service, _users, _mapper)
            .UpdateAttachments(_f.ChatId, new ConversationAttachmentsRequestModel());

    private Task PinAsync()
        => _f.SignIn(_f.Starter).Service.UpdateConversationAsync(
            new AIConversation { Id = _f.ChatId, ProjectId = _f.ProjectId, Title = "Chat", IsPinned = true });

    private Task<IActionResult> TransferAsync(Guid userKey, Guid newOwner, bool leave = false)
    {
        _f.SignIn(userKey);
        return new TransferConversationOwnerController(_f.ShareService, _users, _mapper)
            .TransferOwner(_f.ChatId, new TransferConversationOwnerRequestModel { UserKey = newOwner, Leave = leave });
    }

    private Task ShareChatAsync(Guid userKey, Mode mode, Guid? cutoff = null)
        => _f.Shares.SaveAsync(new AIConversationShare
        {
            ConversationId = _f.ChatId,
            SharedWithUserKey = userKey,
            SharedByUserKey = _f.Starter,
            ScopeMode = mode,
            CutoffMessageId = cutoff,
        });

    private async Task<Guid> AddMessageAsync(string role, string aguiId, Guid? sender = null, DateTime? sent = null)
    {
        var id = Guid.NewGuid();
        await _f.Conversations.AddMessagesAsync(_f.ChatId,
        [
            new AIMessage
            {
                Id = id,
                Role = role,
                SenderUserKey = sender,
                DateCreated = sent ?? DateTime.UtcNow,
                ContentJson = AIStoredMessageMapper.Serialize(
                    new ChatMessage(new ChatRole(role), "Hello") { MessageId = aguiId }),
            },
        ]);
        return id;
    }

    private static T Ok<T>(IActionResult result) => result.ShouldBeOfType<OkObjectResult>().Value.ShouldBeOfType<T>();

    private static void ShouldHaveStatus(IActionResult result, int status)
    {
        var actual = result switch
        {
            ObjectResult o => o.StatusCode,
            StatusCodeResult s => s.StatusCode,
            _ => null,
        };
        actual.ShouldBe(status);
    }

    // --- GET {id} ---

    [Fact]
    public async Task TheOwnerGetsTheChatAsOwner()
    {
        var model = Ok<ConversationResponseModel>(await GetByIdAsync(_f.Starter));

        (model.Access, model.IsStandingIn).ShouldBe(("Owner", false));
    }

    [Fact]
    public async Task AMemberGetsTheChatAsCollaborator()
        => Ok<ConversationResponseModel>(await GetByIdAsync(_f.Member)).Access.ShouldBe("Collaborator");

    [Fact]
    public async Task TheProjectOwnerStandingInIsToldSo()
    {
        await _f.DepartAsync(Departure.Removed);

        var model = Ok<ConversationResponseModel>(await GetByIdAsync(_f.ProjectOwner));

        (model.Access, model.IsStandingIn).ShouldBe(("Owner", true));
    }

    [Fact]
    public async Task AViewerCannotGetTheChatById()
        => ShouldHaveStatus(await GetByIdAsync(_viewer), StatusCodes.Status404NotFound);

    [Fact]
    public async Task AStrangerCannotGetTheChatById()
        => ShouldHaveStatus(await GetByIdAsync(_stranger), StatusCodes.Status404NotFound);

    // --- List ---

    [Fact]
    public async Task AViewersRowSaysViewerWithoutTheOwnersPinOrSharing()
    {
        await ShareChatAsync(Guid.NewGuid(), Mode.Live);
        await PinAsync();

        var row = (await ListAsync(_viewer)).ShouldHaveSingleItem();

        (row.Access, row.IsPinned, row.HasActiveShares, row.IsStandingIn).ShouldBe(("Viewer", false, false, false));
    }

    // --- What is only one person's ---

    [Fact]
    public async Task ACollaboratorsRowHasNeitherTheOwnersPinNorSharing()
    {
        await ShareChatAsync(Guid.NewGuid(), Mode.Live);
        await PinAsync();

        var row = (await ListAsync(_f.Member)).ShouldHaveSingleItem();

        (row.IsPinned, row.HasActiveShares, row.ProjectId).ShouldBe((false, false, _f.ProjectId));
    }

    [Fact]
    public async Task ACollaboratorGettingAChatIsNotToldTheOwnersPin()
    {
        await PinAsync();

        var model = Ok<ConversationResponseModel>(await GetByIdAsync(_f.Member));

        (model.IsPinned, model.ProjectId).ShouldBe((false, _f.ProjectId));
    }

    [Fact]
    public async Task ACollaboratorSavingAttachmentsIsNotToldTheOwnersPin()
    {
        await PinAsync();

        var model = Ok<ConversationResponseModel>(await SaveNoAttachmentsAsync(_f.Member));

        (model.IsPinned, model.ProjectId).ShouldBe((false, _f.ProjectId));
    }

    [Fact]
    public async Task TheOwnerIsToldItsPin()
    {
        await PinAsync();

        Ok<ConversationResponseModel>(await GetByIdAsync(_f.Starter)).IsPinned.ShouldBeTrue();
    }

    [Fact]
    public async Task AMemberOfTheChatAloneIsNotToldItsProjectOnGet()
    {
        await ShareChatAsync(_stranger, Mode.Collaborative);

        Ok<ConversationResponseModel>(await GetByIdAsync(_stranger)).ProjectId.ShouldBeNull();
    }

    [Fact]
    public async Task AMemberOfTheChatAloneIsNotToldItsProjectOnSavingAttachments()
    {
        await ShareChatAsync(_stranger, Mode.Collaborative);

        Ok<ConversationResponseModel>(await SaveNoAttachmentsAsync(_stranger)).ProjectId.ShouldBeNull();
    }

    [Fact]
    public async Task AViewerWithACollaborativeChatShareIsListedAsCollaborator()
    {
        await ShareChatAsync(_viewer, Mode.Collaborative);

        (await ListAsync(_viewer)).ShouldHaveSingleItem().Access.ShouldBe("Collaborator");
    }

    [Theory]
    [InlineData(null)]
    [InlineData(Departure.Left)]
    [InlineData(Departure.Removed)]
    [InlineData(Departure.SharingStopped)]
    [InlineData(Departure.MadeViewer)]
    public async Task EveryListRowSaysWhatTheAccessServiceSays(Departure? departure)
    {
        if (departure is { } how)
        {
            await _f.DepartAsync(how);
        }

        foreach (var userKey in new[] { _f.Starter, _f.Member, _f.ProjectOwner, _viewer, _stranger })
        {
            var access = await _f.Access.GetConversationAccessAsync(_f.ChatId, userKey);

            (await ListAsync(userKey)).Select(r => r.Access)
                .ShouldBe(access == Level.None ? [] : [access.ToString()]);
        }
    }

    [Fact]
    public async Task ListRowsNameWhoAttachedEachContext()
    {
        var contextId = Guid.NewGuid();
        await _f.Conversations.UpdateAttachmentsAsync(_f.ChatId, _f.Starter, (stored, _) =>
        {
            stored.ContextIds = [contextId];
            stored.ContextAddedBy = new Dictionary<Guid, Guid> { [contextId] = _f.Member };
        });

        var attribution = (await ListAsync(_f.Starter)).ShouldHaveSingleItem().ContextAttributions.ShouldHaveSingleItem();

        (attribution.ContextId, attribution.AddedByUserKey, attribution.AddedByName).ShouldBe((contextId, _f.Member, "Jo"));
    }

    // --- Messages ---

    [Fact]
    public async Task AMemberReadsMessagesWithSendersAndAguiIds()
    {
        await AddMessageAsync("user", "agui-1", _f.Member);
        await AddMessageAsync("assistant", "agui-2");
        await AddMessageAsync("tool", "agui-3");

        var page = Ok<PagedViewModel<MessageResponseModel>>(await MessagesAsync(_f.Member));

        page.Items.Skip(1).Select(m => (m.AguiMessageId, m.SenderUserKey, m.SenderName))
            .ShouldBe([("agui-1", _f.Member, "Jo"), (null, null, null), (null, null, null)]);
    }

    [Fact]
    public async Task AUserMessageWithNoSenderIsTheOwners()
    {
        // As stored before sharing existed: the repository refuses to write one now.
        _f.ClearSenders();

        var message = Ok<PagedViewModel<MessageResponseModel>>(await MessagesAsync(_f.Member)).Items.ShouldHaveSingleItem();

        (message.SenderUserKey, message.SenderName).ShouldBe((_f.Starter, "Sam"));
    }

    [Fact]
    public async Task AViewerCannotReadTheMessagesRoute()
        => ShouldHaveStatus(await MessagesAsync(_viewer), StatusCodes.Status404NotFound);

    // --- Shared view ---

    [Fact]
    public async Task AProjectViewerReadsTheChatThroughTheSharedView()
    {
        var model = Ok<SharedConversationResponseModel>(await SharedViewAsync(_viewer));

        (model.Access, model.Messages.Single().SenderName).ShouldBe(("Viewer", "Sam"));
    }

    [Fact]
    public async Task AProjectMemberReadsTheSharedViewAsCollaborator()
        => Ok<SharedConversationResponseModel>(await SharedViewAsync(_f.Member)).Access.ShouldBe("Collaborator");

    [Fact]
    public async Task AStarterMadeAProjectViewerReadsItThroughTheSharedView()
    {
        await _f.DepartAsync(Departure.MadeViewer);

        Ok<SharedConversationResponseModel>(await SharedViewAsync(_f.Starter)).Access.ShouldBe("Viewer");
    }

    [Fact]
    public async Task ARemovedStarterCannotReadTheSharedView()
    {
        await _f.DepartAsync(Departure.Removed);

        ShouldHaveStatus(await SharedViewAsync(_f.Starter), StatusCodes.Status404NotFound);
    }

    [Fact]
    public async Task TheOwnerHasNoSharedView()
        => ShouldHaveStatus(await SharedViewAsync(_f.Starter), StatusCodes.Status404NotFound);

    [Fact]
    public async Task AStrangerHasNoSharedView()
        => ShouldHaveStatus(await SharedViewAsync(_stranger), StatusCodes.Status404NotFound);

    [Fact]
    public async Task ASnapshotReaderStopsAtTheCutoff()
    {
        var cutoff = await AddMessageAsync("user", "before", _f.Starter);
        await ShareChatAsync(_stranger, Mode.Snapshot, cutoff);
        await AddMessageAsync("user", "after", _f.Starter);

        Ok<SharedConversationResponseModel>(await SharedViewAsync(_stranger)).Messages
            .Select(m => m.AguiMessageId).ShouldNotContain("after");
    }

    [Fact]
    public async Task ASnapshotReaderWhoAlsoViewsTheProjectSeesEverything()
    {
        var cutoff = await AddMessageAsync("user", "before", _f.Starter);
        await ShareChatAsync(_viewer, Mode.Snapshot, cutoff);
        await AddMessageAsync("user", "after", _f.Starter);

        Ok<SharedConversationResponseModel>(await SharedViewAsync(_viewer)).Messages
            .Select(m => m.AguiMessageId).ShouldContain("after");
    }

    [Fact]
    public async Task AShareOfAnUnknownKindWithNoCutoffShowsNothing()
    {
        await ShareChatAsync(_stranger, (Mode)9);

        ShouldHaveStatus(await SharedViewAsync(_stranger), StatusCodes.Status404NotFound);
    }

    [Theory]
    [InlineData(Mode.Snapshot)]
    [InlineData((Mode)9)]
    public async Task AFrozenShareShowsTheDatesOfWhatItShows(Mode mode)
    {
        var cutoff = await AddMessageAsync("user", "before", _f.Starter);
        await ShareChatAsync(_stranger, mode, cutoff);
        await AddMessageAsync("user", "after", _f.Starter, DateTime.UtcNow.AddHours(1));

        var model = Ok<SharedConversationResponseModel>(await SharedViewAsync(_stranger));

        var shown = model.Messages.Max(m => m.DateCreated);
        (model.DateModified, model.LastMessageAt).ShouldBe((shown, shown));
    }

    [Fact]
    public async Task ASnapshotWithNoCutoffShowsNothing()
    {
        await ShareChatAsync(_stranger, Mode.Snapshot);

        ShouldHaveStatus(await SharedViewAsync(_stranger), StatusCodes.Status404NotFound);
    }

    // --- Leave ---

    [Fact]
    public async Task ARecipientLeaves()
    {
        await ShareChatAsync(_stranger, Mode.Collaborative);

        ShouldHaveStatus(await LeaveAsync(_stranger), StatusCodes.Status204NoContent);
    }

    [Fact]
    public async Task TheOwnerCannotLeave()
        => ShouldHaveStatus(await LeaveAsync(_f.Starter), StatusCodes.Status400BadRequest);

    [Fact]
    public async Task LeavingWithNoShareIsNotFound()
        => ShouldHaveStatus(await LeaveAsync(_stranger), StatusCodes.Status404NotFound);

    // --- Stop sharing ---

    [Fact]
    public async Task TheOwnerStopsSharing()
        => ShouldHaveStatus(await StopSharingAsync(_f.Starter), StatusCodes.Status204NoContent);

    [Fact]
    public async Task OnlyTheOwnerStopsSharing()
        => ShouldHaveStatus(await StopSharingAsync(_f.Member), StatusCodes.Status404NotFound);

    // --- Hand over ---

    [Theory]
    [InlineData(false, "Collaborator")]
    [InlineData(true, "Collaborator")]
    public async Task TheOwnerHandsOverAndKeepsWhatTheProjectGives(bool leave, string access)
    {
        var model = Ok<ConversationResponseModel>(await TransferAsync(_f.Starter, _f.Member, leave));

        (model.Access, model.IsStandingIn).ShouldBe((access, false));
    }

    [Fact]
    public async Task HandingOverAndLeavingOutsideAProjectLeavesNoAccess()
    {
        var chat = (await _f.Conversations.CreateAsync(new AIConversation { UserKey = _f.Starter })).Id;
        await _f.Shares.SaveAsync(new AIConversationShare
        {
            ConversationId = chat,
            SharedWithUserKey = _f.Member,
            SharedByUserKey = _f.Starter,
            ScopeMode = Mode.Collaborative,
        });
        _f.SignIn(_f.Starter);

        var result = await new TransferConversationOwnerController(_f.ShareService, _users, _mapper)
            .TransferOwner(chat, new TransferConversationOwnerRequestModel { UserKey = _f.Member, Leave = true });

        Ok<ConversationResponseModel>(result).Access.ShouldBe("None");
    }

    [Fact]
    public async Task HandingOverToSomeoneWhoIsNotACollaboratorIsRefused()
        => ShouldHaveStatus(await TransferAsync(_f.Starter, _viewer), StatusCodes.Status400BadRequest);

    [Fact]
    public async Task OnlyTheOwnerHandsOver()
        => ShouldHaveStatus(await TransferAsync(_f.Member, _f.ProjectOwner), StatusCodes.Status404NotFound);

    [Fact]
    public async Task TheProjectOwnerStandingInCannotHandOver()
    {
        await _f.DepartAsync(Departure.Removed);

        ShouldHaveStatus(await TransferAsync(_f.ProjectOwner, _f.Member), StatusCodes.Status404NotFound);
    }

    // --- Activation ---

    [Theory]
    [InlineData(typeof(AllConversationsController))]
    [InlineData(typeof(ByIdConversationController))]
    [InlineData(typeof(ConversationMessagesController))]
    [InlineData(typeof(CreateConversationController))]
    public void TheHostCanStillCreateTheController(Type controller)
        // As MVC activates controllers, which refuses two constructors it can't choose between.
        => Should.NotThrow(() => ActivatorUtilities.CreateFactory(controller, Type.EmptyTypes));
}
