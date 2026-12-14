using Umbraco.AI.Prompt.Core.Prompts;

namespace Umbraco.AI.Prompt.Web.Api.Management.Prompt.Models;

/// <summary>
/// Response model for a prompt.
/// </summary>
public class PromptResponseModel
{
    /// <summary>
    /// The unique identifier.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The unique alias.
    /// </summary>
    public string Alias { get; set; } = string.Empty;

    /// <summary>
    /// The display name.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Optional description.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// The prompt instructions.
    /// </summary>
    public string Instructions { get; set; } = string.Empty;

    /// <summary>
    /// Whether the instructions use the selected text (<c>{{selection}}</c>), so the prompt
    /// only makes sense when the user has selected something. Computed from <see cref="Instructions"/>.
    /// </summary>
    public bool RequiresSelection { get; set; }

    /// <summary>
    /// Optional linked profile ID.
    /// </summary>
    public Guid? ProfileId { get; set; }

    /// <summary>
    /// Context IDs for AI context injection.
    /// </summary>
    public IEnumerable<Guid> ContextIds { get; set; } = [];

    /// <summary>
    /// Knowledge set IDs the prompt can look up.
    /// </summary>
    public IEnumerable<string> KnowledgeSetIds { get; set; } = [];

    /// <summary>
    /// Guardrail IDs for safety and compliance checks.
    /// </summary>
    public IEnumerable<Guid> GuardrailIds { get; set; } = [];

    /// <summary>
    /// Tags for categorization.
    /// </summary>
    public IEnumerable<string> Tags { get; set; } = [];

    /// <summary>
    /// Keys of the user groups allowed to use this prompt. Empty means everyone.
    /// </summary>
    public IEnumerable<Guid> AllowedUserGroupIds { get; set; } = [];

    /// <summary>
    /// Whether the prompt is active.
    /// </summary>
    public bool IsActive { get; set; }

    /// <summary>
    /// Determines where this prompt is displayed.
    /// </summary>
    public AIPromptDisplayMode DisplayMode { get; set; }

    /// <summary>
    /// Scope configuration defining where this prompt can run.
    /// Null means the prompt is not allowed anywhere.
    /// </summary>
    public ScopeModel? Scope { get; set; }

    /// <summary>
    /// Whether to include the full entity context as a system message during prompt execution.
    /// </summary>
    public bool IncludeEntityContext { get; set; }

    /// <summary>
    /// Whether the signed-in user's personal context is added to this prompt's runs.
    /// </summary>
    public bool IncludePersonalContext { get; set; }

    /// <summary>
    /// The number of result options the AI should generate.
    /// </summary>
    public int OptionCount { get; set; }

    /// <summary>
    /// Creation timestamp.
    /// </summary>
    public DateTime DateCreated { get; set; }

    /// <summary>
    /// Last modification timestamp.
    /// </summary>
    public DateTime DateModified { get; set; }

    /// <summary>
    /// The current version number of the entity.
    /// </summary>
    public int Version { get; set; }
}
