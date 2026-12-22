using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;

using Umbraco.AI.Core.Security;
using Umbraco.AI.Core.Versioning;
using Umbraco.AI.Web.Api.Management.Versioning.Controllers;
using Umbraco.Cms.Core.Mapping;

using static Umbraco.AI.Tests.Unit.Api.Management.AIAuthorizationTestHelper;

namespace Umbraco.AI.Tests.Unit.Api.Management.Versioning;

/// <summary>
/// What a rollback answers once the user is allowed to do it: 404 for a missing entity or version,
/// 400 when the service refuses, 204 on success.
/// </summary>
public class RollbackResultTests
{
    private static Mock<IAIVersionableEntityAdapter> CreateAdapter(bool entityExists)
    {
        var adapter = new Mock<IAIVersionableEntityAdapter>();
        adapter.SetupGet(a => a.EntityTypeName).Returns("Profile");
        adapter.SetupGet(a => a.RollbackPermission).Returns(AIPermissions.ManageProfiles);
        adapter.Setup(a => a.GetEntityAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(entityExists ? new object() : null);
        adapter.Setup(a => a.RollbackAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        return adapter;
    }

    private static EntityVersionHistoryController CreateController(
        Mock<IAIVersionableEntityAdapter> adapter,
        bool versionExists)
    {
        var adapters = new AIVersionableEntityAdapterCollection(() => [adapter.Object]);
        var versionService = new Mock<IAIEntityVersionService>();
        versionService.Setup(v => v.GetVersionAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(versionExists ? new AIEntityVersion() : null);
        return new EntityVersionHistoryController(
            versionService.Object,
            adapters,
            Mock.Of<IUmbracoMapper>(),
            CreateAuthorizationService(hasSection: true, verbs: [AIPermissions.ManageProfiles]))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
    }

    private static int? StatusOf(IActionResult result) => (result as IStatusCodeActionResult)?.StatusCode;

    private static void VerifyNotRolledBack(Mock<IAIVersionableEntityAdapter> adapter)
        => adapter.Verify(
            a => a.RollbackAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Never);

    [Fact]
    public async Task Rollback_WhenEntityIsMissing_Returns404()
    {
        // Given a user who may roll back profiles and a profile that does not exist
        var adapter = CreateAdapter(entityExists: false);
        var controller = CreateController(adapter, versionExists: true);

        // When  they roll it back
        var result = await controller.RollbackToVersion("profile", Guid.NewGuid(), 1);

        // Then  the response is 404 and nothing was rolled back
        StatusOf(result).ShouldBe(StatusCodes.Status404NotFound);
        VerifyNotRolledBack(adapter);
    }

    [Fact]
    public async Task Rollback_WhenVersionIsMissing_Returns404()
    {
        // Given a user who may roll back profiles and a profile that has no such version
        var adapter = CreateAdapter(entityExists: true);
        var controller = CreateController(adapter, versionExists: false);

        // When  they roll it back to that version
        var result = await controller.RollbackToVersion("profile", Guid.NewGuid(), 7);

        // Then  the response is 404 and nothing was rolled back
        StatusOf(result).ShouldBe(StatusCodes.Status404NotFound);
        VerifyNotRolledBack(adapter);
    }

    [Fact]
    public async Task Rollback_WhenServiceRefuses_Returns400WithTheReason()
    {
        // Given a profile and version that exist, and an adapter whose rollback is refused
        var adapter = CreateAdapter(entityExists: true);
        adapter.Setup(a => a.RollbackAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Duplicate grader id 'abc'."));
        var controller = CreateController(adapter, versionExists: true);

        // When  the user rolls it back
        var result = await controller.RollbackToVersion("profile", Guid.NewGuid(), 1);

        // Then  the response is 400 and the detail carries the reason
        StatusOf(result).ShouldBe(StatusCodes.Status400BadRequest);
        var problem = result.ShouldBeOfType<BadRequestObjectResult>().Value.ShouldBeOfType<ProblemDetails>();
        problem.Detail.ShouldBe("Duplicate grader id 'abc'.");
    }

    [Fact]
    public async Task Rollback_WhenEntityAndVersionExist_Returns204()
    {
        // Given a profile and version that exist
        var adapter = CreateAdapter(entityExists: true);
        var controller = CreateController(adapter, versionExists: true);

        // When  the user rolls it back
        var result = await controller.RollbackToVersion("profile", Guid.NewGuid(), 1);

        // Then  the response is 204 and the adapter rolled it back
        result.ShouldBeOfType<NoContentResult>();
        adapter.Verify(a => a.RollbackAsync(It.IsAny<Guid>(), 1, It.IsAny<CancellationToken>()), Times.Once);
    }
}
