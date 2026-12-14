namespace Umbraco.AI.Web.Api.Management.Test.Models;

/// <summary>
/// Request model for running a test.
/// </summary>
public class RunTestRequestModel
{
    /// <summary>
    /// Optional profile ID to override for this test run.
    /// Allows cross-model comparison.
    /// </summary>
    public Guid? ProfileIdOverride { get; set; }

    /// <summary>
    /// Optional context IDs to override for this test run.
    /// Allows cross-context comparison.
    /// </summary>
    public IEnumerable<Guid>? ContextIdsOverride { get; set; }

    /// <summary>
    /// Optional guardrail IDs to override for this test run.
    /// Allows testing specific guardrail configurations.
    /// </summary>
    public IEnumerable<Guid>? GuardrailIdsOverride { get; set; }

    /// <summary>
    /// Optional knowledge set IDs to override for this test run.
    /// Allows comparing answers with and without specific knowledge.
    /// </summary>
    public IEnumerable<string>? KnowledgeSetIdsOverride { get; set; }
}
