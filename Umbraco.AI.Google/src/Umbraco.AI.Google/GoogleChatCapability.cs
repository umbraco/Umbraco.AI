using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Providers;
using Umbraco.AI.Extensions;

namespace Umbraco.AI.Google;

/// <summary>
/// AI chat capability for Google provider.
/// </summary>
public partial class GoogleChatCapability(GoogleProvider provider) : AIChatCapabilityBase<GoogleProviderSettings>(provider)
{
    private new GoogleProvider Provider => (GoogleProvider)base.Provider;

    /// <summary>
    /// Pattern that matches Gemini chat models (flash, pro variants).
    /// </summary>
    [GeneratedRegex(@"^gemini-.*\b(flash|pro)\b", RegexOptions.IgnoreCase)]
    private static partial Regex IncludePattern();

    /// <summary>
    /// Pattern that excludes non-chat variants (image generation, TTS, audio, computer-use).
    /// </summary>
    [GeneratedRegex(@"image|tts|audio|computer-use", RegexOptions.IgnoreCase)]
    private static partial Regex ExcludePattern();

    /// <summary>
    /// Pattern that matches Gemini 1.5 and later, which read PDFs natively. Gemini 1.0 (gemini-pro,
    /// gemini-1.0-pro) is text-only and does not match.
    /// </summary>
    [GeneratedRegex(@"^gemini-(1\.5|[2-9](\.\d+)?)-", RegexOptions.IgnoreCase)]
    private static partial Regex PdfInputPattern();

    /// <inheritdoc />
    protected override async Task<IReadOnlyList<AIModelDescriptor>> GetModelsAsync(
        GoogleProviderSettings settings,
        CancellationToken cancellationToken = default)
    {
        var allModels = await Provider.GetAvailableModelIdsAsync(settings, cancellationToken);

        return allModels
            .Where(IsChatModel)
            .Select(id => new AIModelDescriptor(
                new AIModelRef(Provider.Id, id),
                GoogleModelUtilities.FormatDisplayName(id)))
            .ToList();
    }

    /// <inheritdoc />
    protected override async Task<IChatClient> CreateClientAsync(
        GoogleProviderSettings settings,
        string? modelId,
        CancellationToken cancellationToken = default)
    {
        if (modelId is null)
        {
            modelId = await ResolveDefaultModelAsync(settings, cancellationToken);
        }

        if (modelId is null)
        {
            throw new InvalidOperationException(
                "No Google chat models are available. " +
                "Check API credentials, network connectivity, and that the Google API returns available models.");
        }

        return GoogleProvider.CreateGoogleClient(settings).AsIChatClient(modelId);
    }

    /// <summary>
    /// Resolves the default chat model by querying the API for the latest flash model.
    /// </summary>
    private async Task<string?> ResolveDefaultModelAsync(
        GoogleProviderSettings settings,
        CancellationToken cancellationToken)
    {
        var allModels = await Provider.GetAvailableModelIdsAsync(settings, cancellationToken);

        // Prefer stable flash models, then fall back to any chat-capable gemini model
        return allModels
            .Where(IsChatModel)
            .OrderByDescending(id => id.Contains("flash", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(id => !id.Contains("preview", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(id => id)
            .FirstOrDefault();
    }

    /// <inheritdoc />
    /// <remarks>
    /// Declares <c>Pdf = true</c> for Gemini 1.5 and later chat models, so core sends a PDF through as a
    /// file part instead of converting it to text. Google's models list reports no input modalities, so
    /// this is decided by ID pattern. It is a positive list and fails safe: Gemini 1.0, unrecognised
    /// models and the variants <see cref="IsChatModel"/> excludes (image, TTS, audio, computer-use) stay
    /// undeclared and get text.
    /// </remarks>
    public override AIModelInputSupport GetInputSupport(string modelId)
        => IsChatModel(modelId) && PdfInputPattern().IsMatch(modelId)
            ? new AIModelInputSupport { Pdf = true }
            : AIModelInputSupport.Default;

    private static bool IsChatModel(string modelId)
        => IncludePattern().IsMatch(modelId)
           && !ExcludePattern().IsMatch(modelId);
}
