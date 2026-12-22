using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenAI.Responses;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.Providers;
using Umbraco.AI.Core.RuntimeContext;
using Umbraco.AI.Extensions;
using Umbraco.Cms.Core.DependencyInjection;

#pragma warning disable OPENAI001 // OpenAI Responses API (reasoning options) is experimental in the SDK

namespace Umbraco.AI.OpenAI;

/// <summary>
/// AI chat capability for OpenAI provider.
/// </summary>
public class OpenAIChatCapability(
    OpenAIProvider provider,
    ILogger<OpenAIChatCapability>? logger)
    : AIChatCapabilityBase<OpenAIProviderSettings, OpenAIChatCapabilitySettings>(provider)
{
    /// <summary>
    /// Initializes a new instance without a logger.
    /// </summary>
    /// <remarks>
    /// Retained so adding the logger parameter stays binary compatible. An optional parameter would not
    /// achieve that — the compiler emits a single constructor and bakes the default in at each call site,
    /// so assemblies compiled against the previous signature would fail to bind.
    /// <para>
    /// The logger is resolved through the service locator, following the same approach as
    /// <c>AIGuardrailEvaluatorBase</c>, so a consumer still on this signature gets real logging rather than
    /// none. Null-conditional because the locator is unset before startup and in unit tests, and logging is
    /// optional here — unlike the required services that pattern usually resolves.
    /// </para>
    /// </remarks>
    [Obsolete("Use the constructor that accepts a logger. Will be removed in v20.")]
    public OpenAIChatCapability(OpenAIProvider provider)
        : this(provider, StaticServiceProvider.Instance?.GetService<ILogger<OpenAIChatCapability>>())
    {
    }

    private const string DefaultChatModel = "gpt-6-luna";

    /// <inheritdoc />
    protected override string? DefaultModelId => DefaultChatModel;

    private new OpenAIProvider Provider => (OpenAIProvider)base.Provider;

    /// <summary>
    /// Patterns that match chat/completion models.
    /// </summary>
    private static readonly Regex[] IncludePatterns =
    [
        new(@"^gpt-", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^o1", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^o3", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^o4", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^chatgpt-", RegexOptions.IgnoreCase | RegexOptions.Compiled),
    ];

    /// <summary>
    /// Patterns to exclude from chat models (e.g., realtime, audio-only variants).
    /// </summary>
    private static readonly Regex[] ExcludePatterns =
    [
        new(@"-realtime", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^gpt-4o-transcribe", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^gpt-4o-mini-transcribe", RegexOptions.IgnoreCase | RegexOptions.Compiled),
    ];

    /// <inheritdoc />
    protected override async Task<IReadOnlyList<AIModelDescriptor>> GetModelsAsync(
        OpenAIProviderSettings settings,
        CancellationToken cancellationToken = default)
    {
        var allModels = await Provider.GetAvailableModelIdsAsync(settings, cancellationToken);

        return allModels
            .Where(IsChatModel)
            .Select(id => new AIModelDescriptor(
                new AIModelRef(Provider.Id, id),
                OpenAIModelUtilities.FormatDisplayName(id)))
            .ToList();
    }

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// Reasoning effort applies to the o-series, GPT-5 and GPT-6 Luna, so it is declared per model rather than
    /// per provider — otherwise the profile editor would offer it on a gpt-4o profile. The stable set
    /// here is the list of reasoning families, so the predicate is written as an allow-list and inverted
    /// into the declaration.
    /// </para>
    /// <para>
    /// Those same reasoning models reject the sampling parameters, so they are declared here too. The
    /// base strips whatever this declares, so one predicate drives both the editor and the request.
    /// </para>
    /// </remarks>
    public override AIModelSettingsSupport GetSettingsSupport(string modelId)
    {
        var supportsReasoningEffort = OpenAIModelUtilities.SupportsReasoningEffort(modelId);
        var supportsSampling = OpenAIModelUtilities.SupportsSamplingParameters(modelId);

        if (supportsReasoningEffort && supportsSampling)
        {
            return AIModelSettingsSupport.Default;
        }

        return new AIModelSettingsSupport
        {
            UnsupportedCapabilitySettings = supportsReasoningEffort
                ? []
                : [nameof(OpenAIChatCapabilitySettings.ReasoningEffort)],
            UnsupportedProfileSettings = supportsSampling
                ? []
                : AIProfileSettingKeys.Sampling,
        };
    }

    /// <inheritdoc />
    /// <remarks>
    /// Declares <c>Pdf = true</c> for models that take image input, so core sends a PDF through as a file
    /// part (the Responses API's <c>input_file</c>) instead of converting it to text. OpenAI's models list
    /// reports no capabilities, so this is decided by the ID pattern in
    /// <see cref="OpenAIModelUtilities.SupportsPdfInput"/>; any other model stays undeclared and gets text.
    /// </remarks>
    public override AIModelInputSupport GetInputSupport(string modelId)
        => OpenAIModelUtilities.SupportsPdfInput(modelId)
            ? new AIModelInputSupport { Pdf = true }
            : AIModelInputSupport.Default;

    /// <inheritdoc />
    [Experimental("OPENAI001")]
    protected override IChatClient CreateClient(OpenAIProviderSettings settings, string? modelId)
    {
        var resolvedModelId = modelId ?? DefaultChatModel;

        // The declaration above is enforced by the base, which wraps this client so the sampling
        // parameters are stripped for a model that rejects them no matter which caller assembled the
        // ChatOptions. See DeclaredSettingsChatClient.
        var inner = OpenAIProvider.CreateOpenAIClient(settings)
            .GetResponsesClient()
            .AsIChatClient(resolvedModelId);

        // Run statelessly (no server-side Responses storage) when the caller manages history itself,
        // so an attached ChatHistoryProvider stays the single source of truth. No-op otherwise.
        // Innermost, and it chains any existing RawRepresentationFactory, so the reasoning effort the
        // capability-settings decorator sets further out still reaches the request.
        var runtimeContextAccessor = StaticServiceProvider.Instance.GetRequiredService<IAIRuntimeContextAccessor>();
        var managed = new ClientManagedHistoryChatClient(inner, runtimeContextAccessor);

        return new OpenAIIncompleteResponseChatClient(managed);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Translates the profile's reasoning-effort setting into the Responses API's
    /// <see cref="ResponseReasoningOptions.ReasoningEffortLevel"/> via
    /// <see cref="ChatOptions.RawRepresentationFactory"/>. Any existing factory is preserved.
    /// Skipped entirely on models that do not accept a reasoning effort — the same predicate that drives
    /// <see cref="GetSettingsSupport"/> — so a profile carrying a stale value cannot fail the request.
    /// </remarks>
    protected override void ApplyCapabilitySettings(
        OpenAIChatCapabilitySettings capabilitySettings,
        string? modelId,
        ChatOptions options)
    {
        if (string.IsNullOrWhiteSpace(capabilitySettings.ReasoningEffort))
        {
            return;
        }

        var resolvedModelId = modelId ?? DefaultChatModel;
        if (!OpenAIModelUtilities.SupportsReasoningEffort(resolvedModelId))
        {
            return;
        }

        var isGpt6Luna = OpenAIModelUtilities.IsGpt6Luna(resolvedModelId);
        var supportsExtendedEffort = OpenAIModelUtilities.SupportsExtendedReasoningEffort(resolvedModelId);
        ResponseReasoningEffortLevel? effort = capabilitySettings.ReasoningEffort.Trim().ToLowerInvariant() switch
        {
            "none" => ResponseReasoningEffortLevel.None,
            // Preserve a legacy profile's low-effort intent when switching to Luna. OpenAI recommends
            // low when migrating from minimal; omitting it would silently select the medium default.
            "minimal" when isGpt6Luna => ResponseReasoningEffortLevel.Low,
            "minimal" => ResponseReasoningEffortLevel.Minimal,
            "low" => ResponseReasoningEffortLevel.Low,
            "medium" => ResponseReasoningEffortLevel.Medium,
            "high" => ResponseReasoningEffortLevel.High,
            // The SDK's extensible string enum can serialize newer levels without a dependency bump.
            "xhigh" when supportsExtendedEffort => new ResponseReasoningEffortLevel("xhigh"),
            "max" when supportsExtendedEffort => new ResponseReasoningEffortLevel("max"),
            // The dropdown is shared: preserve a high-effort selection on other reasoning models
            // rather than dropping it and silently returning to the model's default effort.
            "xhigh" or "max" => ResponseReasoningEffortLevel.High,
            // Unrecognised values are skipped rather than sent.
            // Cast explicitly: otherwise the extensible enum's implicit string conversion can
            // turn the null arm into a constructor call with a null string and throw.
            _ => (ResponseReasoningEffortLevel?)null
        };

        if (effort is null)
        {
            return;
        }

        var previousFactory = options.RawRepresentationFactory;
        options.RawRepresentationFactory = client =>
        {
            var raw = previousFactory?.Invoke(client) as CreateResponseOptions ?? new CreateResponseOptions();
            raw.ReasoningOptions ??= new ResponseReasoningOptions();
            raw.ReasoningOptions.ReasoningEffortLevel = effort;
            return raw;
        };
    }

    private static bool IsChatModel(string modelId)
        => IncludePatterns.Any(p => p.IsMatch(modelId))
           && !ExcludePatterns.Any(p => p.IsMatch(modelId));
}
