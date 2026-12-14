using Asp.Versioning;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Umbraco.AI.Web.Authorization;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Prompt.Web.Api.Management.Utils.Controllers;

/// <summary>
/// Controller for retrieving content type and property aliases.
/// </summary>
[ApiVersion("1.0")]
[Authorize(Policy = AIAuthorizationPolicies.SectionAccessAI)]
public class AliasLookupController : UtilsControllerBase
{
    private readonly IContentTypeService _contentTypeService;

    /// <summary>
    /// Initializes a new instance of the <see cref="AliasLookupController"/> class.
    /// </summary>
    public AliasLookupController(IContentTypeService contentTypeService)
    {
        _contentTypeService = contentTypeService;
    }

    /// <summary>
    /// Gets all document type aliases, optionally filtered by a search query.
    /// </summary>
    /// <param name="query">Optional search query to filter aliases.</param>
    /// <returns>A list of document type aliases.</returns>
    [HttpGet("document-type-aliases")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType<IEnumerable<string>>(StatusCodes.Status200OK)]
    public IActionResult GetDocumentTypeAliases([FromQuery] string? query = null)
    {
        return Ok(RankAliases(_contentTypeService.GetAllContentTypeAliases(), query));
    }

    /// <summary>
    /// Gets all property aliases, optionally filtered by a search query.
    /// </summary>
    /// <param name="query">Optional search query to filter aliases.</param>
    /// <returns>A list of property aliases.</returns>
    [HttpGet("property-aliases")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType<IEnumerable<string>>(StatusCodes.Status200OK)]
    public IActionResult GetPropertyAliases([FromQuery] string? query = null)
    {
        return Ok(RankAliases(_contentTypeService.GetAllPropertyTypeAliases(), query));
    }

    /// <summary>
    /// The most aliases a lookup returns.
    /// </summary>
    internal const int MaxResults = 20;

    /// <summary>
    /// Filters aliases to those containing <paramref name="query"/> and orders them by how closely they match:
    /// an exact match first, then aliases that start with the query, then the rest, each group A to Z.
    /// </summary>
    /// <remarks>
    /// The limit applies after ranking, so an exact match is always returned however many longer aliases
    /// contain it (umbraco/Umbraco.AI#873).
    /// </remarks>
    internal static IEnumerable<string> RankAliases(IEnumerable<string> aliases, string? query)
    {
        if (string.IsNullOrEmpty(query))
        {
            return aliases.OrderBy(x => x, StringComparer.InvariantCultureIgnoreCase).Take(MaxResults);
        }

        return aliases
            .Where(a => a.Contains(query, StringComparison.InvariantCultureIgnoreCase))
            .OrderBy(a => a.Equals(query, StringComparison.InvariantCultureIgnoreCase) ? 0
                : a.StartsWith(query, StringComparison.InvariantCultureIgnoreCase) ? 1
                : 2)
            .ThenBy(a => a, StringComparer.InvariantCultureIgnoreCase)
            .Take(MaxResults);
    }
}
