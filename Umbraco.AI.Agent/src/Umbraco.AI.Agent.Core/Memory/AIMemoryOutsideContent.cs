namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// Everything in this turn the user didn't type: tool results, the open page or element,
/// resources and attachments. Only this turn counts, from the user's latest message on.
/// </summary>
/// <param name="Texts">The text of each piece of outside content.</param>
public sealed record AIMemoryOutsideContent(IReadOnlyList<string> Texts)
{
    /// <summary>
    /// No outside content.
    /// </summary>
    public static AIMemoryOutsideContent None { get; } = new(Array.Empty<string>());

    /// <summary>
    /// Whether this turn has any outside content.
    /// </summary>
    public bool HasContent => Texts.Any(t => !string.IsNullOrWhiteSpace(t));
}
