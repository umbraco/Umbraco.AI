using Umbraco.AI.Core.Tools;

namespace Umbraco.AI.Tests.Unit.Tools;

/// <summary>A failed approval lookup answers null as before, and tells whoever is watching.</summary>
public class AIToolLookupWatchTests
{
    private readonly IAITool _tool = new LookupTool();

    [Theory]
    [InlineData("""{ "name": "throw" }""", typeof(InvalidOperationException))]
    [InlineData("""{ "name": 5 }""", typeof(System.Text.Json.JsonException))]
    public async Task ResolveConfirmationPhraseAsync_LookupFails_IsReportedAndStillNull(string json, Type failure)
    {
        using var watch = AIToolLookupWatch.Start();

        var phrase = await _tool.ResolveConfirmationPhraseAsync(Args(json));

        (phrase, watch.Failure).ShouldBe(((string?)null, failure));
    }

    [Theory]
    [InlineData("""{ "name": "throw" }""", typeof(InvalidOperationException))]
    [InlineData("""{ "name": 5 }""", typeof(System.Text.Json.JsonException))]
    public async Task DescribeInvocationAsync_LookupFails_IsReportedAndStillNull(string json, Type failure)
    {
        using var watch = AIToolLookupWatch.Start();

        var description = await _tool.DescribeInvocationAsync(Args(json));

        (description, watch.Failure).ShouldBe(((string?)null, failure));
    }

    [Fact]
    public async Task ResolveConfirmationPhraseAsync_NoPhraseNeeded_IsNotAFailure()
    {
        using var watch = AIToolLookupWatch.Start();

        await _tool.ResolveConfirmationPhraseAsync(Args("""{ "name": "none" }"""));

        watch.Failure.ShouldBeNull();
    }

    private static object Args(string json) => System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(json);

    private record LookupArgs(string Name);

    [AITool("lookup-watch-tool", "Lookup Tool", ScopeId = "Testing")]
    private class LookupTool : AIToolBase<LookupArgs>
    {
        public override string Description => "Looks something up.";

        protected override Task<object> ExecuteAsync(LookupArgs args, CancellationToken cancellationToken = default)
            => Task.FromResult<object>(args.Name);

        protected override string? DescribeInvocation(LookupArgs args)
            => args.Name == "throw" ? throw new InvalidOperationException() : null;

        protected override string? ResolveConfirmationPhrase(LookupArgs args)
            => args.Name == "throw" ? throw new InvalidOperationException() : null;
    }
}
