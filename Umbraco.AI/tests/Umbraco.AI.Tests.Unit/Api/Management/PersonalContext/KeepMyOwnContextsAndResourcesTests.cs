// MEM-18 — Keep my own contexts and resources (AC1, AC3-AC6, AC9, AC10, AC15, AC16)
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;

using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.PersonalContext;
using Umbraco.AI.Core.Settings;
using Umbraco.AI.Tests.Common.Builders;
using Umbraco.AI.Web.Api.Management.Context.Mapping;
using Umbraco.AI.Web.Api.Management.Context.Models;
using Umbraco.AI.Web.Api.Management.PersonalContext.Controllers;
using Umbraco.AI.Web.Api.Management.PersonalContext.Mapping;
using Umbraco.AI.Web.Api.Management.PersonalContext.Models;
using Umbraco.AI.Web.Api.Management.Settings.Controllers;
using Umbraco.AI.Web.Api.Management.Settings.Mapping;
using Umbraco.AI.Web.Api.Management.Settings.Models;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Security;

namespace Umbraco.AI.Tests.Unit.Api.Management.PersonalContext;

// Real entry point: the personal context Management API controllers (T33) over the real
// AIPersonalContextService (T30) and an in-memory IAIPersonalContextRepository fake, signed in as a
// fake backoffice user. AC2, AC7, AC8, AC11-AC14 are screen checks in
// your-ai-user-profile-app.element.test.ts.

public class KeepMyOwnContextsAndResourcesTests
{
    private static readonly Guid AnnaKey = Guid.NewGuid();
    private static readonly Guid SophieKey = Guid.NewGuid();

    // Controllers wired over the real service and an in-memory repository; the signed-in user is switchable.
    private sealed class Api
    {
        private readonly Mock<IBackOfficeSecurityAccessor> _securityAccessor = new();
        private readonly Mock<IAIContextService> _contextService = new();
        private readonly Mock<IAISettingsService> _settingsService = new();
        private readonly UmbracoMapper _mapper = new(
            new MapDefinitionCollection(() => new IMapDefinition[] { new ContextMapDefinition(), new PersonalContextMapDefinition() }),
            Umbraco.AI.Tests.Common.TestCoreScopeProvider.Create(),
            NullLogger<UmbracoMapper>.Instance);
        private readonly GetPersonalContextController _get;
        private readonly UpdatePersonalContextController _put;

        public Api()
        {
            var textType = new Mock<IAIContextResourceType>();
            textType.SetupGet(t => t.Id).Returns("text");
            var resourceTypes = new AIContextResourceTypeCollection(() => [textType.Object]);
            var service = new AIPersonalContextService(
                new InMemoryAIPersonalContextRepository(), _contextService.Object, resourceTypes, _securityAccessor.Object);

            _settingsService.Setup(x => x.GetSettingsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new AISettings());
            _get = new GetPersonalContextController(service, _settingsService.Object, _mapper);
            _put = new UpdatePersonalContextController(service, _settingsService.Object, _mapper);
            SignInAs(AnnaKey);
        }

        public void SignInAs(Guid userKey)
        {
            var user = new Mock<IUser>();
            user.SetupGet(u => u.Key).Returns(userKey);
            var security = new Mock<IBackOfficeSecurity>();
            security.SetupGet(s => s.CurrentUser).Returns(user.Object);
            _securityAccessor.SetupGet(a => a.BackOfficeSecurity).Returns(security.Object);
        }

        public void SetPersonalContextEnabled(bool enabled)
            => _settingsService.Setup(x => x.GetSettingsAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new AISettings { PersonalContextEnabled = enabled });

        public Guid ListableContext()
        {
            var id = Guid.NewGuid();
            _contextService
                .Setup(c => c.GetContextsByIdsAsync(It.Is<IEnumerable<Guid>>(ids => ids.Contains(id)), It.IsAny<CancellationToken>()))
                .ReturnsAsync([new AIContextBuilder().WithId(id).Build()]);
            return id;
        }

        public IActionResult Put(IEnumerable<Guid>? contextIds = null, params ContextResourceModel[] resources)
            => _put.UpdatePersonalContext(
                new UpdatePersonalContextRequestModel { ContextIds = (contextIds ?? []).ToList(), Resources = resources })
                .GetAwaiter().GetResult();

        public PersonalContextResponseModel Get()
            => (PersonalContextResponseModel)((OkObjectResult)_get.GetPersonalContext().GetAwaiter().GetResult()).Value!;
    }

    private static ContextResourceModel Text(string name, string mode = "Always")
        => new() { ResourceTypeId = "text", Name = name, InjectionMode = mode };

    #region Happy path

    public class GivenAUserWhoPicksAContext
    {
        private readonly Api _api = new();
        private readonly Guid _contextId;

        public GivenAUserWhoPicksAContext()
        {
            _contextId = _api.ListableContext();
            _api.Put([_contextId]).ShouldBeOfType<OkObjectResult>();
        }

        // AC1
        [Fact]
        public void Get_ReturnsTheContextId()
            => _api.Get().ContextIds.ShouldContain(_contextId);
    }

    public class GivenAUserWhoAddsAnAlwaysTextResource
    {
        private readonly Api _api = new();

        public GivenAUserWhoAddsAnAlwaysTextResource()
            => _api.Put(null, Text("How I write product pages")).ShouldBeOfType<OkObjectResult>();

        // AC3
        [Fact]
        public void Get_ReturnsItAsAlways()
            => _api.Get().Resources.Single().InjectionMode.ShouldBe("Always");
    }

    public class GivenAUserWhoSavesAResourceWithoutAnId
    {
        private readonly PersonalContextResponseModel _saved;

        public GivenAUserWhoSavesAResourceWithoutAnId()
        {
            var result = (OkObjectResult)new Api().Put(null, Text("Tone notes"));
            _saved = (PersonalContextResponseModel)result.Value!;
        }

        [Fact]
        public void Put_ReturnsTheSavedResourceWithAnId()
            => _saved.Resources.Single().Id.ShouldNotBe(Guid.Empty);
    }

    public class GivenAUserWhoRemovesAResource
    {
        private readonly Api _api = new();

        public GivenAUserWhoRemovesAResource()
        {
            _api.Put(null, Text("Spring catalogue 2027"));
            _api.Put().ShouldBeOfType<OkObjectResult>();
        }

        // AC4
        [Fact]
        public void Get_NoLongerReturnsIt()
            => _api.Get().Resources.ShouldNotContain(r => r.Name == "Spring catalogue 2027");
    }

    public class GivenTwoUsersWithTheirOwnSets
    {
        private readonly Api _api = new();

        public GivenTwoUsersWithTheirOwnSets()
        {
            _api.Put(null, Text("Anna's note"));
            _api.SignInAs(SophieKey);
            _api.Put(null, Text("Sophie's note"));
            _api.SignInAs(AnnaKey);
        }

        // AC5
        [Fact]
        public void Get_ReturnsOnlyTheCallersSet()
            => _api.Get().Resources.Select(r => r.Name).ShouldBe(["Anna's note"]);
    }

    public class GivenAUserWhoNeverSavedOne
    {
        private readonly PersonalContextResponseModel _response = new Api().Get();

        // AC6
        [Fact]
        public void Get_ReturnsEmptyLists()
        {
            _response.ContextIds.ShouldBeEmpty();
            _response.Resources.ShouldBeEmpty();
        }
    }

    public class GivenTheSiteSwitchTurnedOff
    {
        private readonly PersonalContextResponseModel _response;

        public GivenTheSiteSwitchTurnedOff()
        {
            var api = new Api();
            api.Put(null, Text("Anna's note"));
            api.SetPersonalContextEnabled(false);
            _response = api.Get();
        }

        // AC15
        [Fact]
        public void Get_StillReturnsTheResources()
            => _response.Resources.ShouldNotBeEmpty();

        // AC15
        [Fact]
        public void Get_ReportsTheSwitchAsOff()
            => _response.PersonalContextEnabled.ShouldBeFalse();
    }

    public class GivenTheSiteSwitchTurnedOn
    {
        // AC15: guards against a hard-coded false.
        [Fact]
        public void Get_ReportsTheSwitchAsOn()
        {
            var api = new Api();
            api.SetPersonalContextEnabled(true);
            api.Get().PersonalContextEnabled.ShouldBeTrue();
        }
    }

    public class GivenANewInstall
    {
        private readonly IActionResult _result;

        public GivenANewInstall()
        {
            // No settings rows stored: the service hands back a default AISettings.
            var settingsService = new Mock<IAISettingsService>();
            settingsService.Setup(x => x.GetSettingsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new AISettings());
            var mapper = new UmbracoMapper(
                new MapDefinitionCollection(() => new IMapDefinition[] { new SettingsMapDefinition() }),
                Umbraco.AI.Tests.Common.TestCoreScopeProvider.Create(),
                NullLogger<UmbracoMapper>.Instance);

            _result = new GetSettingsController(settingsService.Object, mapper).GetSettings().GetAwaiter().GetResult();
        }

        // AC16
        [Fact]
        public void Settings_HavePersonalContextOn()
            => ((SettingsResponseModel)((OkObjectResult)_result).Value!).PersonalContextEnabled.ShouldBeTrue();
    }

    #endregion

    #region Sad path

    public class GivenAContextTheUserCannotList
    {
        // AC9: the context service lists nothing for this user, so the picked id is not available.
        [Fact]
        public void Put_Returns400()
            => new Api().Put([Guid.NewGuid()]).ShouldBeOfType<BadRequestObjectResult>();
    }

    public class GivenAResourceWithAnUnknownType
    {
        // AC10
        [Fact]
        public void Put_Returns400()
            => new Api().Put(null, new ContextResourceModel { ResourceTypeId = "not-a-type", Name = "x" })
                .ShouldBeOfType<BadRequestObjectResult>();
    }

    #endregion
}
