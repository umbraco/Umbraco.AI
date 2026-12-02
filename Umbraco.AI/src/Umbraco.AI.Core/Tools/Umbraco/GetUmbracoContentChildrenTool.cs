using System.ComponentModel;

using Microsoft.Extensions.DependencyInjection;

using Umbraco.AI.Core.Tools.Scopes;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Entities;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.Navigation;
using Umbraco.Cms.Core.Web;
using Umbraco.Extensions;

namespace Umbraco.AI.Core.Tools.Umbraco;

/// <summary>
/// Arguments for the GetUmbracoContentChildren tool.
/// </summary>
/// <param name="ParentKey">The unique key of the parent content item. <see cref="Guid.Empty"/> lists the root of the content tree.</param>
/// <param name="ContentTypeFilter">Optional content type alias to filter children.</param>
/// <param name="Skip">Number of items to skip (for paging).</param>
/// <param name="Take">Number of items to return (for paging).</param>
public record GetUmbracoContentChildrenArgs(
    [property: Description("The unique key (GUID) of the parent content item whose children to list. Use 00000000-0000-0000-0000-000000000000 to list the pages at the root of the content tree.")]
    Guid ParentKey,

    [property: Description("Optional content type alias to filter children (e.g., 'blogPost', 'article'). Omit to return all children.")]
    string? ContentTypeFilter = null,

    [property: Description("Number of items to skip for paging (default 0).")]
    int? Skip = 0,

    [property: Description("Number of items to return (default 20, max 50).")]
    int? Take = 20)
{
    /// <summary>
    /// Optional culture code (e.g. 'da-DK'). Names and URLs are returned in it. Omit to use the current culture; a page with no name in that culture shows its default-language name.
    /// </summary>
    [Description("Optional culture code (e.g. 'da-DK') to return names and URLs in. Omit to use the current culture. A page with no name in that culture shows its default-language name.")]
    public string? Culture { get; init; }
}

/// <summary>
/// Tool that lists the children of a content item (published or draft), or the root pages of the content tree.
/// </summary>
[AITool("get_umbraco_content_children", "Get Umbraco Content Children", ScopeId = ContentReadScope.ScopeId)]
public class GetUmbracoContentChildrenTool : AIToolBase<GetUmbracoContentChildrenArgs>
{
    private readonly IUmbracoContextFactory _umbracoContextFactory;
    private readonly IUmbracoReadAuthorizer _readAuthorizer;
    private readonly IEntityService _entityService;
    private readonly IDocumentNavigationQueryService _navigationQueryService;
    private readonly IVariationContextAccessor _variationContextAccessor;

    /// <summary>
    /// Initializes a new instance of <see cref="GetUmbracoContentChildrenTool"/>.
    /// </summary>
    /// <param name="umbracoContextFactory">The Umbraco context factory.</param>
    [Obsolete("Use the constructor that accepts an IEntityService, an IDocumentNavigationQueryService and an IVariationContextAccessor. Will be removed in v20.")]
    public GetUmbracoContentChildrenTool(IUmbracoContextFactory umbracoContextFactory)
        : this(umbracoContextFactory, StaticServiceProvider.Instance.GetRequiredService<IUmbracoReadAuthorizer>())
    {
    }

    /// <summary>
    /// Initializes a new instance of <see cref="GetUmbracoContentChildrenTool"/>.
    /// </summary>
    /// <param name="umbracoContextFactory">The Umbraco context factory.</param>
    /// <param name="readAuthorizer">Limits results to what the acting user's content tree shows.</param>
    [Obsolete("Use the constructor that accepts an IEntityService, an IDocumentNavigationQueryService and an IVariationContextAccessor. Will be removed in v20.")]
    public GetUmbracoContentChildrenTool(IUmbracoContextFactory umbracoContextFactory, IUmbracoReadAuthorizer readAuthorizer)
        : this(
            umbracoContextFactory,
            readAuthorizer,
            StaticServiceProvider.Instance.GetRequiredService<IEntityService>(),
            StaticServiceProvider.Instance.GetRequiredService<IDocumentNavigationQueryService>(),
            StaticServiceProvider.Instance.GetRequiredService<IVariationContextAccessor>())
    {
    }

    /// <summary>
    /// Initializes a new instance of <see cref="GetUmbracoContentChildrenTool"/>.
    /// </summary>
    /// <param name="umbracoContextFactory">The Umbraco context factory.</param>
    /// <param name="readAuthorizer">Limits results to what the acting user's content tree shows.</param>
    /// <param name="entityService">Reads lightweight document entities, drafts included.</param>
    /// <param name="navigationQueryService">Reads the document tree structure, drafts included and the recycle bin excluded.</param>
    /// <param name="variationContextAccessor">Supplies the current culture when none is requested.</param>
    [ActivatorUtilitiesConstructor]
    public GetUmbracoContentChildrenTool(
        IUmbracoContextFactory umbracoContextFactory,
        IUmbracoReadAuthorizer readAuthorizer,
        IEntityService entityService,
        IDocumentNavigationQueryService navigationQueryService,
        IVariationContextAccessor variationContextAccessor)
    {
        _umbracoContextFactory = umbracoContextFactory;
        _readAuthorizer = readAuthorizer;
        _entityService = entityService;
        _navigationQueryService = navigationQueryService;
        _variationContextAccessor = variationContextAccessor;
    }

    /// <inheritdoc />
    public override string Description =>
        "Lists the child content items of a given parent content item, including pages that are not published yet (drafts). " +
        "Pass the empty GUID (00000000-0000-0000-0000-000000000000) as the parent key to list the pages at the root of the content tree. " +
        "Use this to navigate the content tree structure (e.g., list blog posts under a blog, pages under a section). " +
        "Children are returned in tree order, with names and URLs in the requested Culture (default: the current culture). Supports paging with Skip/Take and optional content type filtering. " +
        "Returns summary info for each child (key, name, content type, whether it is published, " +
        "URL (only when published), update date, sort order). " +
        "Use get_umbraco_content with a child's key to get its full property values.";

    /// <inheritdoc />
    protected override async Task<object> ExecuteAsync(GetUmbracoContentChildrenArgs args, CancellationToken cancellationToken = default)
    {
        // Guid.Empty means the root of the content tree.
        var isRoot = args.ParentKey == Guid.Empty;

        // Ensure UmbracoContext exists — not automatically created for backoffice API requests, and
        // never created at all when this tool is invoked from Umbraco.Automate's background dispatcher.
        // A no-op if a context is already ambient.
        using var contextReference = _umbracoContextFactory.EnsureUmbracoContext();

        IEnumerable<Guid> childKeys;
        if (isRoot)
        {
            _navigationQueryService.TryGetRootKeys(out childKeys);
        }
        else
        {
            // A parent the user's tree doesn't show is reported the same as not found. The navigation
            // structure holds every document outside the recycle bin, drafts included.
            var parent = _entityService.Get(args.ParentKey, UmbracoObjectTypes.Document);
            if (parent is null
                || parent.Trashed
                || !_navigationQueryService.TryGetChildrenKeys(args.ParentKey, out childKeys)
                || !await _readAuthorizer.CanSeeContentInTreeAsync(parent.Key, parent.Path))
            {
                return new GetUmbracoContentChildrenResult(
                    false, [], 0, $"Parent content with key '{args.ParentKey}' was not found.");
            }
        }

        // The navigation structure gives the keys in tree (sort) order; the slim entities are loaded in key groups.
        var keys = childKeys.ToArray();
        var entitiesByKey = DocumentEntityLoader.LoadInOrder(_entityService, keys).ToDictionary(e => e.Key);

        // Keep only what the user's tree shows (and the content type filter), then count and page from the same list.
        var allChildren = new List<IDocumentEntitySlim>();
        foreach (var key in keys)
        {
            if (!entitiesByKey.TryGetValue(key, out var child)
                || child.Trashed
                || (!string.IsNullOrWhiteSpace(args.ContentTypeFilter)
                    && !child.ContentTypeAlias.Equals(args.ContentTypeFilter, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            if (await _readAuthorizer.CanSeeContentInTreeAsync(child.Key, child.Path))
            {
                allChildren.Add(child);
            }
        }

        var totalCount = allChildren.Count;
        var skip = Math.Max(args.Skip ?? 0, 0);
        var take = Math.Clamp(args.Take ?? 20, 1, 50);

        // Only published pages have a URL, so the published cache is read for the returned page only.
        var contentCache = contextReference.UmbracoContext.Content;
        var culture = ContentCultureNames.ResolveCulture(args.Culture, _variationContextAccessor);
        var pagedChildren = allChildren
            .Skip(skip)
            .Take(take)
            .Select(c => new ContentChildItem(
                c.Key,
                ContentCultureNames.GetName(c, culture),
                c.ContentTypeAlias,
                ContentCultureNames.GetUrl(c, culture, contentCache),
                c.UpdateDate,
                c.SortOrder)
            {
                IsPublished = ContentCultureNames.IsPublished(c, culture),
                HasUnpublishedChanges = ContentCultureNames.HasUnpublishedChanges(c, culture),
            })
            .ToList();

        return new GetUmbracoContentChildrenResult(
            true, pagedChildren, totalCount, null);
    }
}

/// <summary>
/// Result of the get Umbraco content children tool.
/// </summary>
/// <param name="Success">Whether the operation was successful.</param>
/// <param name="Children">The child content items.</param>
/// <param name="TotalCount">The total number of children (before paging).</param>
/// <param name="Message">Optional message (typically for errors).</param>
public record GetUmbracoContentChildrenResult(
    bool Success,
    IReadOnlyList<ContentChildItem> Children,
    int TotalCount,
    string? Message);

/// <summary>
/// Summary info about a child content item.
/// </summary>
/// <param name="Key">The unique key.</param>
/// <param name="Name">The name.</param>
/// <param name="ContentType">The content type alias.</param>
/// <param name="Url">The public URL, or null when the item is not published.</param>
/// <param name="UpdateDate">The last update date.</param>
/// <param name="SortOrder">The sort order within the parent.</param>
public record ContentChildItem(
    Guid Key,
    string Name,
    string ContentType,
    string? Url,
    DateTime UpdateDate,
    int SortOrder)
{
    /// <summary>
    /// Whether the item is published.
    /// </summary>
    public bool IsPublished { get; init; }

    /// <summary>
    /// Whether the item is published and has saved changes that are not published yet.
    /// </summary>
    public bool HasUnpublishedChanges { get; init; }
}
