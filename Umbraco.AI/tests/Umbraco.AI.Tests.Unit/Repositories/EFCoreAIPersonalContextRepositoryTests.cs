using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Contexts.ResourceTypes;
using Umbraco.AI.Core.EditableModels;
using Umbraco.AI.Core.PersonalContext;
using Umbraco.AI.Core.Security;
using Umbraco.AI.Persistence;
using Umbraco.AI.Persistence.PersonalContext;
using Umbraco.AI.Tests.Common.Fixtures;

namespace Umbraco.AI.Tests.Unit.Repositories;

public class EFCoreAIPersonalContextRepositoryTests : IClassFixture<EFCoreTestFixture>
{
    private readonly EFCoreTestFixture _fixture;

    public EFCoreAIPersonalContextRepositoryTests(EFCoreTestFixture fixture)
    {
        _fixture = fixture;
    }

    // A fresh context per scope, because the test scope disposes the context it is given.
    private EFCoreAIPersonalContextRepository CreateRepository()
    {
        var scopeProvider = new TestEFCoreScopeProvider(() => _fixture.CreateContext());
        var serializer = new AIEditableModelSerializer(new Mock<IAISensitiveFieldProtector>().Object);
        var resourceTypes = new AIContextResourceTypeCollection(() => Array.Empty<IAIContextResourceType>());
        return new EFCoreAIPersonalContextRepository(scopeProvider, new AIPersonalContextFactory(serializer, resourceTypes));
    }

    private static AIPersonalContext NewSet(Guid userKey, params AIContextResource[] resources) => new()
    {
        UserKey = userKey,
        ContextIds = [Guid.NewGuid(), Guid.NewGuid()],
        Resources = resources.Select((r, i) => { r.Id = Guid.NewGuid(); r.SortOrder = i; return r; }).ToList(),
    };

    private static AIContextResource Resource(string name, AIContextResourceInjectionMode mode = AIContextResourceInjectionMode.Always)
        => new() { ResourceTypeId = "text", Name = name, Description = "d", InjectionMode = mode };

    [Fact]
    public async Task GetByUserKeyAsync_WhenNeverSaved_ReturnsNull()
    {

        (await CreateRepository().GetByUserKeyAsync(Guid.NewGuid())).ShouldBeNull();
    }

    [Fact]
    public async Task SaveAsync_ThenGet_RoundTripsContextIdsInOrderAndResources()
    {
        var set = NewSet(Guid.NewGuid(), Resource("Second", AIContextResourceInjectionMode.OnDemand), Resource("Third"));
        var repository = CreateRepository();

        await repository.SaveAsync(set);
        var loaded = await repository.GetByUserKeyAsync(set.UserKey);

        loaded!.ContextIds.ShouldBe(set.ContextIds);
        loaded.Resources.Select(r => r.Name).ShouldBe(["Second", "Third"]);
        loaded.Resources[0].InjectionMode.ShouldBe(AIContextResourceInjectionMode.OnDemand);
    }

    [Fact]
    public async Task SaveAsync_WhenSavedAgain_ReplacesTheWholeSet()
    {
        var userKey = Guid.NewGuid();
        var repository = CreateRepository();
        await repository.SaveAsync(NewSet(userKey, Resource("Old")));

        var replacement = NewSet(userKey, Resource("New"));
        await repository.SaveAsync(replacement);
        var loaded = await repository.GetByUserKeyAsync(userKey);

        loaded!.Resources.Select(r => r.Name).ShouldBe(["New"]);
        loaded.ContextIds.ShouldBe(replacement.ContextIds);
    }

    [Fact]
    public async Task SaveAsync_WhenAResourceKeepsItsId_UpdatesItInPlace()
    {
        var userKey = Guid.NewGuid();
        var repository = CreateRepository();
        var set = NewSet(userKey, Resource("Before"));
        await repository.SaveAsync(set);

        set.Resources[0].Name = "After";
        await repository.SaveAsync(set);
        var loaded = await repository.GetByUserKeyAsync(userKey);

        loaded!.Resources.Single().Name.ShouldBe("After");
    }

    [Fact]
    public async Task ResourceIdsOwnedByOtherUserExistAsync_OnlyCountsOtherUsers()
    {
        var anna = Guid.NewGuid();
        var repository = CreateRepository();
        var set = NewSet(anna, Resource("Anna"));
        await repository.SaveAsync(set);
        var ids = new[] { set.Resources[0].Id };

        (await repository.ResourceIdsOwnedByOtherUserExistAsync(Guid.NewGuid(), ids)).ShouldBeTrue();
        (await repository.ResourceIdsOwnedByOtherUserExistAsync(anna, ids)).ShouldBeFalse();
    }

    [Fact]
    public async Task GetByUserKeyAsync_ReturnsOnlyThatUsersSet()
    {
        var anna = Guid.NewGuid();
        var repository = CreateRepository();
        await repository.SaveAsync(NewSet(anna, Resource("Anna")));
        await repository.SaveAsync(NewSet(Guid.NewGuid(), Resource("Sophie")));

        var loaded = await repository.GetByUserKeyAsync(anna);

        loaded!.Resources.Select(r => r.Name).ShouldBe(["Anna"]);
    }
}
