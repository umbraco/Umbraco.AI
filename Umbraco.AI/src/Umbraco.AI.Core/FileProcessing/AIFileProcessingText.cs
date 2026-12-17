namespace Umbraco.AI.Core.FileProcessing;

/// <summary>
/// Shared shaping of extracted file text for a chat attachment.
/// </summary>
internal static class AIFileProcessingText
{
    /// <summary>
    /// Cuts the text at <see cref="AIFileProcessingConstants.MaxExtractedCharacters"/> and appends
    /// <see cref="AIFileProcessingConstants.TruncationNote"/> when it was longer.
    /// </summary>
    public static string TruncateForChat(string text)
        => text.Length > AIFileProcessingConstants.MaxExtractedCharacters
            ? text[..AIFileProcessingConstants.MaxExtractedCharacters] + AIFileProcessingConstants.TruncationNote
            : text;
}
