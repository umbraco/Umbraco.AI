using Shouldly;

using Umbraco.AI.Core.Versioning;

using Xunit;

namespace Umbraco.AI.Tests.Unit.Utilities;

public class AIJsonComparerTests
{
    [Fact]
    public void CompareObjects_WithChangedListOfIds_ReportsTheIds()
    {
        var changes = new List<AIValueChange>();

        AIJsonComparer.CompareObjects(new { Ids = new[] { "a" } }, new { Ids = new[] { "a", "b" } }, "Settings", changes);

        var change = changes.ShouldHaveSingleItem();
        change.Path.ShouldBe("Settings.ids");
        change.OldValue.ShouldBe("a");
        change.NewValue.ShouldBe("a, b");
    }

    [Fact]
    public void CompareObjects_WithChangedListOfObjects_ReportsTheItemCount()
    {
        var changes = new List<AIValueChange>();

        AIJsonComparer.CompareObjects(
            new { Items = new[] { new { Name = "a" } } },
            new { Items = new[] { new { Name = "a" }, new { Name = "b" } } },
            "Settings",
            changes);

        var change = changes.ShouldHaveSingleItem();
        change.OldValue.ShouldBe("[1 items]");
        change.NewValue.ShouldBe("[2 items]");
    }

    [Fact]
    public void CompareObjects_WithChangedSensitiveList_MasksTheValues()
    {
        var changes = new List<AIValueChange>();

        AIJsonComparer.CompareObjects(
            new { Keys = new[] { "secret-1" } },
            new { Keys = new[] { "secret-2" } },
            "Settings",
            changes,
            path => path == "Settings.keys");

        var change = changes.ShouldHaveSingleItem();
        change.OldValue.ShouldBe("********");
        change.NewValue.ShouldBe("********");
    }
}
