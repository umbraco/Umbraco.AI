namespace Umbraco.AI.Core.Tests;

/// <summary>
/// Overrides applied to a test run, replacing what the test itself (or a variation) configures.
/// </summary>
/// <remarks>
/// <para>
/// Every property is optional: <c>null</c> means "no override", and a list (including an empty one)
/// replaces the configured value, matching the other <c>*Override</c> options.
/// </para>
/// <para>
/// New overrides are added here as new init-only properties, so adding one never changes a method
/// signature on <see cref="IAITestRunner"/>, <see cref="IAITestService"/> or <see cref="IAITestFeature"/>.
/// </para>
/// </remarks>
public sealed record AITestRunOverrides
{
    /// <summary>
    /// An instance with no overrides.
    /// </summary>
    public static AITestRunOverrides None { get; } = new();

    /// <summary>
    /// The profile to run with instead of the test's profile.
    /// </summary>
    public Guid? ProfileId { get; init; }

    /// <summary>
    /// The contexts to run with instead of the test's contexts.
    /// </summary>
    public IReadOnlyList<Guid>? ContextIds { get; init; }

    /// <summary>
    /// The guardrails to run with instead of the target's guardrails.
    /// </summary>
    public IReadOnlyList<Guid>? GuardrailIds { get; init; }

    /// <summary>
    /// The knowledge sets to run with instead of the test's (or target's) knowledge sets.
    /// </summary>
    public IReadOnlyList<string>? KnowledgeSetIds { get; init; }

    /// <summary>
    /// Builds overrides from the positional parameters of the obsolete overloads.
    /// </summary>
    internal static AITestRunOverrides FromParameters(
        Guid? profileIdOverride,
        IEnumerable<Guid>? contextIdsOverride,
        IEnumerable<Guid>? guardrailIdsOverride)
        => new()
        {
            ProfileId = profileIdOverride,
            ContextIds = contextIdsOverride?.ToList(),
            GuardrailIds = guardrailIdsOverride?.ToList(),
        };
}
