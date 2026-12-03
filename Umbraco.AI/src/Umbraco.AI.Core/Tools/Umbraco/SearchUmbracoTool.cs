using System.ComponentModel;
using Examine;
using Examine.Search;

using Microsoft.Extensions.DependencyInjection;
using Umbraco.AI.Core.Tools.Scopes;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Entities;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Web;
using Umbraco.Extensions;

namespace Umbraco.AI.Core.Tools.Umbraco;

/// <summary>
/// Arguments for the SearchUmbraco tool.
/// </summary>
/// <param name="Query">The search query.</param>
/// <param name="Type">Filter by type: 'content', 'media', or 'all'.</param>
/// <param name="Tags">Filter by tags (exact match). Results must have at least one of the specified tags.</param>
/// <param name="MaxResults">Maximum number of results to return.</param>
public record SearchUmbracoArgs(
    [property: Description("Search query to find content and media. Use specific keywords or phrases for best results. Title matches are prioritized.")]
    string Query,

    [property: Description("Filter by type: 'content', 'media', or 'all' (default)")]
    string? Type = "all",

    [property: Description("Filter by tags (exact match). Results must have at least one of the specified tags.")]
    string[]? Tags = null,

    [property: Description("Maximum number of results to return (default 10, max 50)")]
    int? MaxResults = 10)
{
    /// <summary>
    /// Optional culture code (e.g. 'da-DK'). Names and URLs are returned in it. Omit to use the current culture; a page with no name in that culture shows its default-language name.
    /// </summary>
    [Description("Optional culture code (e.g. 'da-DK') to return names and URLs in. Omit to use the current culture. A page with no name in that culture shows its default-language name.")]
    public string? Culture { get; init; }
}

/// <summary>
/// Tool that searches Umbraco content and media using Examine.
/// </summary>
[AITool("search_umbraco", "Search Umbraco", ScopeId = SearchScope.ScopeId)]
public class SearchUmbracoTool : AIToolBase<SearchUmbracoArgs>
{
    // The backoffice's own index, which (unlike the ExternalIndex) holds draft content and trashed items.
    private static readonly string IndexName = Cms.Core.Constants.UmbracoIndexes.InternalIndexName;

    // Keeps recycle bin items out of the results, as the backoffice search does: content trash sits under
    // path -1,-20 and media trash under -1,-21.
    private static readonly string TrashExclusion =
        $"!__Path:{EscapeTrashPath(Cms.Core.Constants.System.RecycleBinContent)} " +
        $"!__Path:{EscapeTrashPath(Cms.Core.Constants.System.RecycleBinMedia)}";

    // How many index matches to fetch per result asked for, and the most to fetch, before access filtering.
    private const int CandidateMultiplier = 5;
    private const int MaxCandidates = 250;

    private readonly IExamineManager _examineManager;
    private readonly IUmbracoContextFactory _umbracoContextFactory;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly IUmbracoReadAuthorizer _readAuthorizer;
    private readonly IEntityService _entityService;
    private readonly IVariationContextAccessor _variationContextAccessor;

    /// <summary>
    /// Initializes a new instance of <see cref="SearchUmbracoTool"/>.
    /// </summary>
    /// <param name="examineManager">The Examine manager.</param>
    /// <param name="umbracoContextFactory">The Umbraco context factory.</param>
    /// <param name="backOfficeSecurityAccessor">The backoffice security accessor for user context.</param>
    [Obsolete("Use the constructor that accepts an IEntityService and an IVariationContextAccessor. Will be removed in v20.")]
    public SearchUmbracoTool(
        IExamineManager examineManager,
        IUmbracoContextFactory umbracoContextFactory,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
        : this(
            examineManager,
            umbracoContextFactory,
            backOfficeSecurityAccessor,
            StaticServiceProvider.Instance.GetRequiredService<IUmbracoReadAuthorizer>(),
            StaticServiceProvider.Instance.GetRequiredService<IEntityService>(),
            StaticServiceProvider.Instance.GetRequiredService<IVariationContextAccessor>())
    {
    }

    /// <summary>
    /// Initializes a new instance of <see cref="SearchUmbracoTool"/>.
    /// </summary>
    /// <param name="examineManager">The Examine manager.</param>
    /// <param name="umbracoContextFactory">The Umbraco context factory.</param>
    /// <param name="backOfficeSecurityAccessor">The backoffice security accessor for user context.</param>
    /// <param name="readAuthorizer">Limits results to what the acting user can access.</param>
    [Obsolete("Use the constructor that accepts an IEntityService and an IVariationContextAccessor. Will be removed in v20.")]
    public SearchUmbracoTool(
        IExamineManager examineManager,
        IUmbracoContextFactory umbracoContextFactory,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        IUmbracoReadAuthorizer readAuthorizer)
        : this(
            examineManager,
            umbracoContextFactory,
            backOfficeSecurityAccessor,
            readAuthorizer,
            StaticServiceProvider.Instance.GetRequiredService<IEntityService>(),
            StaticServiceProvider.Instance.GetRequiredService<IVariationContextAccessor>())
    {
    }

    /// <summary>
    /// Initializes a new instance of <see cref="SearchUmbracoTool"/>.
    /// </summary>
    /// <param name="examineManager">The Examine manager.</param>
    /// <param name="umbracoContextFactory">The Umbraco context factory.</param>
    /// <param name="backOfficeSecurityAccessor">The backoffice security accessor for user context.</param>
    /// <param name="readAuthorizer">Limits results to what the acting user can access.</param>
    /// <param name="entityService">Reads lightweight document entities, drafts included.</param>
    /// <param name="variationContextAccessor">Supplies the current culture when none is requested.</param>
    [ActivatorUtilitiesConstructor]
    public SearchUmbracoTool(
        IExamineManager examineManager,
        IUmbracoContextFactory umbracoContextFactory,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        IUmbracoReadAuthorizer readAuthorizer,
        IEntityService entityService,
        IVariationContextAccessor variationContextAccessor)
    {
        _examineManager = examineManager;
        _umbracoContextFactory = umbracoContextFactory;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _readAuthorizer = readAuthorizer;
        _entityService = entityService;
        _variationContextAccessor = variationContextAccessor;
    }

    /// <inheritdoc />
    public override string Description =>
        "Searches Umbraco content and media by text query. " +
        "Searches across content fields and tags. " +
        "Drafts are included: pages that are not published yet are found too, and each result says whether it is published. " +
        "Items in the recycle bin are not searched. " +
        "Returns matching items with metadata including name (in the requested Culture, default: the current culture), type, whether it is published, URL (only when published), and thumbnail for media. " +
        "Use type parameter to filter results: 'content' for content only, 'media' for media only, or 'all' for both. " +
        "Use tags parameter to filter by exact tag values (results must have at least one matching tag). " +
        "**IMPORTANT** Use the ID or Key from results to reference content or media items in other tools.";

    /// <inheritdoc />
    protected override async Task<object> ExecuteAsync(SearchUmbracoArgs args, CancellationToken cancellationToken = default)
    {
        // Validate input
        if (string.IsNullOrWhiteSpace(args.Query))
        {
            return new SearchUmbracoResult(
                false,
                Array.Empty<UmbracoSearchResultItem>(),
                "Search query cannot be empty.");
        }

        // Sanitize type filter
        var typeFilter = args.Type?.ToLowerInvariant() ?? "all";
        if (typeFilter != "content" && typeFilter != "media" && typeFilter != "all")
        {
            return new SearchUmbracoResult(
                false,
                Array.Empty<UmbracoSearchResultItem>(),
                $"Invalid type filter '{args.Type}'. Must be 'content', 'media', or 'all'.");
        }

        // Enforce max results limit
        var maxResults = Math.Min(args.MaxResults ?? 10, 50);

        // Get Examine index
        if (!_examineManager.TryGetIndex(IndexName, out var index))
        {
            return new SearchUmbracoResult(
                false,
                Array.Empty<UmbracoSearchResultItem>(),
                "Search index is not available.");
        }

        try
        {
            // Search results show names, keys and places in the tree, so they need an acting user who can
            // browse the tree; results are then limited to that user's start nodes.
            var user = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
            if (user is null || !UmbracoSectionAccess.CanBrowseTree(user))
            {
                return new SearchUmbracoResult(
                    false,
                    Array.Empty<UmbracoSearchResultItem>(),
                    "You do not have access to search content or media.");
            }

            // Access is decided per result by the read authorizer (start nodes, sections, permissions, as
            // the CMS tree does). Fetch extra matches so a user restricted to part of the tree still gets
            // up to maxResults of what they can see.
            var searchResults = PerformSearch(index, args.Query, typeFilter, args.Tags, Math.Min(maxResults * CandidateMultiplier, MaxCandidates));

            // Enrich results, keeping only what the user may see
            var enrichedResults = await EnrichResultsAsync(searchResults, maxResults, ContentCultureNames.ResolveCulture(args.Culture, _variationContextAccessor));

            return new SearchUmbracoResult(
                true,
                enrichedResults,
                null);
        }
        catch (Exception ex)
        {
            return new SearchUmbracoResult(
                false,
                Array.Empty<UmbracoSearchResultItem>(),
                $"Search failed: {ex.Message}");
        }
    }

    private ISearchResults PerformSearch(IIndex index, string query, string typeFilter, string[]? tags, int maxResults)
    {
        var searcher = index.Searcher;
        var queryExecutor = searcher.CreateQuery();

        IBooleanOperation? booleanQuery = null;

        // Type filter
        if (typeFilter == "content")
        {
            booleanQuery = queryExecutor.Field("__IndexType", "content");
        }
        else if (typeFilter == "media")
        {
            booleanQuery = queryExecutor.Field("__IndexType", "media");
        }

        // Build boosted text query using native Lucene syntax
        var luceneQuery = $"{BuildTextQuery(query)} {TrashExclusion}";

        if (booleanQuery != null)
        {
            booleanQuery = booleanQuery.And().NativeQuery(luceneQuery);
        }
        else
        {
            booleanQuery = queryExecutor.NativeQuery(luceneQuery);
        }

        // Tag filter - only when explicit Tags parameter provided (pure filter, not mixed with text search)
        if (tags is { Length: > 0 })
        {
            booleanQuery = booleanQuery.And().GroupedOr(["tags"], tags);
        }

        return booleanQuery.Execute(new QueryOptions(0, maxResults));
    }

    internal static string BuildTextQuery(string query)
    {
        var terms = query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        // Cap at 10 terms to prevent excessively complex queries
        if (terms.Length > 10)
        {
            terms = terms[..10];
        }

        var escapedTerms = terms.Select(EscapeLuceneTerm).ToArray();
        var isMultiWord = escapedTerms.Length > 1;

        var parts = new List<string>();

        // Boosted name field matches (individual terms)
        foreach (var term in escapedTerms)
        {
            parts.Add($"nodeName:{term}^10");
        }

        // Exact phrase match on name (multi-word only)
        if (isMultiWord)
        {
            var phrase = string.Join(" ", escapedTerms);
            parts.Add($"nodeName:\"{phrase}\"^15");
        }

        // Broad field search (individual terms, baseline boost)
        foreach (var term in escapedTerms)
        {
            parts.Add($"{term}^1");
        }

        // Phrase match across default fields (multi-word only)
        if (isMultiWord)
        {
            var phrase = string.Join(" ", escapedTerms);
            parts.Add($"\"{phrase}\"^3");
        }

        return string.Join(" ", parts);
    }

    internal static string EscapeLuceneTerm(string term)
    {
        var sb = new System.Text.StringBuilder(term.Length);
        foreach (var c in term)
        {
            if (c is '+' or '-' or '!' or '(' or ')' or '{' or '}' or '[' or ']' or '^' or '"' or '~' or '*' or '?' or ':' or '\\' or '/')
            {
                sb.Append('\\');
            }

            sb.Append(c);
        }

        return sb.ToString();
    }

    private static string EscapeTrashPath(int recycleBinId)
        => $"-1,{recycleBinId}".Replace("-", "\\-").Replace(",", "\\,") + "\\,*";

    private async Task<IReadOnlyList<UmbracoSearchResultItem>> EnrichResultsAsync(ISearchResults searchResults, int maxResults, string? culture)
    {
        // Ensure UmbracoContext exists — not automatically created for backoffice API requests, and
        // never created at all when this tool is invoked from Umbraco.Automate's background dispatcher.
        // A no-op if a context is already ambient.
        using var contextReference = _umbracoContextFactory.EnsureUmbracoContext();
        var umbracoContext = contextReference.UmbracoContext;

        // Hits in score order, split by type. Content is read from the entity service so drafts resolve;
        // media has no draft state and stays on the published cache.
        var hits = new List<(int Id, bool IsMedia, float Score)>();
        foreach (var searchResult in searchResults)
        {
            if (!int.TryParse(searchResult.Id, out var nodeId))
            {
                continue;
            }

            var isMedia = searchResult.Values.TryGetValue("__IndexType", out var indexType) && indexType == "media";
            hits.Add((nodeId, isMedia, searchResult.Score));
        }

        var contentIds = hits.Where(h => !h.IsMedia).Select(h => h.Id).Distinct().ToArray();
        var contentById = contentIds.Length == 0
            ? new Dictionary<int, IDocumentEntitySlim>()
            : _entityService.GetAll(UmbracoObjectTypes.Document, contentIds)
                .OfType<IDocumentEntitySlim>()
                .ToDictionary(e => e.Id);

        // A result that can't be loaded is dropped rather than returned unverified. The order of the hits
        // (the index's score order) is kept.
        var visible = new List<(IDocumentEntitySlim? Content, IPublishedContent? Media, float Score)>();
        foreach (var hit in hits)
        {
            if (visible.Count >= maxResults)
            {
                break;
            }

            if (hit.IsMedia)
            {
                var media = umbracoContext.Media?.GetById(hit.Id);
                if (media is not null && await _readAuthorizer.CanReadMediaAsync(media.Key))
                {
                    visible.Add((null, media, hit.Score));
                }
            }
            else if (contentById.TryGetValue(hit.Id, out var entity)
                && !entity.Trashed
                && await _readAuthorizer.CanSeeContentInTreeAsync(entity.Key, entity.Path))
            {
                visible.Add((entity, null, hit.Score));
            }
        }

        // One query for the names of every ancestor of the content results, so the breadcrumbs cost no
        // lookup per result.
        var ancestorNames = LoadAncestorNames(visible.Where(v => v.Content is not null).Select(v => v.Content!), culture);

        return visible
            .Select(v => v.Content is not null
                ? CreateContentResultItem(v.Content, v.Score, ancestorNames, umbracoContext, culture)
                : CreateMediaResultItem(v.Media!, v.Score))
            .ToList();
    }

    private Dictionary<int, string> LoadAncestorNames(IEnumerable<IDocumentEntitySlim> entities, string? culture)
    {
        var ids = entities
            .SelectMany(e => ParsePathIds(e.Path))
            .Distinct()
            .ToArray();

        return ids.Length == 0
            ? []
            : _entityService.GetAll(UmbracoObjectTypes.Document, ids)
                .OfType<IDocumentEntitySlim>()
                .ToDictionary(e => e.Id, e => ContentCultureNames.GetName(e, culture));
    }

    private static IEnumerable<int> ParsePathIds(string path)
        => path.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(x => int.TryParse(x, out var id) ? id : -1)
            .Where(id => id > 0);

    private static UmbracoSearchResultItem CreateContentResultItem(
        IDocumentEntitySlim content,
        float score,
        IReadOnlyDictionary<int, string> ancestorNames,
        IUmbracoContext umbracoContext,
        string? culture)
    {
        // Breadcrumb from the entity's id path (root to the item), using the names loaded in one query.
        var breadcrumb = string.Join(
            " > ",
            ParsePathIds(content.Path)
                .Where(ancestorNames.ContainsKey)
                .Select(id => ancestorNames[id]));

        // Only published pages have a URL.
        var url = ContentCultureNames.GetUrl(content, culture, umbracoContext.Content);

        return new UmbracoSearchResultItem(
            content.Key,
            ContentCultureNames.GetName(content, culture),
            "content",
            content.ContentTypeAlias,
            url,
            null,
            score,
            content.UpdateDate,
            breadcrumb,
            new Dictionary<string, object>
            {
                { "Level", content.Level },
                { "ContentTypeAlias", content.ContentTypeAlias }
            })
        {
            IsPublished = ContentCultureNames.IsPublished(content, culture),
            HasUnpublishedChanges = ContentCultureNames.HasUnpublishedChanges(content, culture),
        };
    }

    private UmbracoSearchResultItem CreateMediaResultItem(IPublishedContent media, float score)
        => new(
            media.Key,
            media.Name,
            "media",
            media.ContentType.Alias,
            media.Url(),
            GetMediaThumbnailUrl(media),
            score,
            media.UpdateDate,
            ContentToolHelpers.GetContentPath(media),
            new Dictionary<string, object>
            {
                { "Level", media.Level },
                { "ContentTypeAlias", media.ContentType.Alias }
            })
        {
            // Media has no draft state.
            IsPublished = true,
        };

    private string? GetMediaThumbnailUrl(IPublishedContent media)
    {
        // For images, generate a thumbnail URL with crop/resize
        if (media.ContentType.Alias.Contains("Image", StringComparison.OrdinalIgnoreCase))
        {
            var url = media.Url();
            if (!string.IsNullOrEmpty(url))
            {
                return $"{url}?width=200&height=200&mode=crop";
            }
        }

        // For other media types, return the URL as-is (or null)
        return media.Url();
    }

}
