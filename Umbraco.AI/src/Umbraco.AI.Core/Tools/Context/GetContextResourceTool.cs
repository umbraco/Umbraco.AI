using System.ComponentModel;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Umbraco.AI.Core.Contexts;
using Umbraco.AI.Core.Tools.Scopes;
using Umbraco.Cms.Core.DependencyInjection;

namespace Umbraco.AI.Core.Tools.Context;

/// <summary>
/// Arguments for the GetContextResource tool.
/// </summary>
/// <param name="ResourceId">The ID of the resource to retrieve.</param>
/// <param name="Offset">The character position to start reading from. Defaults to the start.</param>
/// <param name="MaxCharacters">The most characters to return in this page.</param>
[method: System.Text.Json.Serialization.JsonConstructor]
public record GetContextResourceArgs(
    [property: Description("The ID of the context resource to retrieve. Use list_context_resources to see available resources.")]
    Guid ResourceId,

    [property: Description("Optional. The character position to start reading from, for reading a long resource in pages. Use the NextOffset from the previous page. Defaults to 0.")]
    int? Offset,

    [property: Description("Optional. The most characters to return in this page. Long resources are returned one page at a time; a default page size applies and larger requests are capped.")]
    int? MaxCharacters)
{
    /// <summary>
    /// Initializes a new instance of <see cref="GetContextResourceArgs"/> that reads the first page.
    /// </summary>
    /// <param name="resourceId">The ID of the resource to retrieve.</param>
    public GetContextResourceArgs(Guid resourceId)
        : this(resourceId, null, null)
    {
    }

    /// <summary>
    /// Deconstructs the resource ID, as the earlier single-parameter record did.
    /// </summary>
    /// <param name="ResourceId">The ID of the resource to retrieve.</param>
    [Obsolete("Will be removed in v21.")]
    public void Deconstruct(out Guid ResourceId) => ResourceId = this.ResourceId;
}

/// <summary>
/// Tool that retrieves a specific on-demand context resource, or the rest of an Always resource that was cut.
/// </summary>
/// <remarks>
/// This tool is dynamically injected when OnDemand resources are available.
/// Use list_context_resources first to see what's available.
/// </remarks>
[AITool("get_context_resource", "Get Context Resource", ScopeId = NavigationScope.ScopeId)]
public class GetContextResourceTool : AIToolBase<GetContextResourceArgs>, IAISystemTool
{
    private readonly IAIContextAccessor _contextAccessor;
    private readonly IAIContextProcessor _processor;
    private readonly AIContextOptions _options;

    /// <summary>
    /// Initializes a new instance of <see cref="GetContextResourceTool"/>.
    /// </summary>
    /// <param name="contextAccessor">The context accessor.</param>
    /// <param name="processor">The context processor.</param>
    /// <param name="options">The context options.</param>
    [ActivatorUtilitiesConstructor]
    public GetContextResourceTool(
        IAIContextAccessor contextAccessor,
        IAIContextProcessor processor,
        IOptions<AIContextOptions> options)
    {
        _contextAccessor = contextAccessor;
        _processor = processor;
        _options = options.Value;
    }

    /// <summary>
    /// Initializes a new instance of <see cref="GetContextResourceTool"/>.
    /// </summary>
    /// <param name="contextAccessor">The context accessor.</param>
    /// <param name="processor">The context processor.</param>
    [Obsolete("Use the constructor that accepts IOptions<AIContextOptions>. Will be removed in v21.")]
    public GetContextResourceTool(
        IAIContextAccessor contextAccessor,
        IAIContextProcessor processor)
        : this(contextAccessor, processor, StaticServiceProvider.Instance.GetRequiredService<IOptions<AIContextOptions>>())
    {
    }

    /// <inheritdoc />
    public override string Description =>
        "Retrieves the content of a specific context resource by ID. " +
        "Use list_context_resources first to discover available resources. " +
        "Long resources are returned one page at a time: when NextOffset is set, call again with that value as Offset to read on. " +
        "Also use this to read the rest of a resource whose text was cut short in the context. " +
        "The first read of a long resource also returns Sections, a contents list of its headings: " +
        "to read one part, call again with that section's Offset instead of reading from the start.";

    /// <inheritdoc />
    protected override async Task<object> ExecuteAsync(GetContextResourceArgs args, CancellationToken cancellationToken = default)
    {
        var context = _contextAccessor.Context;
        if (context is null || (context.OnDemandResources.Count == 0 && context.InjectedResources.Count == 0))
        {
            return new GetContextResourceResult(
                false,
                null,
                "No context is available.");
        }

        // On-Demand resources, plus Always resources that were cut to fit the system prompt.
        var resource = context.OnDemandResources.FirstOrDefault(r => r.Id == args.ResourceId)
            ?? context.InjectedResources.FirstOrDefault(r => r.Id == args.ResourceId && context.IsCut(r.Id));
        if (resource is null)
        {
            return new GetContextResourceResult(
                false,
                null,
                $"Resource with ID '{args.ResourceId}' not found. Use list_context_resources to see available resources.");
        }

        var text = await _processor.ProcessResourceForLlmAsync(resource, cancellationToken);

        var offset = Math.Max(args.Offset ?? 0, 0);
        if (offset > 0 && offset >= text.Length)
        {
            return new GetContextResourceResult(
                false,
                null,
                $"Offset {offset} is past the end of the resource, which has {text.Length} characters.");
        }

        var defaultPage = _options.FetchPageCharacters > 0 ? _options.FetchPageCharacters : AIContextOptions.DefaultFetchPageCharacters;
        var maxPage = _options.FetchPageMaxCharacters > 0 ? _options.FetchPageMaxCharacters : AIContextOptions.DefaultFetchPageMaxCharacters;
        var pageLength = args.MaxCharacters is > 0 ? Math.Min(args.MaxCharacters.Value, maxPage) : Math.Min(defaultPage, maxPage);

        var windowEnd = (long)offset + pageLength;
        int end;
        int? nextOffset;
        if (windowEnd >= text.Length)
        {
            end = text.Length;
            nextOffset = null;
        }
        else
        {
            // End at the last line break in the window so a line isn't split; with none, end at the window.
            var lineBreak = text.LastIndexOf('\n', (int)windowEnd - 1, pageLength);
            end = lineBreak > offset ? lineBreak : (int)windowEnd;
            nextOffset = end;
        }

        // A contents list only helps on the first read of a resource that doesn't fit in one page.
        IReadOnlyList<ContextResourceSection>? sections = null;
        if (offset == 0 && nextOffset is not null)
        {
            var maxEntries = _options.MaxSectionEntries > 0 ? _options.MaxSectionEntries : AIContextOptions.DefaultMaxSectionEntries;
            var found = AIContextSectionScanner.Scan(text, maxEntries);
            if (found.Count > 0)
            {
                sections = found;
            }
        }

        return new GetContextResourceResult(
            true,
            new ContextResourceContent(
                resource.Id,
                resource.Name,
                resource.Description,
                resource.ResourceTypeId,
                resource.ContextName,
                text[offset..end])
            {
                TotalCharacters = text.Length,
                Offset = offset,
                NextOffset = nextOffset,
                Sections = sections,
            },
            null);
    }
}

/// <summary>
/// Result of the get context resource tool.
/// </summary>
/// <param name="Success">Whether the resource was found.</param>
/// <param name="Resource">The resource content, if found.</param>
/// <param name="Error">Error message if not found.</param>
public record GetContextResourceResult(
    bool Success,
    ContextResourceContent? Resource,
    string? Error);

/// <summary>
/// Full content of a context resource.
/// </summary>
/// <param name="Id">The resource ID.</param>
/// <param name="Name">The resource name.</param>
/// <param name="Description">The resource description.</param>
/// <param name="ResourceType">The resource type identifier.</param>
/// <param name="ContextName">The name of the parent context.</param>
/// <param name="Content">The formatted resource content (one page of it, for a long resource).</param>
public record ContextResourceContent(
    Guid Id,
    string Name,
    string? Description,
    string ResourceType,
    string ContextName,
    string Content)
{
    /// <summary>
    /// Gets the total number of characters in the whole resource.
    /// </summary>
    public int TotalCharacters { get; init; }

    /// <summary>
    /// Gets the character position this page starts at.
    /// </summary>
    public int Offset { get; init; }

    /// <summary>
    /// Gets the offset to pass to read the next page, or null when this page reaches the end.
    /// </summary>
    public int? NextOffset { get; init; }

    /// <summary>
    /// Gets the headings of a long resource, each with the offset to read from, on the first read only.
    /// Null when there is an offset, the resource fits in one page, or it has no headings.
    /// </summary>
    public IReadOnlyList<ContextResourceSection>? Sections { get; init; }
}

/// <summary>
/// One heading in a long resource's text.
/// </summary>
/// <param name="Title">The heading text.</param>
/// <param name="Level">The heading level, 1 to 6.</param>
/// <param name="Offset">The character position where the heading line starts.</param>
public record ContextResourceSection(string Title, int Level, int Offset);
