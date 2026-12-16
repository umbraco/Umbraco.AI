namespace Umbraco.AI.Core.Media;

/// <summary>
/// Settings for reading the text of media files.
/// </summary>
public class AIMediaTextOptions
{
    /// <summary>
    /// Gets or sets the largest file, in bytes, that is read. Larger files are not read. Default is 50 MB.
    /// </summary>
    public long MaxFileSizeBytes { get; set; } = 52_428_800;

    /// <summary>
    /// Gets or sets the most characters of text that are stored per file. Longer text is cut. Default is 2,000,000.
    /// </summary>
    public int MaxStoredCharacters { get; set; } = 2_000_000;
}
