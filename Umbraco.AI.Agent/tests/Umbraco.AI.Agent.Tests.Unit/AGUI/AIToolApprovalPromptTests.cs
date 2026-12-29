using Shouldly;

using Umbraco.AI.Agent.Core.AGUI;
using Umbraco.AI.Core.Tools;

using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.AGUI;

public class AIToolApprovalPromptTests
{
    private static readonly Dictionary<string, object?> Arguments = new() { ["key"] = "home" };

    [Fact]
    public async Task BuildAsync_ToolThatIsGone_UsesTheCallNameAndArguments()
    {
        var prompt = await AIToolApprovalPrompt.BuildAsync(null, "delete_page", Arguments);

        prompt.ShouldBe(new AIToolApprovalPrompt("delete_page", "key: \"home\"", null));
    }

    [Fact]
    public async Task BuildAsync_LookupFails_StillGivesAPrompt()
    {
        var prompt = await AIToolApprovalPrompt.BuildAsync(new FailingTool(), "failing-tool", Arguments);

        prompt.ShouldBe(new AIToolApprovalPrompt("Failing Tool", "key: \"home\"", null));
    }

    [Fact]
    public async Task TryBuildAsync_LookupFails_GivesNoPrompt()
    {
        var (prompt, failure) = await AIToolApprovalPrompt.TryBuildAsync(new FailingTool(), Arguments);

        (prompt, failure).ShouldBe(((AIToolApprovalPrompt?)null, typeof(InvalidOperationException)));
    }

    private sealed record Args(string Key);

    [AITool("failing-tool", "Failing Tool", ScopeId = "Testing")]
    private sealed class FailingTool : AIToolBase<Args>
    {
        public override string Description => "Fails to look anything up.";

        protected override Task<object> ExecuteAsync(Args args, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("Never run.");

        protected override string? ResolveConfirmationPhrase(Args args)
            => throw new InvalidOperationException("Not found.");
    }
}
