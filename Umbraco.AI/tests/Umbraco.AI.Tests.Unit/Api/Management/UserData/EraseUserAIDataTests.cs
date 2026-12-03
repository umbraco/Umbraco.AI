// MEM-24 — An admin erases a user's AI data (AC1, AC7-AC10)
using System.Security.Claims;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.PersonalContext;
using Umbraco.AI.Core.UserData;
using Umbraco.AI.Web.Api.Management.UserData.Controllers;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Security.Authorization;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Web.Common.Authorization;

using static Umbraco.AI.Tests.Unit.Api.Management.AIAuthorizationTestHelper;

namespace Umbraco.AI.Tests.Unit.Api.Management.UserData;

// Real entry point: the erase controller action behind DELETE /umbraco/ai/management/api/v1/users/{userKey}/ai-data,
// over the real IAIUserDataEraseService, the real personal-context handler and service, and an in-memory
// IAIPersonalContextRepository. The notification is delivered to the handler by a fake IEventAggregator;
// IUserService and the CMS authorization service are mocks. AC8 (Users section) is the controller's
// [Authorize] policy, read off the real type; the CMS evaluates it before the action runs.
// AC2, AC3 are in the Agent test project (its notification handler), AC4-AC6, AC11, AC12 are screen checks
// in the user-data frontend test.
public class EraseUserAIDataTests
{
    private static readonly Guid SophieKey = Guid.NewGuid();

    public abstract class Fixture
    {
        private protected readonly InMemoryAIPersonalContextRepository Repository = new();
        private protected readonly Mock<IUserService> UserService = new();
        private protected readonly Mock<IAuthorizationService> Authorization = new();
        private protected readonly EraseUserAIDataController Controller;

        private protected Fixture()
        {
            var personalContextService = new AIPersonalContextService(
                Repository,
                Mock.Of<IAIContextService>(),
                new AIContextResourceTypeCollection(() => []),
                Mock.Of<IBackOfficeSecurityAccessor>());

            var handler = new UserDataErasingPersonalContextHandler(personalContextService);
            var eventAggregator = new Mock<IEventAggregator>();
            eventAggregator
                .Setup(e => e.PublishAsync(It.IsAny<AIUserDataErasingNotification>(), It.IsAny<CancellationToken>()))
                .Returns((AIUserDataErasingNotification n, CancellationToken ct) => handler.HandleAsync(n, ct));

            UserService.Setup(s => s.GetAsync(SophieKey)).ReturnsAsync(Mock.Of<IUser>());
            SetupAuthorization(succeeds: true);

            Controller = new EraseUserAIDataController(
                Authorization.Object,
                UserService.Object,
                new AIUserDataEraseService(eventAggregator.Object))
            {
                ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
            };
        }

        private protected void SetupAuthorization(bool succeeds)
            => Authorization
                .Setup(a => a.AuthorizeAsync(
                    It.IsAny<ClaimsPrincipal>(),
                    It.IsAny<object?>(),
                    AuthorizationPolicies.UserPermissionByResource))
                .ReturnsAsync(succeeds ? AuthorizationResult.Success() : AuthorizationResult.Failed());

        private protected Task SeedPersonalContextAsync(Guid userKey)
            => Repository.SaveAsync(new AIPersonalContext
            {
                UserKey = userKey,
                ContextIds = [Guid.NewGuid()],
                Resources = [new AIContextResource(Guid.NewGuid()) { ResourceTypeId = "text", Name = "Notes" }],
            });

        private protected Task<IActionResult> EraseAsync(Guid userKey) => Controller.EraseUserAIData(userKey);
    }

    #region Happy path

    public class GivenAUserWithPersonalContext : Fixture
    {
        public GivenAUserWithPersonalContext()
        {
            // Sophie has picked contexts and resources; an admin with permission on her is signed in.
            SeedPersonalContextAsync(SophieKey).GetAwaiter().GetResult();
        }

        // AC1
        [Fact]
        public async Task Erase_ReturnsNoContent()
        {
            var result = await EraseAsync(SophieKey);

            result.ShouldBeOfType<NoContentResult>();
        }

        // AC1
        [Fact]
        public async Task Erase_EmptiesThePersonalContext()
        {
            await EraseAsync(SophieKey);

            (await Repository.GetByUserKeyAsync(SophieKey)).ShouldBeNull();
        }

        [Fact]
        public async Task Erase_LeavesOtherUsersAlone()
        {
            var annaKey = Guid.NewGuid();
            await SeedPersonalContextAsync(annaKey);

            await EraseAsync(SophieKey);

            (await Repository.GetByUserKeyAsync(annaKey)).ShouldNotBeNull();
        }

        [Fact]
        public async Task Erase_ChecksPermissionOnTheRequestedUser()
        {
            await EraseAsync(SophieKey);

            Authorization.Verify(a => a.AuthorizeAsync(
                It.IsAny<ClaimsPrincipal>(),
                It.Is<object?>(r => r is UserPermissionResource
                    && ((UserPermissionResource)r).UserKeys.SequenceEqual(new[] { SophieKey })),
                AuthorizationPolicies.UserPermissionByResource), Times.Once);
        }
    }

    public class GivenAUserWithNoAIData : Fixture
    {
        // AC7
        [Fact]
        public async Task Erase_ReturnsNoContent()
        {
            var result = await EraseAsync(SophieKey);

            result.ShouldBeOfType<NoContentResult>();
        }

        // AC7
        [Fact]
        public async Task Erase_Twice_ReturnsNoContentBothTimes()
        {
            await EraseAsync(SophieKey);
            var second = await EraseAsync(SophieKey);

            second.ShouldBeOfType<NoContentResult>();
        }
    }

    #endregion

    #region Sad path

    public class GivenACallerWithoutUsersSectionAccess
    {
        // AC8
        [Fact]
        public void Erase_RequiresTheUsersSection()
            => GetPolicies(typeof(EraseUserAIDataController))
                .ShouldContain(AuthorizationPolicies.SectionAccessUsers);

        [Fact]
        public void Erase_StillRequiresBackOfficeAccess()
            => GetPolicies(typeof(EraseUserAIDataController))
                .ShouldContain(AuthorizationPolicies.BackOfficeAccess);
    }

    public class GivenAnAdminWhoCannotAccessThatUser : Fixture
    {
        public GivenAnAdminWhoCannotAccessThatUser()
        {
            // Admin start nodes / group rules do not cover Sophie.
            SetupAuthorization(succeeds: false);
            SeedPersonalContextAsync(SophieKey).GetAwaiter().GetResult();
        }

        // AC9
        [Fact]
        public async Task Erase_IsForbidden()
        {
            var result = await EraseAsync(SophieKey);

            result.ShouldBeOfType<StatusCodeResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        }

        [Fact]
        public async Task Erase_KeepsTheData()
        {
            await EraseAsync(SophieKey);

            (await Repository.GetByUserKeyAsync(SophieKey)).ShouldNotBeNull();
        }

        [Fact]
        public async Task Erase_DoesNotRevealWhetherTheUserExists()
        {
            var result = await EraseAsync(Guid.NewGuid());

            result.ShouldBeOfType<StatusCodeResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        }
    }

    public class GivenNoUserWithThatKey : Fixture
    {
        // AC10
        [Fact]
        public async Task Erase_ReturnsNotFound()
        {
            var result = await EraseAsync(Guid.NewGuid());

            result.ShouldBeOfType<NotFoundObjectResult>();
        }
    }

    #endregion
}
