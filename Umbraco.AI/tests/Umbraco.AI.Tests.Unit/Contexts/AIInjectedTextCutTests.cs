using Umbraco.AI.Core.Contexts;

namespace Umbraco.AI.Tests.Unit.Contexts;

public class AIInjectedTextCutTests
{
    [Fact]
    public void GetCutLength_WithALimitOfZero_DoesNotCut()
        => AIInjectedTextCut.GetCutLength(new string('a', 100), 0).ShouldBeNull();

    [Fact]
    public void GetCutLength_WithTextWithinTheLimit_DoesNotCut()
        => AIInjectedTextCut.GetCutLength("abc", 3).ShouldBeNull();

    [Fact]
    public void GetCutLength_CutsAtTheLastLineBreakWithinTheLimit()
        => AIInjectedTextCut.GetCutLength("aaaa\nbbbb\ncccc", 12).ShouldBe(9);

    [Fact]
    public void GetCutLength_WithNoLineBreak_CutsAtTheLimit()
        => AIInjectedTextCut.GetCutLength(new string('a', 100), 10).ShouldBe(10);

    [Fact]
    public void GetCutLength_WithOnlyALineBreakAtIndexZero_CutsAtTheLimit()
        => AIInjectedTextCut.GetCutLength("\n" + new string('a', 100), 10).ShouldBe(10);
}
