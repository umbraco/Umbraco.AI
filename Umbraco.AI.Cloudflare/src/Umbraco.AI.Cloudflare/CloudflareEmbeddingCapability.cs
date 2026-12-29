using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Providers;
using Umbraco.AI.Extensions;

namespace Umbraco.AI.Cloudflare;

/// <summary>
/// AI embedding capability for Cloudflare Workers AI.
/// </summary>
/// <remarks>
/// Embeds through Workers AI's OpenAI-compatible Embeddings route (<c>{Endpoint}/accounts/{AccountId}/ai/v1</c>)
/// using the official OpenAI client, and lists models from Cloudflare's model search with the Text Embeddings task.
/// Cloudflare has no <c>/models</c> route on its OpenAI-compatible API, so the stock OpenAI provider can't populate a
/// model list against it.
/// </remarks>
public class CloudflareEmbeddingCapability(CloudflareProvider provider)
    : AIEmbeddingCapabilityBase<CloudflareProviderSettings>(provider)
{
    private const string DefaultEmbeddingModel = "@cf/baai/bge-m3";

    private new CloudflareProvider Provider => (CloudflareProvider)base.Provider;

    /// <inheritdoc />
    protected override string? DefaultModelId => DefaultEmbeddingModel;

    /// <inheritdoc />
    /// <remarks>
    /// Lists the account's Text Embeddings models. A failed lookup (wrong token, wrong account) throws with
    /// Cloudflare's own message, so "Test connection" reports why.
    /// </remarks>
    protected override async Task<IReadOnlyList<AIModelDescriptor>> GetModelsAsync(
        CloudflareProviderSettings settings,
        CancellationToken cancellationToken = default)
    {
        var modelIds = await Provider.GetEmbeddingModelIdsAsync(settings, cancellationToken);

        return modelIds
            .Select(id => new AIModelDescriptor(new AIModelRef(Provider.Id, id), CloudflareModelNames.FormatDisplayName(id)))
            .ToList();
    }

    /// <inheritdoc />
    /// <remarks>
    /// Workers AI embedding models have a fixed output size: the OpenAI-compatible route accepts a
    /// <c>dimensions</c> parameter but ignores it and still returns the model's full vector. A profile's Dimensions is
    /// therefore declared unsupported. The base hides the field in the profile editor and strips the value from any
    /// request that still carries one.
    /// </remarks>
    public override AIModelSettingsSupport GetSettingsSupport(string modelId)
        => new()
        {
            UnsupportedProfileSettings = [AIProfileSettingKeys.Dimensions],
        };

    /// <inheritdoc />
    protected override IEmbeddingGenerator<string, Embedding<float>> CreateGenerator(CloudflareProviderSettings settings, string? modelId)
    {
        CloudflareApi.ValidateSettings(settings);

        return CloudflareProvider.CreateOpenAIClient(settings, forEmbeddings: true)
            .GetEmbeddingClient(CloudflareApi.GetEmbeddingModelName(settings, modelId ?? DefaultEmbeddingModel))
            .AsIEmbeddingGenerator();
    }
}
