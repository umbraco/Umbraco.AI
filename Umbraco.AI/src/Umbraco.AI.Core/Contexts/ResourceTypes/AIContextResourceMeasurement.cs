namespace Umbraco.AI.Core.Contexts.ResourceTypes;

/// <summary>
/// How much text a resource gives the AI, and whether it could be read.
/// </summary>
public sealed class AIContextResourceMeasurement
{
    /// <summary>Gets or sets the number of characters in the formatted resource. <c>null</c> when it could not be measured.</summary>
    public int? Characters { get; set; }

    /// <summary>Gets or sets the number of words (runs of non-space characters) in the formatted resource. <c>null</c> when it could not be measured.</summary>
    public int? Words { get; set; }

    /// <summary>Gets or sets the outcome of the measurement.</summary>
    public AIContextResourceMeasurementStatus Status { get; set; }

    /// <summary>Gets or sets a short sentence describing where the text came from, for display.</summary>
    public string? Detail { get; set; }

    /// <summary>
    /// Counts the characters and words in already formatted text.
    /// </summary>
    /// <param name="formatted">The text the AI would get.</param>
    /// <param name="status">The status to report.</param>
    /// <param name="detail">An optional detail line.</param>
    public static AIContextResourceMeasurement FromText(
        string formatted,
        AIContextResourceMeasurementStatus status = AIContextResourceMeasurementStatus.Ok,
        string? detail = null)
        => new()
        {
            Characters = formatted.Length,
            Words = CountWords(formatted),
            Status = status,
            Detail = detail,
        };

    /// <summary>A measurement for a resource that could not be read, with no counts.</summary>
    /// <param name="status">The status to report.</param>
    /// <param name="detail">An optional detail line.</param>
    public static AIContextResourceMeasurement WithoutCounts(AIContextResourceMeasurementStatus status, string? detail = null)
        => new() { Status = status, Detail = detail };

    /// <summary>Resolves a resource, formats it and counts the result: the default measurement.</summary>
    internal static async Task<AIContextResourceMeasurement> MeasureAsync(
        IAIContextResourceType resourceType,
        object? settings,
        CancellationToken cancellationToken)
    {
        var data = await resourceType.ResolveDataAsync(settings, cancellationToken);
        if (data is null)
        {
            return WithoutCounts(AIContextResourceMeasurementStatus.Unavailable);
        }

        var formatted = resourceType.FormatDataForLlm(data);
        return FromText(
            formatted,
            string.IsNullOrWhiteSpace(formatted)
                ? AIContextResourceMeasurementStatus.Empty
                : AIContextResourceMeasurementStatus.Ok);
    }

    private static int CountWords(string text)
    {
        var words = 0;
        var inWord = false;
        foreach (var c in text)
        {
            if (char.IsWhiteSpace(c))
            {
                inWord = false;
            }
            else if (!inWord)
            {
                inWord = true;
                words++;
            }
        }

        return words;
    }
}

/// <summary>
/// The outcome of measuring a resource.
/// </summary>
public enum AIContextResourceMeasurementStatus
{
    /// <summary>The resource was read and holds text.</summary>
    Ok = 0,

    /// <summary>The resource was read but holds no text.</summary>
    Empty = 1,

    /// <summary>The resource's source has no text reader.</summary>
    Unsupported = 2,

    /// <summary>The resource could not be resolved, for example nothing is picked or the user may not read it.</summary>
    Unavailable = 3,

    /// <summary>The resource's source is over the size limit and was not read.</summary>
    TooLarge = 4,

    /// <summary>The resource's source could not be read.</summary>
    Failed = 5,
}
