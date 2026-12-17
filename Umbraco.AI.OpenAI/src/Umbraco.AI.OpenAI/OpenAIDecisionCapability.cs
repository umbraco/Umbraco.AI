#pragma warning disable UMBRACOAI_DECISION // Implements the experimental Umbraco.AI decision capability
#pragma warning disable MEAI001 // M.E.AI's decision types are experimental
#pragma warning disable OPENAI001 // The OpenAI SDK's decisions client is experimental

using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

using Microsoft.Extensions.AI;

using Umbraco.AI.Core.Decision;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Providers;
using Umbraco.AI.Extensions;

namespace Umbraco.AI.OpenAI;

/// <summary>
/// AI decision capability for the OpenAI provider.
/// </summary>
/// <remarks>
/// Experimental, gated by the <c>Umbraco:AI:Experimental:Decision</c> feature flag and the
/// <c>UMBRACOAI_DECISION</c> diagnostic. The client is M.E.AI's own OpenAI decision adapter, so there is
/// no conversion code here. OpenAI's model list does not say which models decide, so they are found by name.
/// </remarks>
[Experimental(AIDecisionDiagnostics.DiagnosticId)]
public class OpenAIDecisionCapability(OpenAIProvider provider)
    : AIDecisionCapabilityBase<OpenAIProviderSettings>(provider)
{
    private const string DefaultDecisionModel = "gpt-6-luna";

    /// <inheritdoc />
    protected override string? DefaultModelId => DefaultDecisionModel;

    private new OpenAIProvider Provider => (OpenAIProvider)base.Provider;

    /// <summary>
    /// Patterns that match decision models.
    /// </summary>
    private static readonly Regex[] IncludePatterns =
    [
        new(@"^gpt-6-luna", RegexOptions.IgnoreCase | RegexOptions.Compiled),
    ];

    /// <inheritdoc />
    protected override async Task<IReadOnlyList<AIModelDescriptor>> GetModelsAsync(
        OpenAIProviderSettings settings,
        CancellationToken cancellationToken = default)
    {
        var allModels = await Provider.GetAvailableModelIdsAsync(settings, cancellationToken);

        return allModels
            .Where(IsDecisionModel)
            .Select(id => new AIModelDescriptor(
                new AIModelRef(Provider.Id, id),
                OpenAIModelUtilities.FormatDisplayName(id)))
            .ToList();
    }

    /// <inheritdoc />
    protected override Task<IDecisionClient> CreateClientAsync(
        OpenAIProviderSettings settings,
        string? modelId,
        CancellationToken cancellationToken = default)
        => Task.FromResult(
            OpenAIProvider.CreateOpenAIClient(settings)
                .GetDecisionsClient()
                .AsIDecisionClient(modelId ?? DefaultDecisionModel));

    private static bool IsDecisionModel(string modelId)
        => IncludePatterns.Any(p => p.IsMatch(modelId));
}
