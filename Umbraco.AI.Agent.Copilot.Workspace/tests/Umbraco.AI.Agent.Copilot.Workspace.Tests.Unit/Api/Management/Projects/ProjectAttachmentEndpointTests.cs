using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Access;
using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Controllers;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Models;
using Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Api.Management.Conversations;
using Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Attachments;
using Umbraco.Cms.Core.Events;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Api.Management.Projects;

/// <summary>
/// Feature: <c>PUT projects/{id}/attachments</c>. The acting user is a collaborator unless a test says
/// otherwise; the stored project has one context of the owner's.
/// </summary>
public class ProjectAttachmentEndpointTests
{
    private readonly AttachmentServiceFixture _f = new();

    private Task<IActionResult> PutAsync(params Guid[] contextIds)
        => new UpdateProjectAttachmentsController(
                _f.ProjectService,
                ConversationEndpointFixture.Users((_f.Member, "Jo")),
                ConversationEndpointFixture.Mapper())
            .UpdateAttachments(_f.ProjectId, new ProjectAttachmentsRequestModel { ContextIds = contextIds });

    private static ProjectResponseModel Saved(IActionResult result)
        => result.ShouldBeOfType<OkObjectResult>().Value.ShouldBeOfType<ProjectResponseModel>();

    private static void ShouldHaveStatus(IActionResult result, int status)
        => result.ShouldBeAssignableTo<ObjectResult>()!.StatusCode.ShouldBe(status);

    [Fact]
    public async Task TheAnswerIsTheProjectAsACollaboratorReadsIt()
    {
        var saved = Saved(await PutAsync(_f.OwnersContext, _f.UsableContext));

        (saved.Access, saved.Instructions).ShouldBe(("Collaborator", "Stored instructions"));
        saved.ContextAttributions.ShouldHaveSingleItem().AddedByName.ShouldBe("Jo");
    }

    [Fact]
    public async Task TheOwnerIsToldTheyOwnIt()
    {
        _f.Acting = _f.Owner;

        Saved(await PutAsync()).Access.ShouldBe("Owner");
    }

    [Fact]
    public async Task RemovingTheOwnersContextIsForbidden()
        => ShouldHaveStatus(await PutAsync(), StatusCodes.Status403Forbidden);

    [Fact]
    public async Task AddingSomethingTheCallerCannotUseIsForbidden()
        => ShouldHaveStatus(await PutAsync(_f.OwnersContext, _f.UnreadableContentContext), StatusCodes.Status403Forbidden);

    [Fact]
    public async Task AViewerGetsNotFound()
    {
        _f.MemberProjectAccess = AIConversationAccessLevel.Viewer;

        ShouldHaveStatus(await PutAsync(_f.OwnersContext), StatusCodes.Status404NotFound);
        _f.SavedProject.ShouldBeNull();
    }

    [Fact]
    public async Task ASaveCancelledByAHandlerIsBadRequest()
    {
        var events = new Mock<IEventAggregator>();
        events
            .Setup(e => e.PublishAsync(It.IsAny<AIProjectSavingNotification>(), It.IsAny<CancellationToken>()))
            .Callback((AIProjectSavingNotification n, CancellationToken _) => n.Cancel = true)
            .Returns(Task.CompletedTask);
        _f.ProjectEvents = events.Object;

        ShouldHaveStatus(await PutAsync(_f.OwnersContext), StatusCodes.Status400BadRequest);
        _f.SavedProject.ShouldBeNull();
    }
}
