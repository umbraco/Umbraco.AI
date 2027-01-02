using System.Text.Json;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Controllers;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;
using Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Attachments;
using Umbraco.AI.Web.Api.Management.Context.Models;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Api.Management.Conversations;

/// <summary>
/// Feature: <c>PUT conversations/{id}/attachments</c>. The acting user is a collaborator unless a test says
/// otherwise; the stored chat has one context of the owner's.
/// </summary>
public class ConversationAttachmentEndpointTests
{
    private readonly AttachmentServiceFixture _f = new();

    private Task<IActionResult> PutAsync(IEnumerable<Guid> contextIds, params ContextResourceModel[] resources)
        => new UpdateConversationAttachmentsController(
                _f.ConversationService,
                ConversationEndpointFixture.Users((_f.Member, "Jo")),
                ConversationEndpointFixture.Mapper())
            .UpdateAttachments(
                _f.ConversationId,
                new ConversationAttachmentsRequestModel { ContextIds = contextIds, Resources = resources });

    private static ContextResourceModel Text() => new()
    {
        Id = Guid.NewGuid(),
        ResourceTypeId = AttachmentServiceFixture.ResourceTypeId,
        Name = "Note",
        Settings = JsonSerializer.SerializeToElement(new { content = "hi" }),
    };

    private static ConversationResponseModel Saved(IActionResult result)
        => result.ShouldBeOfType<OkObjectResult>().Value.ShouldBeOfType<ConversationResponseModel>();

    private static void ShouldHaveStatus(IActionResult result, int status)
        => result.ShouldBeAssignableTo<ObjectResult>()!.StatusCode.ShouldBe(status);

    [Fact]
    public async Task AMembersContextComesBackAsTheirs()
    {
        var saved = Saved(await PutAsync([_f.OwnersContext, _f.UsableContext]));

        saved.ContextAttributions.ShouldHaveSingleItem().AddedByName.ShouldBe("Jo");
    }

    [Fact]
    public async Task AMembersResourceComesBackAsTheirs()
    {
        var resource = Saved(await PutAsync([_f.OwnersContext], Text())).AttributedResources.ShouldHaveSingleItem();

        (resource.AddedByUserKey, resource.AddedByName).ShouldBe((_f.Member, "Jo"));
    }

    [Fact]
    public async Task TheAnswerSaysTheCallerCollaborates()
        => Saved(await PutAsync([_f.OwnersContext])).Access.ShouldBe("Collaborator");

    [Fact]
    public async Task WhoAttachedAResourceIsOnTheWireUnderResources()
    {
        var saved = Saved(await PutAsync([_f.OwnersContext], Text()));

        var json = JsonSerializer.SerializeToElement(saved, JsonSerializerOptions.Web);

        json.GetProperty("resources")[0].GetProperty("addedByName").GetString().ShouldBe("Jo");
    }

    [Fact]
    public async Task RemovingTheOwnersContextIsForbidden()
        => ShouldHaveStatus(await PutAsync([]), StatusCodes.Status403Forbidden);

    [Fact]
    public async Task AddingSomethingTheCallerCannotUseIsForbidden()
        => ShouldHaveStatus(
            await PutAsync([_f.OwnersContext, _f.UnreadableContentContext]), StatusCodes.Status403Forbidden);

    [Fact]
    public async Task SomeoneWhoIsNotAMemberGetsNotFound()
    {
        _f.Acting = Guid.NewGuid();

        ShouldHaveStatus(await PutAsync([_f.OwnersContext]), StatusCodes.Status404NotFound);
    }
}
