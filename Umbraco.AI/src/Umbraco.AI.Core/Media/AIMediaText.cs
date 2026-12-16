namespace Umbraco.AI.Core.Media;

/// <summary>
/// The text read from a media item's file, with the facts it was read under.
/// </summary>
public sealed class AIMediaText
{
    /// <summary>Gets or sets the key of the media item.</summary>
    public Guid MediaKey { get; set; }

    /// <summary>Gets or sets the outcome of the read.</summary>
    public AIMediaTextStatus Status { get; set; }

    /// <summary>Gets or sets the text. <c>null</c> unless <see cref="Status"/> is <see cref="AIMediaTextStatus.Extracted"/>.</summary>
    public string? Text { get; set; }

    /// <summary>Gets or sets the number of characters in <see cref="Text"/>.</summary>
    public int CharacterCount { get; set; }

    /// <summary>Gets or sets the MIME type the file was read as.</summary>
    public string? MediaType { get; set; }

    /// <summary>Gets or sets the file name.</summary>
    public string? FileName { get; set; }

    /// <summary>Gets or sets the number of pages, for formats that have pages (for example PDF).</summary>
    public int? PageCount { get; set; }

    /// <summary>Gets or sets the <c>umbracoFile</c> path the text was read from.</summary>
    public string? SourcePath { get; internal set; }

    /// <summary>Gets or sets the <c>umbracoBytes</c> value the text was read from.</summary>
    public long? SourceBytes { get; internal set; }

    /// <summary>Gets or sets the extractor version the text was read with.</summary>
    public int ExtractorVersion { get; internal set; }

    /// <summary>Gets or sets when the text was read (UTC).</summary>
    public DateTime ExtractedUtc { get; internal set; }
}
