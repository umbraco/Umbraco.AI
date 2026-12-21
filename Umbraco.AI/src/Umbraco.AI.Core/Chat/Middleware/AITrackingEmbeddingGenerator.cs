using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.Extensions.AI;
using Umbraco.AI.Core.AuditLog;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Observability;
using Umbraco.AI.Core.RuntimeContext;

namespace Umbraco.AI.Core.Chat.Middleware;

/// <summary>
/// Embedding generator that records usage analytics and audit entries around an embedding
/// generation, by delegating to the shared <see cref="IAIOperationTracker"/>. Replaces the former
/// separate tracking/usage-recording/auditing embedding generator trio with a single
/// tracker-backed generator.
/// </summary>
internal sealed class AITrackingEmbeddingGenerator : AIBoundEmbeddingGeneratorBase<string, Embedding<float>>
{
    // The audit pipeline stringifies unknown objects with ToString(), which for GeneratedEmbeddings is
    // just its type name, so the response snapshot is handed over as a readable JSON summary instead.
    private static readonly JsonSerializerOptions s_jsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly IAIOperationTracker _tracker;

    public AITrackingEmbeddingGenerator(
        IEmbeddingGenerator<string, Embedding<float>> innerGenerator,
        IAIOperationTracker tracker)
        : base(innerGenerator)
        => _tracker = tracker;

    /// <inheritdoc />
    public override async Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
        IEnumerable<string> values, EmbeddingGenerationOptions? options = null, CancellationToken cancellationToken = default)
    {
        var valueList = values.ToList();
        var descriptor = new AIOperationDescriptor
        {
            Capability = AICapability.Embedding,
            PromptData = valueList,
        };

        var tracked = await _tracker.TrackAsync(
            descriptor,
            async token =>
            {
                var result = await base.GenerateAsync(valueList, options, token);
                return new AITrackedOperationResult<GeneratedEmbeddings<Embedding<float>>>
                {
                    Result = result,
                    Usage = result.Usage,
                    ResponseData = BuildResponseData(result),
                };
            },
            cancellationToken);

        return tracked.Result;
    }

    /// <summary>
    /// Builds the response snapshot for audit logging, as JSON: the model, how many embeddings came back
    /// and their dimensions, plus token usage when the provider reports it. Never the vectors themselves,
    /// which would bloat the audit log with numbers nobody can read.
    /// </summary>
    private static string BuildResponseData(GeneratedEmbeddings<Embedding<float>> result)
    {
        var dimensions = result.Select(e => e.Vector.Length).Distinct().ToList();

        return JsonSerializer.Serialize(
            new
            {
                ModelId = result.Select(e => e.ModelId).FirstOrDefault(id => !string.IsNullOrEmpty(id)),
                result.Count,
                // Almost always one size; a list only if the provider returned mixed sizes.
                Dimensions = dimensions.Count == 1 ? (object)dimensions[0] : dimensions,
                Usage = result.Usage is null
                    ? null
                    : new { result.Usage.InputTokenCount, result.Usage.TotalTokenCount },
            },
            s_jsonOptions);
    }
}
