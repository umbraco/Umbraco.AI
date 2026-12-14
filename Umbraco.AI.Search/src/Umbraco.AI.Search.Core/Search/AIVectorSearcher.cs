using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Umbraco.AI.Core.Embeddings;
using Umbraco.AI.Search.Core.Configuration;
using Umbraco.AI.Search.Core.VectorStore;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Search.Querying;
using Umbraco.Cms.Core.Search.Querying.Faceting;
using Umbraco.Cms.Core.Search.Querying.Filtering;
using Umbraco.Cms.Core.Search.Querying.Sorting;
using Umbraco.Cms.Core.Search;

namespace Umbraco.AI.Search.Core.Search;

/// <summary>
/// An <see cref="ISearcher"/> implementation that performs semantic similarity search
/// using vector embeddings.
/// </summary>
public sealed class AIVectorSearcher : ISearcher
{
    private readonly IAIVectorStore _vectorStore;
    private readonly IAIEmbeddingService _embeddingService;
    private readonly IOptions<AIVectorSearchOptions> _options;
    private readonly ILogger<AIVectorSearcher> _logger;

    public AIVectorSearcher(
        IAIVectorStore vectorStore,
        IAIEmbeddingService embeddingService,
        IOptions<AIVectorSearchOptions> options,
        ILogger<AIVectorSearcher> logger)
    {
        _vectorStore = vectorStore;
        _embeddingService = embeddingService;
        _options = options;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<SearchResult> SearchAsync(
        string indexAlias,
        string? query,
        IEnumerable<Filter>? filters,
        IEnumerable<Facet>? facets,
        IEnumerable<Sorter>? sorters,
        string? culture,
        string? segment,
        AccessContext? accessContext,
        int skip,
        int take,
        int maxSuggestions,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return new SearchResult(0, [], [], null);
        }

        try
        {
            List<AIVectorSearchResult> deduplicated = await SearchByQueryAsync(indexAlias, query, culture, cancellationToken);

            // Filter by access protection — mirrors CMS Search Examine provider behaviour.
            // Public content (no accessIds) is always included.
            // Protected content requires a matching principal or group.
            List<AIVectorSearchResult> accessible = deduplicated
                .Where(r => IsAccessible(r, accessContext))
                .ToList();

            // Apply pagination after deduplication and access filtering
            List<AIVectorSearchResult> paged = accessible
                .Skip(skip)
                .Take(take)
                .ToList();

            IEnumerable<Document> documents = paged.Select(r =>
            {
                Guid.TryParse(r.DocumentId, out Guid id);
                var objectType = UmbracoObjectTypes.Document;

                if (r.Metadata?.TryGetValue("objectType", out var objTypeStr) == true
                    && Enum.TryParse(objTypeStr?.ToString(), out UmbracoObjectTypes parsed))
                {
                    objectType = parsed;
                }

                return new Document(id, objectType);
            });

            return new SearchResult(accessible.Count, documents, [], null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Vector search failed for index {IndexAlias}", indexAlias);
            return new SearchResult(0, [], [], null);
        }
    }

    /// <summary>
    /// Checks whether a vector result is accessible given the current access context.
    /// </summary>
    private static bool IsAccessible(AIVectorSearchResult result, AccessContext? accessContext)
    {
        // No protection metadata → public content, always accessible
        if (result.Metadata?.TryGetValue("accessIds", out var accessIdsObj) != true
            || accessIdsObj is not string accessIdsStr
            || string.IsNullOrEmpty(accessIdsStr))
        {
            return true;
        }

        // Protected content with no access context → not accessible
        if (accessContext is null)
        {
            return false;
        }

        // Check if the principal or any of their groups match the allowed access IDs
        HashSet<string> accessIds = [.. accessIdsStr.Split(',', StringSplitOptions.RemoveEmptyEntries)];
        var principalKey = accessContext.PrincipalId.ToString("D");

        if (accessIds.Contains(principalKey))
        {
            return true;
        }

        if (accessContext.GroupIds is not null)
        {
            return accessContext.GroupIds.Any(g => accessIds.Contains(g.ToString("D")));
        }

        return false;
    }

    /// <summary>
    /// Performs a semantic search by text query and returns scored, deduplicated results.
    /// </summary>
    /// <param name="indexAlias">The index to search.</param>
    /// <param name="query">The text query to embed and search for.</param>
    /// <param name="culture">Optional culture filter.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Deduplicated results ordered by similarity score (descending).</returns>
    internal async Task<List<AIVectorSearchResult>> SearchByQueryAsync(
        string indexAlias,
        string query,
        string? culture = null,
        CancellationToken cancellationToken = default)
    {
        Embedding<float> queryEmbedding = await _embeddingService.GenerateEmbeddingAsync(
            emb => emb.WithAlias("ai-search-query").AsPassThrough(),
            query,
            cancellationToken);
        return await SearchByVectorAsync(indexAlias, queryEmbedding.Vector, culture, cancellationToken);
    }

    /// <summary>
    /// Performs a semantic search by vector and returns scored, deduplicated results.
    /// </summary>
    /// <param name="indexAlias">The index to search.</param>
    /// <param name="queryVector">The query vector to search with.</param>
    /// <param name="culture">Optional culture filter.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Deduplicated results ordered by similarity score (descending).</returns>
    internal async Task<List<AIVectorSearchResult>> SearchByVectorAsync(
        string indexAlias,
        ReadOnlyMemory<float> queryVector,
        string? culture = null,
        CancellationToken cancellationToken = default)
    {
        var options = _options.Value;
        IReadOnlyList<AIVectorSearchResult> vectorResults = await _vectorStore.SearchAsync(
            indexAlias,
            queryVector,
            culture,
            options.DefaultTopK,
            cancellationToken);

        // Deduplicate by document: multiple chunks from the same document may match.
        // Use the best chunk score (max) per document.
        // Filter by minimum score to discard irrelevant results.
        return vectorResults
            .Where(r => r.Score >= options.MinScore)
            .GroupBy(r => r.DocumentId)
            .Select(g => g.OrderByDescending(r => r.Score).First())
            .OrderByDescending(r => r.Score)
            .ToList();
    }
}
