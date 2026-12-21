using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.PersonalContext;
using Umbraco.AI.Tests.Common.Builders;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace Umbraco.AI.Tests.Unit.Services;

// MEM-18: Keep my own contexts and resources (AC1, AC3-AC6, AC9, AC10) at the service level.
public class AIPersonalContextServiceTests
{
    private static readonly Guid AnnaKey = Guid.NewGuid();
    private static readonly Guid SophieKey = Guid.NewGuid();

    private readonly InMemoryAIPersonalContextRepository _repository = new();
    private readonly Mock<IAIContextService> _contextService = new();
    private readonly Mock<IBackOfficeSecurityAccessor> _securityAccessor = new();
    private readonly AIPersonalContextService _service;

    public AIPersonalContextServiceTests()
    {
        var textType = new Mock<IAIContextResourceType>();
        textType.SetupGet(t => t.Id).Returns("text");
        var resourceTypes = new AIContextResourceTypeCollection(() => [textType.Object]);

        _service = new AIPersonalContextService(_repository, _contextService.Object, resourceTypes, _securityAccessor.Object);
        SignInAs(AnnaKey);
    }

    private void SignInAs(Guid? userKey)
    {
        var security = new Mock<IBackOfficeSecurity>();
        if (userKey is null)
        {
            security.SetupGet(s => s.CurrentUser).Returns((IUser?)null);
        }
        else
        {
            var user = new Mock<IUser>();
            user.SetupGet(u => u.Key).Returns(userKey.Value);
            security.SetupGet(s => s.CurrentUser).Returns(user.Object);
        }

        _securityAccessor.SetupGet(a => a.BackOfficeSecurity).Returns(security.Object);
    }

    private Guid ListableContext()
    {
        var id = Guid.NewGuid();
        _contextService
            .Setup(c => c.GetContextsByIdsAsync(It.Is<IEnumerable<Guid>>(ids => ids.Contains(id)), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new AIContextBuilder().WithId(id).Build()]);
        return id;
    }

    private static AIContextResource TextResource(string name, AIContextResourceInjectionMode mode = AIContextResourceInjectionMode.Always)
        => new() { ResourceTypeId = "text", Name = name, InjectionMode = mode };

    // AC1
    [Fact]
    public async Task Save_WithAListableContext_GetReturnsItsId()
    {
        var contextId = ListableContext();

        var saved = await _service.SavePersonalContextAsync([contextId], []);
        var loaded = await _service.GetPersonalContextAsync();

        saved.Success.ShouldBeTrue();
        loaded!.ContextIds.ShouldContain(contextId);
    }

    // AC3
    [Fact]
    public async Task Save_WithAnAlwaysResource_GetReturnsItAsAlways()
    {
        await _service.SavePersonalContextAsync([], [TextResource("How I write product pages")]);

        var loaded = await _service.GetPersonalContextAsync();

        loaded!.Resources.Single().InjectionMode.ShouldBe(AIContextResourceInjectionMode.Always);
    }

    // AC4
    [Fact]
    public async Task Save_WithoutAResource_GetNoLongerReturnsIt()
    {
        await _service.SavePersonalContextAsync([], [TextResource("Spring catalogue 2027")]);

        await _service.SavePersonalContextAsync([], []);
        var loaded = await _service.GetPersonalContextAsync();

        loaded!.Resources.ShouldBeEmpty();
    }

    // AC5
    [Fact]
    public async Task Get_ReturnsOnlyTheSignedInUsersSet()
    {
        await _service.SavePersonalContextAsync([], [TextResource("Anna's note")]);
        SignInAs(SophieKey);
        await _service.SavePersonalContextAsync([], [TextResource("Sophie's note")]);

        SignInAs(AnnaKey);
        var loaded = await _service.GetPersonalContextAsync();

        loaded!.Resources.Select(r => r.Name).ShouldBe(["Anna's note"]);
    }

    // AC6
    [Fact]
    public async Task Get_WhenNothingSaved_ReturnsEmptyLists()
    {
        var loaded = await _service.GetPersonalContextAsync();

        loaded!.ContextIds.ShouldBeEmpty();
        loaded.Resources.ShouldBeEmpty();
    }

    // AC9
    [Fact]
    public async Task Save_WithAContextTheUserCannotList_IsRefused()
    {
        var restrictedId = Guid.NewGuid();
        _contextService
            .Setup(c => c.GetContextsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var result = await _service.SavePersonalContextAsync([restrictedId], []);

        result.Status.ShouldBe(AIPersonalContextOperationStatus.ContextNotAvailable);
    }

    [Fact]
    public async Task Save_WhenRefused_StoresNothing()
    {
        _contextService
            .Setup(c => c.GetContextsByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        await _service.SavePersonalContextAsync([Guid.NewGuid()], [TextResource("Note")]);

        (await _repository.GetByUserKeyAsync(AnnaKey)).ShouldBeNull();
    }

    // AC10
    [Fact]
    public async Task Save_WithAnUnknownResourceType_IsRefused()
    {
        var resource = new AIContextResource { ResourceTypeId = "not-a-type", Name = "Note" };

        var result = await _service.SavePersonalContextAsync([], [resource]);

        result.Status.ShouldBe(AIPersonalContextOperationStatus.UnknownResourceType);
    }

    [Fact]
    public async Task Save_WhenNoUserIsSignedIn_IsRefused()
    {
        SignInAs(null);

        var result = await _service.SavePersonalContextAsync([], []);

        result.Status.ShouldBe(AIPersonalContextOperationStatus.NotSignedIn);
    }

    [Fact]
    public async Task Save_WithTheSameResourceIdTwice_IsRefused()
    {
        var id = Guid.NewGuid();
        var a = TextResource("A");
        var b = TextResource("B");
        a.Id = id;
        b.Id = id;

        var result = await _service.SavePersonalContextAsync([], [a, b]);

        result.Status.ShouldBe(AIPersonalContextOperationStatus.DuplicateResourceId);
    }

    [Fact]
    public async Task Save_WithAResourceIdUsedByASiteContextResource_IsRefused()
    {
        var siteResource = new AIContextResourceBuilder().WithName("Tone rules").AsText("Be warm.").Build();
        _contextService.Setup(c => c.GetContextsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([new AIContextBuilder().AddResource(siteResource).Build()]);
        var mine = TextResource("Tone rules, my way");
        mine.Id = siteResource.Id;

        var result = await _service.SavePersonalContextAsync([], [mine]);

        result.Status.ShouldBe(AIPersonalContextOperationStatus.ResourceIdUsedByContext);
    }

    [Fact]
    public async Task Save_WithAResourceIdUsedByASiteContextResource_KeepsWhatWasSaved()
    {
        var kept = TextResource("Kept");
        await _service.SavePersonalContextAsync([], [kept]);
        var siteResource = new AIContextResourceBuilder().WithName("Tone rules").AsText("Be warm.").Build();
        _contextService.Setup(c => c.GetContextsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([new AIContextBuilder().AddResource(siteResource).Build()]);
        var mine = TextResource("Tone rules, my way");
        mine.Id = siteResource.Id;

        await _service.SavePersonalContextAsync([], [mine]);
        var loaded = await _service.GetPersonalContextAsync();

        loaded!.Resources.Single().Name.ShouldBe("Kept");
    }

    [Fact]
    public async Task Save_WithAResourceIdOwnedByAnotherUser_IsRefused()
    {
        var shared = TextResource("Sophie's");
        shared.Id = Guid.NewGuid();
        SignInAs(SophieKey);
        await _service.SavePersonalContextAsync([], [shared]);

        SignInAs(AnnaKey);
        var stolen = TextResource("Anna's");
        stolen.Id = shared.Id;
        var result = await _service.SavePersonalContextAsync([], [stolen]);

        result.Status.ShouldBe(AIPersonalContextOperationStatus.DuplicateResourceId);
    }

    [Fact]
    public async Task Save_GivesNewResourcesAnId()
    {
        await _service.SavePersonalContextAsync([], [TextResource("Note")]);

        (await _service.GetPersonalContextAsync())!.Resources.Single().Id.ShouldNotBe(Guid.Empty);
    }
}
