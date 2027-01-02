using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Controllers;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;
using Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;
using Umbraco.AI.Agent.Core.FileStore;
using Umbraco.Cms.Api.Common.ViewModels.Pagination;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

using Xunit;

using Mode = Umbraco.AI.Agent.Conversations.Core.Conversations.AIConversationShareScopeMode;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Api.Management.Conversations;

// Everyone who can read a chat.
public enum Reader
{
    Owner,
    ProjectCollaborator,
    ProjectViewer,
    ChatCollaborator,
    ChatLiveViewer,
    ChatSnapshotViewer,
}

/// <summary>
/// Feature: pins and "archived for me" are each person's own; only the owner archives for everyone.
/// </summary>
public sealed class PersonalPinAndArchiveTests : IAsyncLifetime
{
    private readonly Guid _other = Guid.NewGuid();
    private readonly IUmbracoMapper _mapper = ConversationEndpointFixture.Mapper();
    private StarterLeftFixture _f = null!;
    private IUserService _users = null!;

    public async Task InitializeAsync()
    {
        _f = await StarterLeftFixture.CreateAsync();
        _users = ConversationEndpointFixture.Users((_f.Starter, "Sam"), (_f.Member, "Jo"));
    }

    public Task DisposeAsync()
    {
        _f.Dispose();
        return Task.CompletedTask;
    }

    public static TheoryData<Reader> Readers => new(Enum.GetValues<Reader>());

    public static TheoryData<Reader> NonOwners => new(Enum.GetValues<Reader>().Where(r => r != Reader.Owner).ToArray());

    // --- Who may ---

    [Theory]
    [MemberData(nameof(Readers))]
    public async Task AnyReaderPinsForThemselvesOnly(Reader reader)
    {
        var user = await ReaderAsync(reader);

        ShouldHaveStatus(await PinAsync(user), StatusCodes.Status204NoContent);

        (await SeenByAsync(user)).ShouldBe((true, false, false));
        var someoneElse = reader == Reader.Owner ? _f.Member : _f.Starter;
        (await SeenByAsync(someoneElse)).ShouldBe((false, false, false));
    }

    [Theory]
    [MemberData(nameof(Readers))]
    public async Task AnyReaderArchivesForThemselvesOnly(Reader reader)
    {
        var user = await ReaderAsync(reader);

        ShouldHaveStatus(await ArchiveForMeAsync(user), StatusCodes.Status204NoContent);

        (await SeenByAsync(user)).ShouldBe((false, true, false));
        var someoneElse = reader == Reader.Owner ? _f.Member : _f.Starter;
        (await SeenByAsync(someoneElse)).ShouldBe((false, false, false));
    }

    [Theory]
    [MemberData(nameof(Readers))]
    public async Task AnyReaderUndoesTheirOwnPinAndArchive(Reader reader)
    {
        var user = await ReaderAsync(reader);
        await PinAsync(user);
        await ArchiveForMeAsync(user);

        await new PinConversationController(Service(user)).Unpin(_f.ChatId);
        await new ArchiveConversationForMeController(Service(user)).RestoreForMe(_f.ChatId);

        (await SeenByAsync(user)).ShouldBe((false, false, false));
    }

    [Theory]
    [MemberData(nameof(NonOwners))]
    public async Task OnlyTheOwnerArchivesForEveryone(Reader reader)
    {
        var user = await ReaderAsync(reader);

        ShouldHaveStatus(await ArchiveForEveryoneAsync(user), StatusCodes.Status403Forbidden);

        (await SeenByAsync(_f.Starter)).ShouldBe((false, false, false));
    }

    [Theory]
    [MemberData(nameof(NonOwners))]
    public async Task OnlyTheOwnerRestoresForEveryone(Reader reader)
    {
        var user = await ReaderAsync(reader);
        await ArchiveForEveryoneAsync(_f.Starter);

        ShouldHaveStatus(await RestoreForEveryoneAsync(user), StatusCodes.Status403Forbidden);

        (await SeenByAsync(_f.Starter)).ShouldBe((false, true, true));
    }

    [Theory]
    [MemberData(nameof(Readers))]
    public async Task ArchivedForEveryoneIsSeenByEveryReader(Reader reader)
    {
        var user = await ReaderAsync(reader);

        await ArchiveForEveryoneAsync(_f.Starter);

        (await SeenByAsync(user)).ShouldBe((false, true, true));
    }

    [Fact]
    public async Task AStrangerIsToldNothingIsThere()
    {
        var stranger = Guid.NewGuid();

        ShouldHaveStatus(await PinAsync(stranger), StatusCodes.Status404NotFound);
        ShouldHaveStatus(await ArchiveForMeAsync(stranger), StatusCodes.Status404NotFound);
        ShouldHaveStatus(await ArchiveForEveryoneAsync(stranger), StatusCodes.Status404NotFound);
        ShouldHaveStatus(await RestoreForEveryoneAsync(stranger), StatusCodes.Status404NotFound);
        (await StateAsync(stranger)).ShouldBeNull();
    }

    [Fact]
    public async Task AViewerGetsNoOtherWrite()
    {
        var viewer = await ReaderAsync(Reader.ProjectViewer);
        await PinAsync(viewer);

        var update = await UpdateAsync(viewer, pinned: true, archived: true);
        var attachments = await new UpdateConversationAttachmentsController(Service(viewer), _users, _mapper)
            .UpdateAttachments(_f.ChatId, new ConversationAttachmentsRequestModel());
        var delete = await new DeleteConversationController(Service(viewer)).Delete(_f.ChatId);
        var truncate = await new TruncateConversationMessagesController(Service(viewer)).TruncateAfterLastUserMessage(_f.ChatId);

        foreach (var result in new[] { update, attachments, delete, truncate })
        {
            ShouldHaveStatus(result, StatusCodes.Status404NotFound);
        }
    }

    // --- What others see ---

    [Fact]
    public async Task PinningAndArchivingForMeLeaveTheChatAsItWasAndTellNobody()
    {
        var events = new Mock<IEventAggregator>();
        var before = (await _f.Conversations.GetByIdAsync(_f.ChatId))!;

        var service = Service(_f.Member, events.Object);
        await service.SetConversationPinnedAsync(_f.ChatId, true);
        await service.SetConversationArchivedForMeAsync(_f.ChatId, true);

        var after = (await _f.Conversations.GetByIdAsync(_f.ChatId))!;
        (after.Version, after.DateModified, after.LastMessageAt)
            .ShouldBe((before.Version, before.DateModified, before.LastMessageAt));
        events.Invocations.ShouldBeEmpty();
    }

    [Fact]
    public async Task ArchivingForEveryoneIsAChangeOthersSee()
    {
        var events = new Mock<IEventAggregator>();
        var before = (await _f.Conversations.GetByIdAsync(_f.ChatId))!;

        await Service(_f.Starter, events.Object).SetConversationArchivedForEveryoneAsync(_f.ChatId, true);

        (await _f.Conversations.GetByIdAsync(_f.ChatId))!.Version.ShouldBe(before.Version + 1);
        events.Verify(e => e.PublishAsync(It.IsAny<AIConversationSavedNotification>(), It.IsAny<CancellationToken>()));
    }

    // --- Today's update call ---

    [Fact]
    public async Task ARenameEchoingAnArchiveOfMyOwnDoesNotArchiveForEveryone()
    {
        await ArchiveForMeAsync(_f.Starter);

        await UpdateAsync(_f.Starter, pinned: false, archived: true, title: "Renamed");

        (await SeenByAsync(_f.Starter)).ShouldBe((false, true, false));
        (await SeenByAsync(_f.Member)).ShouldBe((false, false, false));
    }

    [Fact]
    public async Task ARenameOfAChatArchivedForEveryoneLeavesItSo()
    {
        await ArchiveForEveryoneAsync(_f.Starter);

        await UpdateAsync(_f.Starter, pinned: false, archived: true, title: "Renamed");

        (await SeenByAsync(_f.Member)).ShouldBe((false, true, true));
    }

    [Fact]
    public async Task UpdatingToArchivedArchivesForEveryone()
    {
        await UpdateAsync(_f.Starter, pinned: false, archived: true);

        (await SeenByAsync(_f.Member)).ShouldBe((false, true, true));
    }

    [Fact]
    public async Task UpdatingToNotArchivedRestoresForEveryoneAndForMe()
    {
        await ArchiveForMeAsync(_f.Starter);
        await ArchiveForEveryoneAsync(_f.Starter);

        await UpdateAsync(_f.Starter, pinned: false, archived: false);

        (await SeenByAsync(_f.Starter)).ShouldBe((false, false, false));
        (await SeenByAsync(_f.Member)).ShouldBe((false, false, false));
    }

    [Fact]
    public async Task UpdatingThePinPinsForTheCallerAndLeavesTheChatAsItWas()
    {
        var before = (await _f.Conversations.GetByIdAsync(_f.ChatId))!;

        await UpdateAsync(_f.Starter, pinned: true, archived: false);

        (await SeenByAsync(_f.Starter)).ShouldBe((true, false, false));
        (await SeenByAsync(_f.Member)).ShouldBe((false, false, false));
        var after = (await _f.Conversations.GetByIdAsync(_f.ChatId))!;
        (after.Version, after.DateModified).ShouldBe((before.Version, before.DateModified));
    }

    [Fact]
    public async Task UpdatingTheTitleStillCountsAsAChange()
    {
        var before = (await _f.Conversations.GetByIdAsync(_f.ChatId))!;

        await UpdateAsync(_f.Starter, pinned: false, archived: false, title: "Renamed");

        (await _f.Conversations.GetByIdAsync(_f.ChatId))!.Version.ShouldBe(before.Version + 1);
    }

    // --- The owner's restore ---

    [Fact]
    public async Task RestoringForEveryoneLeavesOtherPeoplesOwnArchives()
    {
        await ArchiveForMeAsync(_f.Member);
        await ArchiveForMeAsync(_f.Starter);
        await ArchiveForEveryoneAsync(_f.Starter);

        await RestoreForEveryoneAsync(_f.Starter);

        (await SeenByAsync(_f.Starter)).ShouldBe((false, false, false));
        (await SeenByAsync(_f.Member)).ShouldBe((false, true, false));
    }

    // --- Changes of owner and access ---

    [Fact]
    public async Task AfterHandOverEachKeepsTheirOwn()
    {
        await ShareChatAsync(_other, Mode.Collaborative);
        await _f.ShareProjectAsync(_other);
        await PinAsync(_f.Starter);
        await ArchiveForMeAsync(_f.Starter);

        _f.SignIn(_f.Starter);
        var handed = await _f.ShareService.TransferConversationOwnerAsync(_f.ChatId, _other, leave: false);

        (handed.IsPinned, handed.IsArchived).ShouldBe((true, true));
        (await SeenByAsync(_other)).ShouldBe((false, false, false));
        (await SeenByAsync(_f.Starter)).ShouldBe((true, true, false));
        ShouldHaveStatus(await ArchiveForEveryoneAsync(_f.Starter), StatusCodes.Status403Forbidden);
        ShouldHaveStatus(await ArchiveForEveryoneAsync(_other), StatusCodes.Status204NoContent);
    }

    [Fact]
    public async Task TheProjectOwnerStandsInUntilTheStarterReturns()
    {
        await _f.DepartAsync(Departure.Removed);

        ShouldHaveStatus(await ArchiveForEveryoneAsync(_f.ProjectOwner), StatusCodes.Status204NoContent);
        await _f.ShareProjectAsync(_f.Starter);

        ShouldHaveStatus(await RestoreForEveryoneAsync(_f.ProjectOwner), StatusCodes.Status403Forbidden);
        (await SeenByAsync(_f.Starter)).ShouldBe((false, true, true));
        ShouldHaveStatus(await RestoreForEveryoneAsync(_f.Starter), StatusCodes.Status204NoContent);
    }

    [Theory]
    [InlineData(Departure.Left)]
    [InlineData(Departure.Removed)]
    [InlineData(Departure.MadeViewer)]
    public async Task APinAndArchiveOutliveLosingAccess(Departure departure)
    {
        await PinAsync(_f.Starter);
        await ArchiveForMeAsync(_f.Starter);

        await _f.DepartAsync(departure);
        await _f.ShareProjectAsync(_f.Starter);

        (await SeenByAsync(_f.Starter)).ShouldBe((true, true, false));
    }

    [Fact]
    public async Task APinIsIgnoredWithoutAccessAndReturnsWithIt()
    {
        await PinAsync(_f.Starter);

        await _f.DepartAsync(Departure.Removed);

        (await ListAsync(_f.Starter, includeArchived: true)).ShouldBeEmpty();
        ShouldHaveStatus(await PinAsync(_f.Starter), StatusCodes.Status404NotFound);
        ShouldHaveStatus(await GetByIdAsync(_f.Starter), StatusCodes.Status404NotFound);

        await _f.ShareProjectAsync(_f.Starter);
        (await ListAsync(_f.Starter)).ShouldHaveSingleItem().IsPinned.ShouldBeTrue();
    }

    // --- Lists ---

    [Fact]
    public async Task TheListLeavesOutWhatIArchivedUnlessAskedForIt()
    {
        await ArchiveForMeAsync(_f.Member);

        (await ListAsync(_f.Member)).ShouldBeEmpty();
        var row = (await ListAsync(_f.Member, includeArchived: true)).ShouldHaveSingleItem();
        (row.IsArchived, row.IsArchivedForEveryone).ShouldBe((true, false));
        (await ListAsync(_f.Starter)).ShouldHaveSingleItem().IsArchived.ShouldBeFalse();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SharedWithMeLeavesOutArchivedChatsUnlessAskedForThem(bool forEveryone)
    {
        await ShareChatAsync(_other, Mode.Live);
        await PinAsync(_other);
        if (forEveryone)
        {
            await ArchiveForEveryoneAsync(_f.Starter);
        }
        else
        {
            await ArchiveForMeAsync(_other);
        }

        (await SharedWithMeAsync(_other)).ShouldBeEmpty();
        var row = (await SharedWithMeAsync(_other, includeArchived: true)).ShouldHaveSingleItem();
        (row.IsPinned, row.IsArchived, row.IsArchivedForEveryone).ShouldBe((true, true, forEveryone));
    }

    // --- Helpers ---

    private async Task<Guid> ReaderAsync(Reader reader)
    {
        switch (reader)
        {
            case Reader.Owner:
                return _f.Starter;
            case Reader.ProjectCollaborator:
                return _f.Member;
            case Reader.ProjectViewer:
                await _f.ShareProjectAsync(_other, Mode.Live);
                return _other;
            case Reader.ChatCollaborator:
                await ShareChatAsync(_other, Mode.Collaborative);
                return _other;
            case Reader.ChatLiveViewer:
                await ShareChatAsync(_other, Mode.Live);
                return _other;
            default:
                var (messages, _) = await _f.Conversations.GetMessagesPagedAsync(_f.ChatId, 0, 1);
                await ShareChatAsync(_other, Mode.Snapshot, messages[0].Id);
                return _other;
        }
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

    private IAIConversationService Service(Guid userKey, IEventAggregator? events = null)
    {
        _f.SignIn(userKey);
        if (events is null)
        {
            return _f.Service;
        }

        var user = Mock.Of<IUser>(u => u.Key == userKey);
        var security = Mock.Of<IBackOfficeSecurity>(s => s.CurrentUser == user);
        return new AIConversationService(
            _f.Conversations,
            Mock.Of<IAIFileStore>(),
            Mock.Of<IBackOfficeSecurityAccessor>(a => a.BackOfficeSecurity == security),
            events,
            ResentTurnFixtures.Repairer(_f.Conversations),
            _f.Access,
            TestRedactor.Create(),
            TestAttachmentGuard.Unused(),
            TestRunLock.Free(), new Mock<ICoreScopeProvider>().Object);
    }

    private Task<IActionResult> PinAsync(Guid userKey)
        => new PinConversationController(Service(userKey)).Pin(_f.ChatId);

    private Task<IActionResult> ArchiveForMeAsync(Guid userKey)
        => new ArchiveConversationForMeController(Service(userKey)).ArchiveForMe(_f.ChatId);

    private Task<IActionResult> ArchiveForEveryoneAsync(Guid userKey)
        => new ArchiveConversationController(Service(userKey)).ArchiveForEveryone(_f.ChatId);

    private Task<IActionResult> RestoreForEveryoneAsync(Guid userKey)
        => new ArchiveConversationController(Service(userKey)).RestoreForEveryone(_f.ChatId);

    private Task<IActionResult> UpdateAsync(Guid userKey, bool pinned, bool archived, string title = "Chat")
        => new UpdateConversationController(Service(userKey), _mapper).Update(
            _f.ChatId,
            new UpdateConversationRequestModel
            {
                ProjectId = _f.ProjectId,
                Title = title,
                IsPinned = pinned,
                IsArchived = archived,
            });

    private Task<IActionResult> GetByIdAsync(Guid userKey)
        => new ByIdConversationController(Service(userKey), _users, _mapper).GetById(_f.ChatId);

    // The pin and archive the user is told of, by whichever call reads the chat for them.
    private async Task<(bool Pinned, bool Archived, bool ForEveryone)> SeenByAsync(Guid userKey)
    {
        if (await GetByIdAsync(userKey) is OkObjectResult { Value: ConversationResponseModel model })
        {
            return (model.IsPinned, model.IsArchived, model.IsArchivedForEveryone);
        }

        var view = (await new SharedViewConversationController(
                ConversationEndpointFixture.ReadService(_f, userKey), _users, _mapper).GetSharedView(_f.ChatId))
            .ShouldBeOfType<OkObjectResult>().Value.ShouldBeOfType<SharedConversationResponseModel>();
        return (view.IsPinned, view.IsArchived, view.IsArchivedForEveryone);
    }

    private async Task<object?> StateAsync(Guid userKey)
        => await _f.Conversations.GetUserStateAsync(_f.ChatId, userKey);

    private async Task<IReadOnlyList<ConversationResponseModel>> ListAsync(Guid userKey, bool includeArchived = false)
        => (await new AllConversationsController(Service(userKey), _users, _mapper).GetList(includeArchived: includeArchived))
            .Result.ShouldBeOfType<OkObjectResult>().Value
            .ShouldBeOfType<PagedViewModel<ConversationResponseModel>>().Items.ToList();

    private async Task<IReadOnlyList<SharedConversationSummaryResponseModel>> SharedWithMeAsync(
        Guid userKey,
        bool includeArchived = false)
        => (await new SharedWithMeConversationsController(
                ConversationEndpointFixture.ReadService(_f, userKey), _users, _mapper)
            .GetSharedWithMeList(includeArchived: includeArchived))
            .Result.ShouldBeOfType<OkObjectResult>().Value
            .ShouldBeOfType<PagedViewModel<SharedConversationSummaryResponseModel>>().Items.ToList();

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
}
