using System.Text.Json;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Controllers;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Mapping;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Controllers;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Mapping;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Models;
using Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Attachments;
using Umbraco.AI.Web.Api.Management.Context.Models;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Services;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Api.Management;

/// <summary>
/// Feature: saving a chat or project with something the user can't use answers 403, not the 404 the
/// update endpoints give for a chat or project they can't see. Runs the real services.
/// </summary>
public class AttachmentForbiddenApiTests
{
    private readonly AttachmentServiceFixture _fixture = new();
    private readonly IUmbracoMapper _mapper;

    public AttachmentForbiddenApiTests()
    {
        _fixture.Acting = _fixture.Owner;
        _fixture.StoredContexts.Clear();

        _mapper = new UmbracoMapper(
            new MapDefinitionCollection(() => new IMapDefinition[]
            {
                new ConversationMapDefinition(),
                new ProjectMapDefinition(),
            }),
            Mock.Of<ICoreScopeProvider>(),
            NullLogger<UmbracoMapper>.Instance);
    }

    [Fact]
    public async Task CreatingAChat_WithContentTheUserCannotRead_Returns403()
        => ShouldBeForbidden(await new CreateConversationController(_fixture.ConversationService, Mock.Of<IUserService>(), _mapper)
            .Create(new CreateConversationRequestModel { Resources = [UnreadableContent()] }));

    [Fact]
    public async Task UpdatingAChat_WithContentTheUserCannotRead_Returns403()
        => ShouldBeForbidden(await new UpdateConversationController(_fixture.ConversationService, _mapper)
            .Update(_fixture.ConversationId, new UpdateConversationRequestModel { Resources = [UnreadableContent()] }));

    [Fact]
    public async Task CreatingAProject_WithContentTheUserCannotRead_Returns403()
        => ShouldBeForbidden(await new CreateProjectController(_fixture.ProjectService, Mock.Of<IUserService>(), _mapper)
            .Create(new ProjectRequestModel { Name = "P", Resources = [UnreadableContent()] }));

    [Fact]
    public async Task UpdatingAProject_WithContentTheUserCannotRead_Returns403()
        => ShouldBeForbidden(await new UpdateProjectController(_fixture.ProjectService, _mapper)
            .Update(_fixture.ProjectId, new ProjectRequestModel { Name = "P", Resources = [UnreadableContent()] }));

    private static void ShouldBeForbidden(IActionResult result)
        => result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);

    private static ContextResourceModel UnreadableContent() => new()
    {
        Id = Guid.NewGuid(),
        ResourceTypeId = "content",
        Name = "Page",
        Settings = JsonSerializer.SerializeToElement(new { contentId = Guid.NewGuid() }),
    };
}
