namespace Umbraco.AI.Core.Contexts;

/// <summary>
/// Settings for how much of a context resource is sent to the model.
/// </summary>
public class AIContextOptions
{
    internal const int DefaultFetchPageCharacters = 20_000;

    internal const int DefaultFetchPageMaxCharacters = 50_000;

    internal const int DefaultMaxSectionEntries = 100;

    /// <summary>
    /// Gets or sets the most characters of one resource that are put in the system prompt. Longer
    /// resources are cut, and the model is told how to read on. Default is 20,000.
    /// </summary>
    public int InjectedResourceMaxCharacters { get; set; } = 20_000;

    /// <summary>
    /// Gets or sets how many characters one page of a resource holds when it is read in pages. Default is 20,000.
    /// </summary>
    public int FetchPageCharacters { get; set; } = DefaultFetchPageCharacters;

    /// <summary>
    /// Gets or sets the most characters one page of a resource can hold, however many are asked for. Default is 50,000.
    /// </summary>
    public int FetchPageMaxCharacters { get; set; } = DefaultFetchPageMaxCharacters;

    /// <summary>
    /// Gets or sets the most contents entries (<c>sections</c>) listed on the first read of a long resource.
    /// Over it, the deepest heading levels are dropped first. Default is 100.
    /// </summary>
    public int MaxSectionEntries { get; set; } = DefaultMaxSectionEntries;
}
