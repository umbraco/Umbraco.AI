using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Conversations.Core.Projects;
using Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Controllers;

using Xunit;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Api.Management.Projects;

public class DeleteProjectControllerTests
{
    private readonly Guid _id = Guid.NewGuid();

    [Fact]
    public async Task Delete_WhenOthersConversationsAreLeft_Returns400SayingTheyAreOtherPeoples()
    {
        var service = new Mock<IAIProjectService>();
        service.Setup(s => s.DeleteProjectAsync(_id, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AIProjectInUseException(_id));

        var result = await new DeleteProjectController(service.Object).Delete(_id);

        var problem = result.ShouldBeOfType<BadRequestObjectResult>().Value.ShouldBeOfType<ProblemDetails>();
        problem.Status.ShouldBe(StatusCodes.Status400BadRequest);
        problem.Detail.ShouldNotBeNull().ShouldContain("other people");
        // It can also be the caller's own chat, created while the delete ran.
        problem.Detail.ShouldNotBeNull().ShouldContain("created just now");
    }
}
