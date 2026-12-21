namespace Umbraco.AI.Persistence.MediaText;

/// <summary>
/// EF Core entity for the text read from a media item's file. One row per media item.
/// </summary>
internal class AIMediaTextEntity
{
    /// <summary>
    /// The key of the media item. Primary key. Not a foreign key, so the table never blocks a media delete.
    /// </summary>
    public Guid MediaKey { get; set; }

    /// <summary>
    /// The <c>umbracoFile</c> value the text was read from.
    /// </summary>
    public string SourcePath { get; set; } = string.Empty;

    /// <summary>
    /// The <c>umbracoBytes</c> value the text was read from.
    /// </summary>
    public long? SourceBytes { get; set; }

    /// <summary>
    /// The MIME type the file was read as.
    /// </summary>
    public string MediaType { get; set; } = string.Empty;

    /// <summary>
    /// The outcome of the read (an <c>AIMediaTextStatus</c> value).
    /// </summary>
    public int Status { get; set; }

    /// <summary>
    /// The text. Null unless the read extracted text.
    /// </summary>
    public string? Text { get; set; }

    /// <summary>
    /// The number of characters in <see cref="Text"/>.
    /// </summary>
    public int CharacterCount { get; set; }

    /// <summary>
    /// The number of pages, for formats that have pages.
    /// </summary>
    public int? PageCount { get; set; }

    /// <summary>
    /// The extractor version the text was read with.
    /// </summary>
    public int ExtractorVersion { get; set; }

    /// <summary>
    /// When the text was read (UTC).
    /// </summary>
    public DateTime ExtractedUtc { get; set; }
}
