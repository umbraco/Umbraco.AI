using System.Text.Json;
using System.Text.Json.Serialization;
using Umbraco.AI.Core.Serialization;

namespace Umbraco.AI.Core;

/// <summary>
/// Constants for Umbraco.AI.
/// </summary>
public static class Constants
{
    /// <summary>
    /// Default JSON serializer options for Umbraco.AI.
    /// </summary>
    public static JsonSerializerOptions DefaultJsonSerializerOptions = new()
    {
        DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
        Converters =
        {
            new JsonStringEnumConverter(),
            new JsonStringTypeConverter()
        }
    };

    /// <summary>
    /// Section constants for Umbraco.AI. These can be used for checking the current section in Umbraco backoffice or for storing section information in metadata, etc.
    /// </summary>
    public static class Sections
    {
        /// <summary>
        /// Section alias for Umbraco.AI.
        /// </summary>
        public const string AI = "ai";
    }

    /// <summary>
    /// Property editor constants for Umbraco.AI.
    /// </summary>
    internal static class PropertyEditors
    {
        /// <summary>
        /// Property editor aliases.
        /// </summary>
        internal static class Aliases
        {
            /// <summary>
            /// Alias for the AI Context Picker property editor.
            /// </summary>
            public const string ContextPicker = "Uai.ContextPicker";
        }
    }

    /// <summary>
    /// Well-known feature type values used in runtime context for telemetry, audit, and analytics.
    /// </summary>
    public static class FeatureTypes
    {
        /// <summary>
        /// Feature type for inline chat executions via <see cref="Chat.IAIChatService.GetChatResponseAsync"/>.
        /// </summary>
        public const string InlineChat = "inline-chat";

        /// <summary>
        /// Feature type for inline agent executions.
        /// </summary>
        public const string InlineAgent = "inline-agent";

        /// <summary>
        /// Feature type for inline speech-to-text executions via <see cref="SpeechToText.IAISpeechToTextService.TranscribeAsync"/>.
        /// </summary>
        public const string InlineSpeechToText = "inline-speech-to-text";

        /// <summary>
        /// Feature type for inline embedding executions via <see cref="Embeddings.IAIEmbeddingService.GenerateEmbeddingsAsync"/>.
        /// </summary>
        public const string InlineEmbedding = "inline-embedding";

        /// <summary>
        /// Feature type for inline image-generation executions via <see cref="ImageGeneration.IAIImageGenerationService.GenerateImagesAsync"/>.
        /// </summary>
        public const string InlineImageGeneration = "inline-image-generation";

        /// <summary>
        /// Feature type for inline decision executions via <see cref="Decision.IAIDecisionClientFactory"/>-built clients.
        /// </summary>
        public const string InlineDecision = "inline-decision";

        /// <summary>
        /// Feature type for inline extraction executions via <see cref="Extraction.IAIExtractionClientFactory"/>-built clients.
        /// </summary>
        public const string InlineExtraction = "inline-extraction";
    }

    /// <summary>
    /// Keys for metadata in metadata collections.
    /// </summary>
    public static class ContextKeys
    {
        /// <summary>
        /// Key for profile ID in metadata collections.
        /// </summary>
        public const string ProfileId = "Umbraco.AI.ProfileId";

        /// <summary>
        /// Key for profile alias in metadata collections.
        /// </summary>
        public const string ProfileAlias = "Umbraco.AI.ProfileAlias";

        /// <summary>
        /// Key for provider ID in metadata collections.
        /// </summary>
        public const string ProviderId = "Umbraco.AI.ProviderId";

        /// <summary>
        /// Key for model ID in metadata collections.
        /// </summary>
        public const string ModelId = "Umbraco.AI.ModelId";

        /// <summary>
        /// Key for feature ID in metadata collections.
        /// </summary>
        public const string FeatureId = "Umbraco.AI.FeatureId";

        /// <summary>
        /// Key for feature alias in metadata collections.
        /// </summary>
        public const string FeatureAlias = "Umbraco.AI.FeatureAlias";

        /// <summary>
        /// Key for feature type in metadata collections.
        /// </summary>
        public const string FeatureType = "Umbraco.AI.FeatureType";

        /// <summary>
        /// Key for profile version in metadata collections.
        /// </summary>
        public const string ProfileVersion = "Umbraco.AI.ProfileVersion";

        /// <summary>
        /// Key for the system prompt of the chat profile handling the current call.
        /// Null when the profile has none.
        /// </summary>
        public const string ProfileSystemPrompt = "Umbraco.AI.ProfileSystemPrompt";

        /// <summary>
        /// Key for feature version in metadata collections.
        /// </summary>
        public const string FeatureVersion = "Umbraco.AI.FeatureVersion";

        /// <summary>
        /// Key for entity ID in metadata collections.
        /// </summary>
        public const string EntityId = "Umbraco.AI.EntityId";

        /// <summary>
        /// Key for entity type in metadata collections.
        /// </summary>
        public const string EntityType = "Umbraco.AI.EntityType";

        /// <summary>
        /// Key for section pathname in metadata collections.
        /// </summary>
        /// <example>"content", "media", "settings"</example>
        public const string Section = "Umbraco.AI.Section";

        /// <summary>
        /// Key for log keys in metadata collections.
        /// </summary>
        public const string LogKeys = "Umbraco.AI.LogKeys";

        /// <summary>
        /// Key for <see cref="EntityAdapter.AISerializedEntity"/> data.
        /// </summary>
        public const string SerializedEntity = "Umbraco.AI.SerializedEntity";

        /// <summary>
        /// Key for serialized element data (e.g., a block within a document).
        /// Stored as <see cref="EntityAdapter.AISerializedEntity"/>.
        /// </summary>
        public const string SerializedElement = "Umbraco.AI.SerializedElement";

        /// <summary>
        /// Key for element ID in metadata collections.
        /// Set when editing a block element within an entity.
        /// </summary>
        public const string ElementId = "Umbraco.AI.ElementId";

        /// <summary>
        /// Key for element type in metadata collections.
        /// Set when editing a block element within an entity. Example: "block".
        /// </summary>
        public const string ElementType = "Umbraco.AI.ElementType";

        /// <summary>
        /// Key for the parent entity unique identifier (as Guid).
        /// Set when creating a new entity under a parent.
        /// </summary>
        public const string ParentEntityId = "Umbraco.AI.ParentEntityId";

        /// <summary>
        /// Key indicating that the current execution is a guardrail evaluation call.
        /// Used to prevent infinite recursion when the LLM guardrail evaluator calls the chat service.
        /// </summary>
        public const string IsGuardrailEvaluation = "Umbraco.AI.IsGuardrailEvaluation";

        /// <summary>
        /// Key for guardrail IDs override in runtime context.
        /// When set, the guardrail resolution system uses only these IDs, suppressing guardrails
        /// configured on the profile, prompt, or agent.
        /// Used by the inline chat/agent builders and by the test execution system.
        /// </summary>
        public const string GuardrailIdsOverride = "Umbraco.AI.GuardrailIdsOverride";

        /// <summary>
        /// Key for additional guardrail IDs in runtime context.
        /// When set, these IDs are resolved and appended to guardrails configured on the profile, prompt,
        /// or agent (order: sources first, then additional, deduplicated). Used by the inline chat/agent
        /// builders to extend rather than replace the default guardrails.
        /// </summary>
        public const string AdditionalGuardrailIds = "Umbraco.AI.AdditionalGuardrailIds";

        /// <summary>
        /// Key for chat options override in runtime context.
        /// When set, the <see cref="Chat.AIChatOptionsOverrideChatMiddleware"/> merges these options
        /// into the call's options (override values take precedence).
        /// Used by inline agent and inline chat builders to pass ChatOptions through the middleware pipeline.
        /// </summary>
        public const string ChatOptionsOverride = "Umbraco.AI.ChatOptionsOverride";

        /// <summary>
        /// Key for context IDs override in runtime context.
        /// When set, <see cref="Contexts.Resolvers.ProfileContextResolver"/> uses these IDs instead of
        /// the context IDs configured on the profile. Used by the inline chat builder to attach specific
        /// <see cref="Models.AIContext"/> entries per-call.
        /// </summary>
        public const string ContextIdsOverride = "Umbraco.AI.ContextIdsOverride";

        /// <summary>
        /// Key for additional context IDs in runtime context.
        /// When set, <see cref="Contexts.Resolvers.ProfileContextResolver"/> appends these IDs to the ones
        /// configured on the profile (order: profile contexts first, then additional). Used by the inline
        /// chat builder to extend rather than replace the profile's configured contexts.
        /// </summary>
        public const string AdditionalContextIds = "Umbraco.AI.AdditionalContextIds";

        /// <summary>
        /// Key for the knowledge set IDs assigned to the entity being run, in runtime context.
        /// Set by the agent and prompt services from the agent's or prompt's configured knowledge sets.
        /// <see cref="Contexts.KnowledgeSets.KnowledgeSetContextResolver"/> emits only these sets; when
        /// neither this key nor <see cref="KnowledgeSetIdsOverride"/> is set, no knowledge is emitted.
        /// </summary>
        public const string KnowledgeSetIds = "Umbraco.AI.KnowledgeSetIds";

        /// <summary>
        /// Key for knowledge set IDs override in runtime context.
        /// When set, <see cref="Contexts.KnowledgeSets.KnowledgeSetContextResolver"/> uses these IDs instead
        /// of <see cref="KnowledgeSetIds"/> (full replace; an empty list means no knowledge). Set from
        /// execution options and the inline agent builder's <c>SetKnowledgeSets</c>.
        /// </summary>
        public const string KnowledgeSetIdsOverride = "Umbraco.AI.KnowledgeSetIdsOverride";

        /// <summary>
        /// Key for ad-hoc resolved resources in runtime context.
        /// When set to an <see cref="System.Collections.Generic.IReadOnlyList{T}"/> of
        /// <see cref="Contexts.Resolvers.AIContextResolverResource"/>, the
        /// <see cref="Contexts.Resolvers.AdditionalResourcesContextResolver"/> contributes them to
        /// resolution without them belonging to any persisted <see cref="Models.AIContext"/>. Used by
        /// callers that own resources directly (e.g. a Copilot Workspace project's attached resources).
        /// </summary>
        public const string AdditionalResources = "Umbraco.AI.AdditionalResources";

        /// <summary>
        /// Key (bool) signalling that the caller manages chat history itself (e.g. a persisted-conversation
        /// surface with its own store), so providers must NOT use service-side conversation storage.
        /// Provider-agnostic: providers that can persist history server-side (e.g. OpenAI's Responses API)
        /// honour this by running statelessly, keeping the caller's store the single source of truth.
        /// </summary>
        public const string ClientManagedChatHistory = "Umbraco.AI.ClientManagedChatHistory";

        /// <summary>
        /// Key (bool) set by a feature that wants the signed-in backoffice user's personal context
        /// (their picked contexts and own resources) added to the call. When absent or false,
        /// <see cref="Contexts.Resolvers.PersonalContextResolver"/> contributes nothing, so features
        /// that do not opt in are unchanged.
        /// </summary>
        public const string IncludePersonalContext = "Umbraco.AI.IncludePersonalContext";

        /// <summary>
        /// Key (bool) signalling that the run has no person attending it (for example an Automate
        /// action or a test run). When true, personal context and memory are left out even if
        /// <see cref="IncludePersonalContext"/> is set.
        /// </summary>
        public const string UnattendedRun = "Umbraco.AI.UnattendedRun";
    }

    /// <summary>
    /// Well-known keys a provider may add to <see cref="Microsoft.Extensions.AI.UsageDetails.AdditionalCounts"/>
    /// to report token counts that Microsoft.Extensions.AI has no first-class property for.
    /// </summary>
    /// <remarks>
    /// These are the channel between a provider and the analytics/audit layer, which is otherwise
    /// provider-agnostic: the provider translates its own vendor shape into one of these keys, and core
    /// persists whatever it finds. A provider that reports nothing simply leaves the count null.
    /// </remarks>
    public static class UsageCounts
    {
        /// <summary>
        /// The portion of the input tokens that was served from the provider's prompt cache rather than
        /// processed afresh, and so billed at a discount.
        /// </summary>
        /// <remarks>
        /// A subset of the reported input token count, not an addition to it — the input total stays the
        /// true total. Providers differ in how much they discount a cache read, so the split is stored and
        /// the weighting left to whoever presents or prices it.
        /// <para>
        /// Prefer <see cref="Microsoft.Extensions.AI.UsageDetails.CachedInputTokenCount"/>, which
        /// Microsoft.Extensions.AI defines for this and the OpenAI and Anthropic adapters already populate.
        /// This key is the fallback for a provider whose SDK leaves that property unset, and is read only
        /// when it is — see <c>UsageDetailsExtensions.GetCachedInputTokenCount</c>.
        /// </para>
        /// </remarks>
        public const string CachedInputTokens = "Umbraco.AI.CachedInputTokens";
    }
}
