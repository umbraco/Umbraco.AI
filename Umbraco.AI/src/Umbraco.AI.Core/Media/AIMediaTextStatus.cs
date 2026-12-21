namespace Umbraco.AI.Core.Media;

/// <summary>
/// The outcome of reading the text of a media item's file.
/// </summary>
public enum AIMediaTextStatus
{
    /// <summary>Text was read from the file.</summary>
    Extracted = 0,

    /// <summary>The file was read but holds no text (for example a scanned PDF).</summary>
    Empty = 1,

    /// <summary>The file type has no text reader, or the media item has no readable file. Never stored.</summary>
    Unsupported = 2,

    /// <summary>The file is over the size limit and was not read.</summary>
    TooLarge = 3,

    /// <summary>The file could not be read (for example it is damaged or password protected).</summary>
    Failed = 4,
}
