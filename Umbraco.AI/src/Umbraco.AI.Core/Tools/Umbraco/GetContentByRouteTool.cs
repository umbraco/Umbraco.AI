using System.ComponentModel;

using Microsoft.Extensions.DependencyInjection;

using Umbraco.AI.Core.Tools.Scopes;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Web;

namespace Umbraco.AI.Core.Tools.Umbraco;

/// <summary>
/// Arguments for the GetContentByRoute tool.
/// </summary>
/// <param name="Route">The URL path to resolve.</param>
/// <param name="Culture">Optional culture code for variant content.</param>
public record GetContentByRouteArgs(
    [property: Description("The URL path to resolve to a content item (e.g., '/about-us', '/blog/my-post'). Do not include the domain, only the path.")]
    string Route,

    [property: Description("Optional culture code for variant content (e.g., 'en-US', 'da-DK'). Omit for the default culture.")]
    string? Culture = null);

/// <summary>
/// Tool that resolves a URL path to a published content item and returns its full property values.
/// Uses <see cref="IDocumentUrlService"/> to resolve routes via the optimised URL cache.
/// </summary>
[AITool("get_content_by_route", "Get Content By Route", ScopeId = ContentReadScope.ScopeId)]
public class GetContentByRouteTool : AIToolBase<GetContentByRouteArgs>
{
    private readonly IUmbracoContextFactory _umbracoContextFactory;
    private readonly IDocumentUrlService _documentUrlService;
    private readonly IUmbracoReadAuthorizer _readAuthorizer;
    private readonly IVariationContextAccessor _variationContextAccessor;

    /// <summary>
    /// Initializes a new instance of <see cref="GetContentByRouteTool"/>.
    /// </summary>
    /// <param name="umbracoContextFactory">The Umbraco context factory.</param>
    /// <param name="documentUrlService">The document URL service for route resolution.</param>
    [Obsolete("Use the constructor that accepts an IUmbracoReadAuthorizer. Will be removed in v20.")]
    public GetContentByRouteTool(
        IUmbracoContextFactory umbracoContextFactory,
        IDocumentUrlService documentUrlService)
        : this(
            umbracoContextFactory,
            documentUrlService,
            StaticServiceProvider.Instance.GetRequiredService<IUmbracoReadAuthorizer>(),
            StaticServiceProvider.Instance.GetRequiredService<IVariationContextAccessor>())
    {
    }

    /// <summary>
    /// Initializes a new instance of <see cref="GetContentByRouteTool"/>.
    /// </summary>
    /// <param name="umbracoContextFactory">The Umbraco context factory.</param>
    /// <param name="documentUrlService">The document URL service for route resolution.</param>
    /// <param name="readAuthorizer">Authorizes the read against the acting user's access.</param>
    [Obsolete("Use the constructor that accepts an IVariationContextAccessor. Will be removed in v20.")]
    public GetContentByRouteTool(
        IUmbracoContextFactory umbracoContextFactory,
        IDocumentUrlService documentUrlService,
        IUmbracoReadAuthorizer readAuthorizer)
        : this(
            umbracoContextFactory,
            documentUrlService,
            readAuthorizer,
            StaticServiceProvider.Instance.GetRequiredService<IVariationContextAccessor>())
    {
    }

    /// <summary>
    /// Initializes a new instance of <see cref="GetContentByRouteTool"/>.
    /// </summary>
    /// <param name="umbracoContextFactory">The Umbraco context factory.</param>
    /// <param name="documentUrlService">The document URL service for route resolution.</param>
    /// <param name="readAuthorizer">Authorizes the read against the acting user's access.</param>
    /// <param name="variationContextAccessor">Sets the requested culture while the item is built.</param>
    public GetContentByRouteTool(
        IUmbracoContextFactory umbracoContextFactory,
        IDocumentUrlService documentUrlService,
        IUmbracoReadAuthorizer readAuthorizer,
        IVariationContextAccessor variationContextAccessor)
    {
        _umbracoContextFactory = umbracoContextFactory;
        _documentUrlService = documentUrlService;
        _readAuthorizer = readAuthorizer;
        _variationContextAccessor = variationContextAccessor;
    }

    /// <inheritdoc />
    public override string Description =>
        "Resolves a URL path to a published content item and returns its full property values. " +
        "Content editors think in URLs, so use this when the user refers to a page by its URL " +
        "(e.g., 'what's on the /about-us page?'). " +
        "Returns the same detailed content as get_umbraco_content.";

    /// <inheritdoc />
    protected override async Task<object> ExecuteAsync(GetContentByRouteArgs args, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(args.Route))
        {
            return new GetUmbracoContentResult(
                false, null, "Route cannot be empty.");
        }

        // Ensure UmbracoContext exists — not automatically created for backoffice API requests, and
        // never created at all when this tool is invoked from Umbraco.Automate's background dispatcher.
        // A no-op if a context is already ambient.
        using var contextReference = _umbracoContextFactory.EnsureUmbracoContext();

        // Ensure route starts with /
        var route = args.Route.StartsWith('/') ? args.Route : "/" + args.Route;

        // Resolve route to document key via the URL cache
        var documentKey = _documentUrlService.GetDocumentKeyByRoute(
            route,
            args.Culture ?? string.Empty,
            null,
            false);

        // Not readable is reported the same as not found, so the tool doesn't reveal what exists.
        if (documentKey is null || !await _readAuthorizer.CanReadContentAsync(documentKey.Value))
        {
            return new GetUmbracoContentResult(
                false, null, $"No published content was found at route '{route}'.");
        }

        var content = contextReference.UmbracoContext.Content?.GetById(documentKey.Value);
        if (content is null)
        {
            return new GetUmbracoContentResult(
                false, null, $"Content resolved from route '{route}' could not be loaded from the published cache.");
        }

        var item = ContentToolHelpers.BuildContentItem(content, _variationContextAccessor, args.Culture);

        return new GetUmbracoContentResult(true, item, null);
    }
}
