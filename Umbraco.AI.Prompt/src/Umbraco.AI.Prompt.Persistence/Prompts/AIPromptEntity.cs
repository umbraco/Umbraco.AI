namespace Umbraco.AI.Prompt.Persistence.Prompts;

/// <summary>
/// EF Core entity for prompt storage.
/// </summary>
internal class AIPromptEntity
{
    /// <summary>
    /// Unique identifier.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Unique alias (URL-safe identifier).
    /// </summary>
    public string Alias { get; set; } = string.Empty;

    /// <summary>
    /// Display name.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Optional description.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// AIPrompt instructions template.
    /// </summary>
    public string Instructions { get; set; } = string.Empty;

    /// <summary>
    /// Optional linked profile ID (soft FK).
    /// </summary>
    public Guid? ProfileId { get; set; }

    /// <summary>
    /// JSON-serialized array of context IDs.
    /// </summary>
    public string? ContextIds { get; set; }

    /// <summary>
    /// JSON-serialized array of knowledge set IDs.
    /// </summary>
    public string? KnowledgeSetIds { get; set; }

    /// <summary>
    /// JSON-serialized array of guardrail IDs.
    /// </summary>
    public string? GuardrailIds { get; set; }

    /// <summary>
    /// JSON-serialized array of the user group keys allowed to use the prompt. Null or empty means everyone.
    /// </summary>
    public string? AllowedUserGroupIds { get; set; }

    /// <summary>
    /// Tags array serialized as a comma-separated string.
    /// </summary>
    public string? Tags { get; set; }

    /// <summary>
    /// Whether the prompt is active.
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Whether to include the full entity context as a system message during prompt execution.
    /// </summary>
    public bool IncludeEntityContext { get; set; } = true;

    /// <summary>
    /// Whether the signed-in user's personal context is added to the prompt's runs.
    /// </summary>
    public bool IncludePersonalContext { get; set; }

    /// <summary>
    /// The number of result options the AI should generate.
    /// </summary>
    public int OptionCount { get; set; } = 1;

    /// <summary>
    /// Display mode: 0 = PropertyAction, 1 = TipTapTool.
    /// </summary>
    public int DisplayMode { get; set; }

    /// <summary>
    /// JSON-serialized scope configuration.
    /// </summary>
    public string? Scope { get; set; }

    /// <summary>
    /// Creation timestamp.
    /// </summary>
    public DateTime DateCreated { get; set; }

    /// <summary>
    /// Last modification timestamp.
    /// </summary>
    public DateTime DateModified { get; set; }

    /// <summary>
    /// The key (GUID) of the user who created this prompt.
    /// </summary>
    public Guid? CreatedByUserId { get; set; }

    /// <summary>
    /// The key (GUID) of the user who last modified this prompt.
    /// </summary>
    public Guid? ModifiedByUserId { get; set; }

    /// <summary>
    /// Current version of the prompt.
    /// </summary>
    public int Version { get; set; } = 1;
}
