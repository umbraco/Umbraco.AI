using Umbraco.AI.Core.Media;

namespace Umbraco.AI.Core.Contexts.ResourceTypes.BuiltIn;

/// <summary>
/// Resolved data for the live Media resource type — a permission-checked snapshot of a published media
/// item, taken at resolve time and serialized with the same formatter the content tools use (name,
/// file URL, and formatted property values).
/// </summary>
public sealed class MediaResourceData
{
    /// <summary>The media item's name (used as the section heading).</summary>
    public string? Name { get; set; }

    /// <summary>The item serialized as JSON (name, url, and formatted property values).</summary>
    public string? Json { get; set; }

    /// <summary>The text of the media item's file. <c>null</c> unless the file was read and holds text.</summary>
    public string? FileText { get; set; }

    /// <summary>The outcome of reading the media item's file, or <c>null</c> when it was not read.</summary>
    public AIMediaTextStatus? FileStatus { get; set; }

    /// <summary>The name of the media item's file, when it was read.</summary>
    public string? FileName { get; set; }

    /// <summary>The number of pages in the media item's file, for formats that have pages.</summary>
    public int? FilePageCount { get; set; }
}
