using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Controllers;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Models;
using Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Api.Management.Conversations;
using Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;
using Umbraco.Cms.Api.Common.ViewModels.Pagination;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;

using Xunit;

using Mode = Umbraco.AI.Agent.Conversations.Core.Conversations.AIConversationShareScopeMode;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Api.Management.Projects;

/// <summary>
/// Feature: the project endpoints for owners, members and readers, over the real services and repositories.
/// ProjectOwner owns the project, Starter and Member collaborate on it, and a viewer reads it.
/// </summary>
public sealed class ProjectMemberEndpointTests : IAsyncLifetime
{
    private readonly Guid _viewer = Guid.NewGuid();
    private readonly Guid _stranger = Guid.NewGuid();
    private readonly Guid _disabled = Guid.NewGuid();
    private readonly IUmbracoMapper _mapper = ConversationEndpointFixture.Mapper();
    private StarterLeftFixture _f = null!;
    private IUserService _users = null!;

    public async Task InitializeAsync()
    {
        _f = await StarterLeftFixture.CreateAsync();
        await _f.ShareProjectAsync(_viewer, Mode.Live);
        await _f.ShareProjectAsync(_disabled);
        await _f.SignIn(_f.ProjectOwner).ProjectService.SaveProjectAsync(
            new AIProject { Id = _f.ProjectId, Name = "P", Instructions = "Be brief" });
        _users = Users(
            (_f.ProjectOwner, "Ann", true),
            (_f.Starter, "Sam", true),
            (_f.Member, "Jo", true),
            (_viewer, "Vic", true),
            (_stranger, "Max", true),
            (_disabled, "Dee", false));
    }

    public Task DisposeAsync()
    {
        _f.Dispose();
        return Task.CompletedTask;
    }

    private static IUserService Users(params (Guid Key, string Name, bool Approved)[] known)
    {
        var users = known
            .Select(u => Mock.Of<IUser>(x => x.Key == u.Key && x.Name == u.Name && x.IsApproved == u.Approved))
            .ToList();
        var service = new Mock<IUserService>();
        service.Setup(s => s.GetAsync(It.IsAny<IEnumerable<Guid>>()))
            .ReturnsAsync((IEnumerable<Guid> keys) => users.Where(u => keys.Contains(u.Key)).ToList());
        service.Setup(s => s.GetAsync(It.IsAny<Guid>()))
            .ReturnsAsync((Guid key) => users.FirstOrDefault(u => u.Key == key));
        return service.Object;
    }

    private IAIProjectShareService SharesAs(Guid userKey) => _f.SignIn(userKey).ProjectShareService(_users);

    private Task<IActionResult> GetByIdAsync(Guid userKey)
        => new ByIdProjectController(_f.SignIn(userKey).ProjectService, _users, _mapper).GetById(_f.ProjectId);

    private Task<IActionResult> ShareAsync(Guid userKey, string scopeMode, params Guid[] recipients)
        => new ShareProjectController(SharesAs(userKey), _users, _mapper)
            .Share(_f.ProjectId, new ShareProjectRequestModel { RecipientUserKeys = recipients, ScopeMode = scopeMode });

    private Task<IActionResult> GetSharesAsync(Guid userKey)
        => new GetProjectSharesController(SharesAs(userKey), _users, _mapper).GetShares(_f.ProjectId);

    private Task<IActionResult> RevokeAsync(Guid userKey, Guid recipient)
        => new RevokeProjectShareController(SharesAs(userKey)).Revoke(_f.ProjectId, recipient);

    private Task<IActionResult> StopSharingAsync(Guid userKey)
        => new StopSharingProjectController(SharesAs(userKey)).StopSharing(_f.ProjectId);

    private Task<IActionResult> LeaveAsync(Guid userKey)
        => new LeaveProjectController(SharesAs(userKey)).Leave(_f.ProjectId);

    private Task<IActionResult> TransferAsync(Guid userKey, Guid newOwner, bool leave = false)
        => new TransferProjectOwnerController(SharesAs(userKey), _users, _mapper)
            .TransferOwner(_f.ProjectId, new TransferProjectOwnerRequestModel { UserKey = newOwner, Leave = leave });

    private async Task<PagedViewModel<SharedProjectResponseModel>> SharedWithAsync(Guid userKey, int skip = 0, int take = 100)
    {
        var result = await new SharedWithMeProjectsController(SharesAs(userKey), _users, _mapper)
            .GetSharedWithMe(skip, take);
        return result.Result.ShouldBeOfType<OkObjectResult>().Value
            .ShouldBeOfType<PagedViewModel<SharedProjectResponseModel>>();
    }

    private static T Ok<T>(IActionResult result) => result.ShouldBeOfType<OkObjectResult>().Value.ShouldBeAssignableTo<T>()!;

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

    private async Task<List<ProjectShareResponseModel>> CurrentSharesAsync()
        => Ok<IReadOnlyList<ProjectShareResponseModel>>(await GetSharesAsync(_f.ProjectOwner)).ToList();

    // --- GET {id} ---

    [Theory]
    [InlineData("owner", "Owner")]
    [InlineData("member", "Collaborator")]
    [InlineData("viewer", "Viewer")]
    public async Task APersonOnTheProjectReadsItWithItsInstructions(string who, string access)
    {
        var userKey = who switch { "owner" => _f.ProjectOwner, "member" => _f.Member, _ => _viewer };

        var model = Ok<ProjectResponseModel>(await GetByIdAsync(userKey));

        (model.Access, model.Instructions).ShouldBe((access, "Be brief"));
    }

    [Fact]
    public async Task AStrangerCannotGetTheProject()
        => ShouldHaveStatus(await GetByIdAsync(_stranger), StatusCodes.Status404NotFound);

    [Fact]
    public async Task SomeoneRemovedCannotGetTheProject()
    {
        await RevokeAsync(_f.ProjectOwner, _f.Member);

        ShouldHaveStatus(await GetByIdAsync(_f.Member), StatusCodes.Status404NotFound);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NobodyButTheOwnerCanSaveTheProject(bool viewer)
    {
        var controller = new UpdateProjectController(_f.SignIn(viewer ? _viewer : _f.Member).ProjectService, _mapper);

        ShouldHaveStatus(
            await controller.Update(_f.ProjectId, new ProjectRequestModel { Name = "Mine", Instructions = "Mine" }),
            StatusCodes.Status404NotFound);

        Ok<ProjectResponseModel>(await GetByIdAsync(_f.ProjectOwner)).Instructions.ShouldBe("Be brief");
    }

    [Fact]
    public async Task TheOwnersListSaysOwner()
    {
        var result = await new AllProjectsController(_f.SignIn(_f.ProjectOwner).ProjectService, _users, _mapper).GetAll();

        result.Result.ShouldBeOfType<OkObjectResult>().Value
            .ShouldBeOfType<PagedViewModel<ProjectResponseModel>>()
            .Items.ShouldHaveSingleItem().Access.ShouldBe("Owner");
    }

    [Fact]
    public async Task CreatingAProjectSaysOwner()
    {
        var result = await new CreateProjectController(_f.SignIn(_stranger).ProjectService, _users, _mapper)
            .Create(new ProjectRequestModel { Name = "New" });

        result.ShouldBeOfType<CreatedAtActionResult>().Value.ShouldBeOfType<ProjectResponseModel>().Access.ShouldBe("Owner");
    }

    // --- POST/GET shares ---

    [Theory]
    [InlineData("live", "Live")]
    [InlineData("Collaborative", "Collaborative")]
    public async Task TheOwnerSharesTheProject(string requested, string stored)
    {
        var shares = Ok<IReadOnlyList<ProjectShareResponseModel>>(
            await ShareAsync(_f.ProjectOwner, requested, _stranger));

        var share = shares.Single(s => s.UserKey == _stranger);
        (share.UserName, share.ScopeMode).ShouldBe(("Max", stored));
    }

    [Theory]
    [InlineData("Snapshot")]
    [InlineData("Everything")]
    [InlineData("7")]
    public async Task AScopeModeAProjectCannotHaveIsBadRequest(string scopeMode)
    {
        ShouldHaveStatus(await ShareAsync(_f.ProjectOwner, scopeMode, _stranger), StatusCodes.Status400BadRequest);

        (await CurrentSharesAsync()).ShouldNotContain(s => s.UserKey == _stranger);
    }

    [Fact]
    public async Task SharingWithSomeoneWhoIsNotAUserIsBadRequest()
        => ShouldHaveStatus(
            await ShareAsync(_f.ProjectOwner, "Live", Guid.NewGuid()), StatusCodes.Status400BadRequest);

    [Fact]
    public async Task AMemberCannotShareTheProject()
        => ShouldHaveStatus(await ShareAsync(_f.Member, "Live", _stranger), StatusCodes.Status404NotFound);

    [Fact]
    public async Task AMemberSeesWhoTheProjectIsSharedWith()
    {
        var shares = Ok<IReadOnlyList<ProjectShareResponseModel>>(await GetSharesAsync(_f.Member));

        shares.Select(s => (s.UserKey, s.UserName, s.ScopeMode)).ShouldBe(
            [
                (_f.Starter, "Sam", "Collaborative"),
                (_f.Member, "Jo", "Collaborative"),
                (_viewer, "Vic", "Live"),
                (_disabled, "Dee", "Collaborative"),
            ],
            ignoreOrder: true);
    }

    [Fact]
    public async Task AViewerCannotListTheShares()
        => ShouldHaveStatus(await GetSharesAsync(_viewer), StatusCodes.Status404NotFound);

    [Fact]
    public async Task AStrangerCannotListTheShares()
        => ShouldHaveStatus(await GetSharesAsync(_stranger), StatusCodes.Status404NotFound);

    [Fact]
    public async Task SomeoneRemovedCannotListTheShares()
    {
        await RevokeAsync(_f.ProjectOwner, _f.Member);

        ShouldHaveStatus(await GetSharesAsync(_f.Member), StatusCodes.Status404NotFound);
    }

    // --- DELETE shares/{userKey}, shares, shares/me ---

    [Fact]
    public async Task TheOwnerRemovesSomeone()
    {
        ShouldHaveStatus(await RevokeAsync(_f.ProjectOwner, _f.Member), StatusCodes.Status204NoContent);

        (await CurrentSharesAsync()).ShouldNotContain(s => s.UserKey == _f.Member);
    }

    [Fact]
    public async Task RemovingSomeoneWithNoShareIsNotFound()
        => ShouldHaveStatus(await RevokeAsync(_f.ProjectOwner, _stranger), StatusCodes.Status404NotFound);

    [Fact]
    public async Task AMemberCannotRemoveSomeone()
        => ShouldHaveStatus(await RevokeAsync(_f.Member, _viewer), StatusCodes.Status404NotFound);

    [Fact]
    public async Task TheOwnerStopsSharing()
    {
        ShouldHaveStatus(await StopSharingAsync(_f.ProjectOwner), StatusCodes.Status204NoContent);

        (await CurrentSharesAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task AMemberCannotStopSharing()
        => ShouldHaveStatus(await StopSharingAsync(_f.Member), StatusCodes.Status404NotFound);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task APersonOnTheProjectLeavesIt(bool viewer)
    {
        var userKey = viewer ? _viewer : _f.Member;

        ShouldHaveStatus(await LeaveAsync(userKey), StatusCodes.Status204NoContent);
        ShouldHaveStatus(await GetByIdAsync(userKey), StatusCodes.Status404NotFound);
    }

    [Fact]
    public async Task TheOwnerCannotLeave()
        => ShouldHaveStatus(await LeaveAsync(_f.ProjectOwner), StatusCodes.Status400BadRequest);

    [Fact]
    public async Task LeavingAProjectNotSharedWithYouIsNotFound()
        => ShouldHaveStatus(await LeaveAsync(_stranger), StatusCodes.Status404NotFound);

    // --- PUT owner ---

    [Theory]
    [InlineData(false, "Collaborator")]
    [InlineData(true, "None")]
    public async Task HandingOverSaysWhatTheOldOwnerStillHas(bool leave, string access)
        => Ok<ProjectResponseModel>(await TransferAsync(_f.ProjectOwner, _f.Member, leave)).Access.ShouldBe(access);

    [Theory]
    [InlineData("viewer")]
    [InlineData("stranger")]
    [InlineData("disabled")]
    [InlineData("missing")]
    public async Task HandingOverToSomeoneWhoCannotOwnItIsBadRequest(string who)
    {
        var newOwner = who switch
        {
            "viewer" => _viewer,
            "stranger" => _stranger,
            "disabled" => _disabled,
            _ => Guid.NewGuid(),
        };

        ShouldHaveStatus(await TransferAsync(_f.ProjectOwner, newOwner), StatusCodes.Status400BadRequest);
        Ok<ProjectResponseModel>(await GetByIdAsync(_f.ProjectOwner)).Access.ShouldBe("Owner");
    }

    [Fact]
    public async Task AMemberCannotHandTheProjectOver()
        => ShouldHaveStatus(await TransferAsync(_f.Member, _f.Starter), StatusCodes.Status404NotFound);

    // --- GET shared-with-me ---

    [Theory]
    [InlineData(false, "Collaborative")]
    [InlineData(true, "Live")]
    public async Task AProjectSharedWithYouIsListed(bool viewer, string scopeMode)
    {
        var page = await SharedWithAsync(viewer ? _viewer : _f.Member);

        var row = page.Items.ShouldHaveSingleItem();
        (row.Id, row.Name, row.OwnerName, row.ScopeMode).ShouldBe((_f.ProjectId, "P", "Ann", scopeMode));
    }

    [Fact]
    public async Task YourOwnProjectIsNotListedAsSharedWithYou()
    {
        _f.AddOwnerShareRow();

        (await SharedWithAsync(_f.ProjectOwner)).Total.ShouldBe(0);
    }

    [Fact]
    public async Task ARemovedPersonNoLongerHasItListed()
    {
        await RevokeAsync(_f.ProjectOwner, _f.Member);

        (await SharedWithAsync(_f.Member)).Total.ShouldBe(0);
    }

    [Fact]
    public async Task TheSharedListPagesNewestShareFirst()
    {
        var other = (await _f.Projects.SaveAsync(new AIProject { Name = "Q", UserKey = _stranger }, _ => { })).Id;
        await _f.ProjectShares.SaveAsync(new AIProjectShare
        {
            ProjectId = other,
            SharedWithUserKey = _f.Member,
            SharedByUserKey = _stranger,
            ScopeMode = Mode.Collaborative,
        });

        var first = await SharedWithAsync(_f.Member, 0, 1);
        var second = await SharedWithAsync(_f.Member, 1, 1);

        (first.Total, first.Items.Single().Id, second.Items.Single().Id).ShouldBe((2, other, _f.ProjectId));
    }
}
