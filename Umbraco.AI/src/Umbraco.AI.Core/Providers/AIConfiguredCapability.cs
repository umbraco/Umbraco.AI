using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Decision;
using Umbraco.AI.Core.Extraction;
using Umbraco.AI.Core.Models;

#pragma warning disable MEAI001 // ISpeechToTextClient / IImageGenerator / IDecisionClient are experimental in M.E.AI
#pragma warning disable UMBRACOAI_IMAGEGEN // Wraps the experimental image-generation capability
#pragma warning disable UMBRACOAI_DECISION // Wraps the experimental decision capability
#pragma warning disable UMBRACOAI_EXTRACTION // Wraps the experimental extraction capability

namespace Umbraco.AI.Core.Providers;

/// <summary>
/// Decorator that wraps a chat capability with resolved settings.
/// </summary>
internal sealed class AIConfiguredChatCapability(IAIChatCapability inner, object settings) : IAIConfiguredChatCapability
{
    /// <inheritdoc />
    public AICapability Kind => inner.Kind;

    /// <inheritdoc />
    public Task<IChatClient> CreateClientAsync(string? modelId = null, CancellationToken cancellationToken = default)
        => inner.CreateClientAsync(settings, modelId, cancellationToken);

    /// <inheritdoc />
    public Task<IChatClient> CreateClientAsync(object? capabilitySettings, string? modelId, CancellationToken cancellationToken)
        => inner.CreateClientAsync(settings, capabilitySettings, modelId, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<AIModelDescriptor>> GetModelsAsync(CancellationToken cancellationToken = default)
        => inner.GetModelsAsync(settings, cancellationToken);
}

/// <summary>
/// Decorator that wraps an embedding capability with resolved settings.
/// </summary>
internal sealed class AIConfiguredEmbeddingCapability(IAIEmbeddingCapability inner, object settings)
    : IAIConfiguredEmbeddingCapability
{
    /// <inheritdoc />
    public AICapability Kind => inner.Kind;

    /// <inheritdoc />
    public Task<IEmbeddingGenerator<string, Embedding<float>>> CreateGeneratorAsync(string? modelId = null, CancellationToken cancellationToken = default)
         => inner.CreateGeneratorAsync(settings, modelId, cancellationToken);

    /// <inheritdoc />
    public Task<IEmbeddingGenerator<string, Embedding<float>>> CreateGeneratorAsync(
        object? capabilitySettings,
        string? modelId,
        CancellationToken cancellationToken)
        => inner.CreateGeneratorAsync(settings, capabilitySettings, modelId, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<AIModelDescriptor>> GetModelsAsync(CancellationToken cancellationToken = default)
        => inner.GetModelsAsync(settings, cancellationToken);
}

/// <summary>
/// Decorator that wraps a speech-to-text capability with resolved settings.
/// </summary>
internal sealed class AIConfiguredSpeechToTextCapability(IAISpeechToTextCapability inner, object settings)
    : IAIConfiguredSpeechToTextCapability
{
    /// <inheritdoc />
    public AICapability Kind => inner.Kind;

    /// <inheritdoc />
    public Task<ISpeechToTextClient> CreateClientAsync(string? modelId = null, CancellationToken cancellationToken = default)
        => inner.CreateClientAsync(settings, modelId, cancellationToken);

    /// <inheritdoc />
    public Task<ISpeechToTextClient> CreateClientAsync(
        object? capabilitySettings,
        string? modelId,
        CancellationToken cancellationToken)
        => inner.CreateClientAsync(settings, capabilitySettings, modelId, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<AIModelDescriptor>> GetModelsAsync(CancellationToken cancellationToken = default)
        => inner.GetModelsAsync(settings, cancellationToken);
}

/// <summary>
/// Decorator that wraps a decision capability with resolved settings.
/// </summary>
internal sealed class AIConfiguredDecisionCapability(IAIDecisionCapability inner, object settings)
    : IAIConfiguredDecisionCapability
{
    /// <inheritdoc />
    public AICapability Kind => inner.Kind;

    /// <inheritdoc />
    public Task<IDecisionClient> CreateClientAsync(string? modelId = null, CancellationToken cancellationToken = default)
        => inner.CreateClientAsync(settings, modelId, cancellationToken);

    /// <inheritdoc />
    public Task<IDecisionClient> CreateClientAsync(
        object? capabilitySettings,
        string? modelId,
        CancellationToken cancellationToken)
        => inner.CreateClientAsync(settings, capabilitySettings, modelId, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<AIModelDescriptor>> GetModelsAsync(CancellationToken cancellationToken = default)
        => inner.GetModelsAsync(settings, cancellationToken);
}

/// <summary>
/// Decorator that wraps an extraction capability with resolved settings.
/// </summary>
internal sealed class AIConfiguredExtractionCapability(IAIExtractionCapability inner, object settings)
    : IAIConfiguredExtractionCapability
{
    /// <inheritdoc />
    public AICapability Kind => inner.Kind;

    /// <inheritdoc />
    public Task<IAIExtractionClient> CreateClientAsync(string? modelId = null, CancellationToken cancellationToken = default)
        => inner.CreateClientAsync(settings, modelId, cancellationToken);

    /// <inheritdoc />
    public Task<IAIExtractionClient> CreateClientAsync(
        object? capabilitySettings,
        string? modelId,
        CancellationToken cancellationToken)
        => inner.CreateClientAsync(settings, capabilitySettings, modelId, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<AIModelDescriptor>> GetModelsAsync(CancellationToken cancellationToken = default)
        => inner.GetModelsAsync(settings, cancellationToken);
}

/// <summary>
/// Decorator that wraps an image-generation capability with resolved settings.
/// </summary>
internal sealed class AIConfiguredImageGeneratorCapability(IAIImageGeneratorCapability inner, object settings)
    : IAIConfiguredImageGeneratorCapability
{
    /// <inheritdoc />
    public AICapability Kind => inner.Kind;

    /// <inheritdoc />
    public Task<IImageGenerator> CreateGeneratorAsync(string? modelId = null, CancellationToken cancellationToken = default)
        => inner.CreateGeneratorAsync(settings, modelId, cancellationToken);

    /// <inheritdoc />
    public Task<IImageGenerator> CreateGeneratorAsync(
        object? capabilitySettings,
        string? modelId,
        CancellationToken cancellationToken)
        => inner.CreateGeneratorAsync(settings, capabilitySettings, modelId, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<AIModelDescriptor>> GetModelsAsync(CancellationToken cancellationToken = default)
        => inner.GetModelsAsync(settings, cancellationToken);
}
