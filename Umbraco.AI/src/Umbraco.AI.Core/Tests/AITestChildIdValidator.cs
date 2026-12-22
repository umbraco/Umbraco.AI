namespace Umbraco.AI.Core.Tests;

/// <summary>
/// The kind of test child an ID belongs to.
/// </summary>
internal enum AITestChildKind
{
    Grader,
    Variation,
}

/// <summary>
/// The first grader or variation ID that more than one child of a test uses.
/// </summary>
/// <param name="Kind">Whether the ID is shared by graders or by variations.</param>
/// <param name="Id">The ID that is used more than once.</param>
internal sealed record AITestDuplicateChildId(AITestChildKind Kind, Guid Id)
{
    public string Message => Kind switch
    {
        AITestChildKind.Grader => $"Grader ID '{Id}' is used by more than one grader.",
        _ => $"Variation ID '{Id}' is used by more than one variation.",
    };
}

// Runs and comparisons match graders and variations by ID, so two sharing an ID mix their results
internal static class AITestChildIdValidator
{
    /// <summary>
    /// Finds the first grader or variation ID used more than once. Empty IDs are ignored, as they are filled in on save.
    /// </summary>
    /// <returns>The duplicate, or <c>null</c> when every ID is unique.</returns>
    public static AITestDuplicateChildId? FindDuplicate(AITest test)
    {
        var graderId = FirstDuplicate(test.Graders.Select(g => g.Id));
        if (graderId is not null)
        {
            return new AITestDuplicateChildId(AITestChildKind.Grader, graderId.Value);
        }

        var variationId = FirstDuplicate(test.Variations.Select(v => v.Id));
        return variationId is null
            ? null
            : new AITestDuplicateChildId(AITestChildKind.Variation, variationId.Value);
    }

    private static Guid? FirstDuplicate(IEnumerable<Guid> ids)
    {
        var seen = new HashSet<Guid>();
        foreach (var id in ids)
        {
            if (id != Guid.Empty && !seen.Add(id))
            {
                return id;
            }
        }

        return null;
    }
}
