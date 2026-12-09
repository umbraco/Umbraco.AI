using Umbraco.AI.Core.EditableModels;
using Umbraco.AI.Core.Tests;
using Umbraco.AI.Persistence.Tests;

namespace Umbraco.AI.Tests.Unit.Factories;

/// <summary>
/// Knowledge set IDs on tests, variations and runs survive a save and reload, and rows written
/// before the column existed read as "no knowledge sets".
/// </summary>
public class AITestKnowledgeSetIdsFactoryTests
{
    private readonly AITestFactory _factory = new(
        Mock.Of<IAIEditableModelSerializer>(),
        new AITestFeatureCollection(() => []),
        new AITestGraderCollection(() => []));

    [Fact]
    public void Test_RoundTripsTheListInOrder()
    {
        var test = NewTest();
        test.KnowledgeSetIds = ["engage", "commerce"];

        var loaded = _factory.BuildDomain(_factory.BuildEntity(test));

        loaded.KnowledgeSetIds.ShouldBe(["engage", "commerce"]);
    }

    [Fact]
    public void Test_StoresNullWhenEmptyAndReadsNullAsEmpty()
    {
        var entity = _factory.BuildEntity(NewTest());

        entity.KnowledgeSetIds.ShouldBeNull();
        _factory.BuildDomain(entity).KnowledgeSetIds.ShouldBeEmpty();
    }

    [Fact]
    public void Test_UpdateEntity_WritesTheList()
    {
        var entity = _factory.BuildEntity(NewTest());
        var updated = NewTest();
        updated.KnowledgeSetIds = ["engage"];

        _factory.UpdateEntity(entity, updated);

        _factory.BuildDomain(entity).KnowledgeSetIds.ShouldBe(["engage"]);
    }

    [Fact]
    public void Variations_KeepInheritEmptyAndExplicitListsApart()
    {
        var test = NewTest();
        test.Variations =
        [
            new AITestVariation { Id = Guid.NewGuid(), Name = "inherit", KnowledgeSetIds = null },
            new AITestVariation { Id = Guid.NewGuid(), Name = "none", KnowledgeSetIds = [] },
            new AITestVariation { Id = Guid.NewGuid(), Name = "other", KnowledgeSetIds = ["commerce"] },
        ];

        var loaded = _factory.BuildDomain(_factory.BuildEntity(test));

        loaded.Variations[0].KnowledgeSetIds.ShouldBeNull();
        loaded.Variations[1].KnowledgeSetIds.ShouldNotBeNull().ShouldBeEmpty();
        loaded.Variations[2].KnowledgeSetIds.ShouldBe(["commerce"]);
    }

    [Fact]
    public void Variations_FromBeforeTheFeature_Inherit()
    {
        var entity = _factory.BuildEntity(NewTest());
        entity.VariationsJson = $$"""[{"Id":"{{Guid.NewGuid()}}","Name":"legacy","ContextIds":null}]""";

        _factory.BuildDomain(entity).Variations.ShouldHaveSingleItem().KnowledgeSetIds.ShouldBeNull();
    }

    [Fact]
    public void Run_RoundTripsTheList()
    {
        var run = new AITestRun { TestId = Guid.NewGuid(), KnowledgeSetIds = ["engage"] };

        var entity = AITestRunFactory.BuildEntity(run);

        AITestRunFactory.BuildDomain(entity).KnowledgeSetIds.ShouldBe(["engage"]);
    }

    [Fact]
    public void Run_StoresNullWhenEmpty()
    {
        AITestRunFactory.BuildEntity(new AITestRun { TestId = Guid.NewGuid() }).KnowledgeSetIds.ShouldBeNull();
    }

    private static AITest NewTest() => new()
    {
        Id = Guid.NewGuid(),
        Alias = "t",
        Name = "t",
        TestFeatureId = "f",
        TestTargetId = Guid.NewGuid(),
    };
}
