namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// What a save check looks at: the new text, where it's going and what this turn read.
/// </summary>
/// <param name="Text">The text the agent wants to save.</param>
/// <param name="Space">The space the text is going to.</param>
/// <param name="OutsideContent">This turn's outside content.</param>
/// <param name="UserText">What the user typed this turn, so text they wrote themselves isn't called an echo.</param>
public sealed record AIMemorySaveCheckContext(
    string Text,
    AIMemorySpace Space,
    AIMemoryOutsideContent OutsideContent,
    string? UserText = null);
