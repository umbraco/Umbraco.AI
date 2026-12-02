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
/// Arguments for the GetContentTreePath tool.
/// </summary>
/// <param name="ContentKey">The unique key of the content item.</param>
/// <param name="IncludeSiblings">Whether to include sibling content items at the same level.</param>
public record GetContentTreePathArgs(
    [property: Description("The unique key (GUID) of the content item to get the tree path for.")]
    Guid ContentKey,

    [property: Description("Whether to include sibling items at the same level (default false). Useful for understanding what other pages exist alongside this one.")]
    bool IncludeSiblings = false)
{
    /// <summary>
    /// Optional culture code (e.g. 'da-DK'). Names and URLs are returned in it. Omit to use the current culture; a page with no name in that culture shows its default-language name.
    /// </summary>
    [Description("Optional culture code (e.g. 'da-DK') to return names and URLs in. Omit to use the current culture. A page with no name in that culture shows its default-language name.")]
    public string? Culture { get; init; }
}

/// <summary>
/// Tool that retrieves the ancestor chain and optionally siblings for a content item (published or draft),
/// providing full context about its position in the content tree.
/// </summary>
[AITool("get_content_tree_path", "Get Content Tree Path", ScopeId = ContentReadScope.ScopeId)]
public class GetContentTreePathTool : AIToolBase<GetContentTreePathArgs>
{
    private readonly IUmbracoContextFactory _umbracoContextFactory;
    private readonly IUmbracoReadAuthorizer _readAuthorizer;
    private readonly IEntityService _entityService;
    private readonly IDocumentNavigationQueryService _navigationQueryService;
    private readonly IVariationContextAccessor _variationContextAccessor;

    /// <summary>
    /// Initializes a new instance of <see cref="GetContentTreePathTool"/>.
    /// </summary>
    /// <param name="umbracoContextFactory">The Umbraco context factory.</param>
    [Obsolete("Use the constructor that accepts an IEntityService, an IDocumentNavigationQueryService and an IVariationContextAccessor. Will be removed in v20.")]
    public GetContentTreePathTool(IUmbracoContextFactory umbracoContextFactory)
        : this(umbracoContextFactory, StaticServiceProvider.Instance.GetRequiredService<IUmbracoReadAuthorizer>())
    {
    }

    /// <summary>
    /// Initializes a new instance of <see cref="GetContentTreePathTool"/>.
    /// </summary>
    /// <param name="umbracoContextFactory">The Umbraco context factory.</param>
    /// <param name="readAuthorizer">Limits results to what the acting user's content tree shows.</param>
    [Obsolete("Use the constructor that accepts an IEntityService, an IDocumentNavigationQueryService and an IVariationContextAccessor. Will be removed in v20.")]
    public GetContentTreePathTool(IUmbracoContextFactory umbracoContextFactory, IUmbracoReadAuthorizer readAuthorizer)
        : this(
            umbracoContextFactory,
            readAuthorizer,
            StaticServiceProvider.Instance.GetRequiredService<IEntityService>(),
            StaticServiceProvider.Instance.GetRequiredService<IDocumentNavigationQueryService>(),
            StaticServiceProvider.Instance.GetRequiredService<IVariationContextAccessor>())
    {
    }

    /// <summary>
    /// Initializes a new instance of <see cref="GetContentTreePathTool"/>.
    /// </summary>
    /// <param name="umbracoContextFactory">The Umbraco context factory.</param>
    /// <param name="readAuthorizer">Limits results to what the acting user's content tree shows.</param>
    /// <param name="entityService">Reads lightweight document entities, drafts included.</param>
    /// <param name="navigationQueryService">Reads the document tree structure, drafts included and the recycle bin excluded.</param>
    /// <param name="variationContextAccessor">Supplies the current culture when none is requested.</param>
    [ActivatorUtilitiesConstructor]
    public GetContentTreePathTool(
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
        "Retrieves the full ancestor chain (from root to parent) for a content item, " +
        "including pages that are not published yet (drafts). " +
        "Optionally includes siblings (other items at the same level). " +
        "Each node says whether it is published and has a URL only when it is. " +
        "Names and URLs are in the requested Culture (default: the current culture). " +
        "Use this to understand a content item's position in the site hierarchy, " +
        "find related pages, or navigate the content tree structure.";

    /// <inheritdoc />
    protected override async Task<object> ExecuteAsync(GetContentTreePathArgs args, CancellationToken cancellationToken = default)
    {
        if (args.ContentKey == Guid.Empty)
        {
            return new GetContentTreePathResult(
                false, null, null, null, "Content key cannot be empty.");
        }

        // Ensure UmbracoContext exists — not automatically created for backoffice API requests, and
        // never created at all when this tool is invoked from Umbraco.Automate's background dispatcher.
        // A no-op if a context is already ambient.
        using var contextReference = _umbracoContextFactory.EnsureUmbracoContext();

        // An item the user's tree doesn't show is reported the same as not found. Every ancestor of an
        // item the tree shows is itself shown, so the chain below needs no further filtering.
        // The navigation structure holds every document outside the recycle bin, drafts included.
        var content = _entityService.Get(args.ContentKey, UmbracoObjectTypes.Document) as IDocumentEntitySlim;
        if (content is null
            || content.Trashed
            || !_navigationQueryService.TryGetAncestorsKeys(content.Key, out var ancestorKeys)
            || !await _readAuthorizer.CanSeeContentInTreeAsync(content.Key, content.Path))
        {
            return new GetContentTreePathResult(
                false, null, null, null, $"Content with key '{args.ContentKey}' was not found.");
        }

        // Only published pages have a URL, so the published cache is only asked about published ones.
        var contentCache = contextReference.UmbracoContext.Content;
        var culture = ContentCultureNames.ResolveCulture(args.Culture, _variationContextAccessor);
        ContentTreeNode ToNode(IDocumentEntitySlim e) => new(
            e.Key,
            ContentCultureNames.GetName(e, culture),
            e.ContentTypeAlias,
            ContentCultureNames.GetUrl(e, culture, contentCache),
            e.Level)
        {
            IsPublished = ContentCultureNames.IsPublished(e, culture),
            HasUnpublishedChanges = ContentCultureNames.HasUnpublishedChanges(e, culture),
        };

        // Build ancestor chain (root to parent); the navigation service returns nearest ancestor first.
        var ancestors = DocumentEntityLoader.LoadInOrder(_entityService, ancestorKeys.Reverse().ToArray()).Select(ToNode).ToList();

        var current = ToNode(content);

        // Optionally get siblings, in tree order
        IReadOnlyList<ContentTreeNode>? siblings = null;
        if (args.IncludeSiblings)
        {
            var visibleSiblings = new List<ContentTreeNode>();
            if (_navigationQueryService.TryGetSiblingsKeys(content.Key, out var siblingKeys))
            {
                foreach (var sibling in DocumentEntityLoader.LoadInOrder(_entityService, siblingKeys.ToArray()))
                {
                    if (!sibling.Trashed && await _readAuthorizer.CanSeeContentInTreeAsync(sibling.Key, sibling.Path))
                    {
                        visibleSiblings.Add(ToNode(sibling));
                    }
                }
            }

            siblings = visibleSiblings;
        }

        return new GetContentTreePathResult(
            true, ancestors, current, siblings, null);
    }
}

/// <summary>
/// Result of the get content tree path tool.
/// </summary>
/// <param name="Success">Whether the content was found.</param>
/// <param name="Ancestors">The ancestor chain from root to parent.</param>
/// <param name="Current">The current content item.</param>
/// <param name="Siblings">Siblings at the same level (if requested).</param>
/// <param name="Message">Optional message (typically for errors).</param>
public record GetContentTreePathResult(
    bool Success,
    IReadOnlyList<ContentTreeNode>? Ancestors,
    ContentTreeNode? Current,
    IReadOnlyList<ContentTreeNode>? Siblings,
    string? Message);

/// <summary>
/// A node in the content tree.
/// </summary>
/// <param name="Key">The unique key.</param>
/// <param name="Name">The name.</param>
/// <param name="ContentType">The content type alias.</param>
/// <param name="Url">The public URL, or null when the item is not published.</param>
/// <param name="Level">The depth level in the tree.</param>
public record ContentTreeNode(
    Guid Key,
    string Name,
    string ContentType,
    string? Url,
    int Level)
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
