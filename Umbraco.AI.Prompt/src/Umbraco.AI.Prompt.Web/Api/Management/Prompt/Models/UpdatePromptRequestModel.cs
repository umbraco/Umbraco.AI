using System.ComponentModel.DataAnnotations;
using Umbraco.AI.Prompt.Core.Prompts;

namespace Umbraco.AI.Prompt.Web.Api.Management.Prompt.Models;

/// <summary>
/// Request model for updating a prompt.
/// </summary>
public class UpdatePromptRequestModel
{
    /// <summary>
    /// The unique alias (URL-safe identifier).
    /// </summary>
    [Required]
    [StringLength(100, MinimumLength = 1)]
    [RegularExpression(@"^[a-zA-Z0-9_-]+$", ErrorMessage = "Alias must contain only letters, numbers, hyphens, and underscores.")]
    public required string Alias { get; init; }
    
    /// <summary>
    /// The display name.
    /// </summary>
    [Required]
    [StringLength(255, MinimumLength = 1)]
    public required string Name { get; init; }

    /// <summary>
    /// The prompt instructions.
    /// </summary>
    [Required]
    public required string Instructions { get; init; }

    /// <summary>
    /// Optional description.
    /// </summary>
    [StringLength(1000)]
    public string? Description { get; init; }

    /// <summary>
    /// Optional linked profile ID.
    /// </summary>
    public Guid? ProfileId { get; init; }

    /// <summary>
    /// Optional context IDs for AI context injection.
    /// </summary>
    public IEnumerable<Guid>? ContextIds { get; init; }

    /// <summary>
    /// Optional knowledge set IDs the prompt can look up. Knowledge sets are opt-in.
    /// </summary>
    public IEnumerable<string>? KnowledgeSetIds { get; init; }

    /// <summary>
    /// Optional guardrail IDs for safety and compliance checks.
    /// </summary>
    public IEnumerable<Guid>? GuardrailIds { get; init; }

    /// <summary>
    /// Optional tags for categorization.
    /// </summary>
    public IEnumerable<string>? Tags { get; init; }

    /// <summary>
    /// Keys of the user groups allowed to use this prompt. Missing keeps the prompt's current list; an empty array means everyone.
    /// </summary>
    public IEnumerable<Guid>? AllowedUserGroupIds { get; init; }

    /// <summary>
    /// Whether the prompt is active.
    /// </summary>
    public bool IsActive { get; init; } = true;

    /// <summary>
    /// Determines where this prompt is displayed: as a property action or as a TipTap toolbar tool.
    /// </summary>
    public AIPromptDisplayMode DisplayMode { get; init; } = AIPromptDisplayMode.PropertyAction;

    /// <summary>
    /// Optional scope configuration defining where this prompt can run.
    /// Null means the prompt is not allowed anywhere.
    /// </summary>
    public ScopeModel? Scope { get; init; }

    /// <summary>
    /// Whether to include the full entity context as a system message during prompt execution.
    /// </summary>
    public bool IncludeEntityContext { get; init; } = true;

    /// <summary>
    /// Whether the signed-in user's personal context is added to this prompt's runs.
    /// Omitting it keeps the stored value.
    /// </summary>
    public bool? IncludePersonalContext { get; init; }

    /// <summary>
    /// The number of result options the AI should generate.
    /// - 0 = Informational only
    /// - 1 = Single value (default)
    /// - 2+ = Multiple options
    /// </summary>
    public int OptionCount { get; init; } = 1;
}
