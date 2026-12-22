using Microsoft.AspNetCore.Mvc;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Controllers;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Controllers;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Models;
using Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Conversations;
using Umbraco.Cms.Api.Common.ViewModels.Pagination;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Services;

using Xunit;

using Mode = Umbraco.AI.Agent.Conversations.Core.Conversations.AIConversationShareScopeMode;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Api.Management.Conversations;

/// <summary>
/// Feature: finding a chat in a shared project, and what the "shared" signs are told, by access level.
/// The fixture's chat is in a project: ProjectOwner owns the project, Starter the chat, Member takes part.
/// </summary>
public sealed class ProjectChatsEndpointTests : IAsyncLifetime
{
    private readonly Guid _viewer = Guid.NewGuid();
    private readonly Guid _chatMember = Guid.NewGuid();
    private readonly Guid _stranger = Guid.NewGuid();
    private readonly IUmbracoMapper _mapper = ConversationEndpointFixture.Mapper();
    private StarterLeftFixture _f = null!;
    private IUserService _users = null!;

    public async Task InitializeAsync()
    {
        _f = await StarterLeftFixture.CreateAsync();
        await _f.ShareProjectAsync(_viewer, Mode.Live);
        await _f.Shares.SaveAsync(new AIConversationShare
        {
            ConversationId = _f.ChatId,
            SharedWithUserKey = _chatMember,
            SharedByUserKey = _f.Starter,
            ScopeMode = Mode.Collaborative,
        });
        _users = ConversationEndpointFixture.Users((_f.Starter, "Sam"), (_f.ProjectOwner, "Pat"), (_f.Member, "Jo"));
    }

    public Task DisposeAsync()
    {
        _f.Dispose();
        return Task.CompletedTask;
    }

    private async Task<PagedViewModel<ConversationResponseModel>> ListAsync(
        Guid userKey, string? filter = null, bool startedByMe = false, Guid? projectId = null)
    {
        var result = await new AllConversationsController(_f.SignIn(userKey).Service, _users, _mapper)
            .GetList(projectId: projectId ?? _f.ProjectId, filter: filter, startedByMe: startedByMe);
        return result.Result.ShouldBeOfType<OkObjectResult>().Value
            .ShouldBeOfType<PagedViewModel<ConversationResponseModel>>();
    }

    private async Task<ConversationResponseModel> GetByIdAsync(Guid userKey)
        => (await new ByIdConversationController(_f.SignIn(userKey).Service, _users, _mapper).GetById(_f.ChatId))
            .ShouldBeOfType<OkObjectResult>().Value.ShouldBeOfType<ConversationResponseModel>();

    private async Task<ProjectResponseModel> GetProjectAsync(Guid userKey)
        => (await new ByIdProjectController(_f.SignIn(userKey).ProjectService, _users, _mapper).GetById(_f.ProjectId))
            .ShouldBeOfType<OkObjectResult>().Value.ShouldBeOfType<ProjectResponseModel>();

    private Task<IActionResult> GetSharesAsync(Guid userKey)
    {
        _f.SignIn(userKey);
        return new GetConversationSharesController(_f.ShareService, _users, _mapper).GetShares(_f.ChatId);
    }

    private Guid Caller(string who) => who switch
    {
        "projectOwner" => _f.ProjectOwner,
        "starter" => _f.Starter,
        "member" => _f.Member,
        "viewer" => _viewer,
        "chatMember" => _chatMember,
        _ => _stranger,
    };

    [Theory]
    [InlineData("starter")]
    [InlineData("member")]
    [InlineData("viewer")]
    [InlineData("projectOwner")]
    public async Task Rows_NameWhoStartedEachChat(string who)
    {
        var row = (await ListAsync(Caller(who))).Items.Single();

        row.StartedByUserKey.ShouldBe(_f.Starter);
        row.StartedByName.ShouldBe("Sam");
    }

    [Fact]
    public async Task Rows_StarterWhoNoLongerExists_IsUnknownUser()
    {
        _users = ConversationEndpointFixture.Users();

        (await ListAsync(_f.Member)).Items.Single().StartedByName.ShouldBe("Unknown user");
    }

    [Fact]
    public async Task Rows_NamesAreLookedUpOnce()
    {
        await _f.Conversations.CreateAsync(new AIConversation { UserKey = _f.Member, ProjectId = _f.ProjectId });
        var users = new Mock<IUserService>();
        users.Setup(u => u.GetAsync(It.IsAny<IEnumerable<Guid>>())).ReturnsAsync([]);
        _users = users.Object;

        await ListAsync(_f.Member);

        users.Verify(u => u.GetAsync(It.IsAny<IEnumerable<Guid>>()), Times.Once);
    }

    [Fact]
    public async Task ById_NamesTheOwner()
        => (await GetByIdAsync(_chatMember)).StartedByName.ShouldBe("Sam");

    [Theory]
    [InlineData("starter", true)]
    [InlineData("member", false)]
    [InlineData("chatMember", false)]
    public async Task ById_HasActiveShares_IsForTheOwnerOnly(string who, bool expected)
        => (await GetByIdAsync(Caller(who))).HasActiveShares.ShouldBe(expected);

    [Theory]
    [InlineData("starter", true)]
    [InlineData("member", false)]
    [InlineData("viewer", false)]
    public async Task Rows_HasActiveShares_IsForTheOwnerOnly(string who, bool expected)
        => (await ListAsync(Caller(who))).Items.Single().HasActiveShares.ShouldBe(expected);

    [Theory]
    [InlineData("projectOwner", true)]
    [InlineData("member", false)]
    [InlineData("viewer", false)]
    public async Task Project_NamesItsOwnerAndTellsOnlyThemItIsShared(string who, bool shared)
    {
        var project = await GetProjectAsync(Caller(who));

        project.OwnerName.ShouldBe("Pat");
        project.HasActiveShares.ShouldBe(shared);
    }

    [Fact]
    public async Task ProjectList_NamesItsOwnerAndSaysItIsShared()
    {
        var result = await new AllProjectsController(_f.SignIn(_f.ProjectOwner).ProjectService, _users, _mapper).GetAll();

        var project = result.Result.ShouldBeOfType<OkObjectResult>().Value
            .ShouldBeOfType<PagedViewModel<ProjectResponseModel>>().Items.Single();
        project.OwnerName.ShouldBe("Pat");
        project.HasActiveShares.ShouldBeTrue();
    }

    [Fact]
    public async Task ProjectAttachmentsAnswer_StillSaysItIsShared()
        => (await _f.SignIn(_f.ProjectOwner).ProjectService.UpdateProjectAttachmentsAsync(_f.ProjectId, [], []))
            .HasActiveShares.ShouldBeTrue();

    [Fact]
    public async Task ChatAttachmentsAnswer_StillSaysItIsShared()
        => (await _f.SignIn(_f.Starter).Service.UpdateConversationAttachmentsAsync(_f.ChatId, [], []))
            .HasActiveShares.ShouldBeTrue();

    [Theory]
    [InlineData("starter")]
    [InlineData("member")]
    [InlineData("chatMember")]
    [InlineData("projectOwner")]
    public async Task Shares_AreListedForCollaborators(string who)
        => (await GetSharesAsync(Caller(who))).ShouldBeOfType<OkObjectResult>().Value
            .ShouldBeAssignableTo<IEnumerable<ConversationShareResponseModel>>()!
            .Single().UserKey.ShouldBe(_chatMember);

    [Theory]
    [InlineData("viewer")]
    [InlineData("stranger")]
    public async Task Shares_AreNotListedForOthers(string who)
        => (await GetSharesAsync(Caller(who))).ShouldBeOfType<NotFoundObjectResult>();

    [Theory]
    [InlineData("member", "cha", false, 1)]
    [InlineData("member", "other", false, 0)]
    [InlineData("member", null, true, 0)]
    [InlineData("starter", null, true, 1)]
    [InlineData("chatMember", null, false, 0)]
    [InlineData("stranger", null, false, 0)]
    public async Task List_FiltersWithinWhatTheCallerSees(string who, string? filter, bool startedByMe, int expected)
        => (await ListAsync(Caller(who), filter, startedByMe)).Total.ShouldBe(expected);
}
