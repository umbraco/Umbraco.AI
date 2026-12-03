using System.ComponentModel.DataAnnotations;

namespace Umbraco.AI.Agent.Web.Api.Management.Memory.Models;

/// <summary>
/// Response model for one memory.
/// </summary>
public class MemoryResponseModel
{
    /// <summary>
    /// The unique identifier.
    /// </summary>
    [Required]
    public Guid Id { get; set; }

    /// <summary>
    /// The memory text.
    /// </summary>
    [Required]
    public string Text { get; set; } = string.Empty;

    /// <summary>
    /// The kind of space the memory lives in: <c>user</c>, <c>user-agent</c>, or a type another package owns.
    /// </summary>
    [Required]
    public string SpaceType { get; set; } = string.Empty;

    /// <summary>
    /// The key of what owns the space: a user key, project id or conversation id.
    /// </summary>
    [Required]
    public Guid SpaceKey { get; set; }

    /// <summary>
    /// The agent, set only for <c>user-agent</c> spaces.
    /// </summary>
    public Guid? AgentId { get; set; }

    /// <summary>
    /// <c>fact</c> or <c>lesson</c>.
    /// </summary>
    [Required]
    public string Kind { get; set; } = string.Empty;

    /// <summary>
    /// <c>active</c>, <c>held</c>, <c>forgotten</c> or <c>replaced</c>. Lists return active and held only.
    /// </summary>
    [Required]
    public string Status { get; set; } = string.Empty;

    /// <summary>
    /// When the memory stops loading, or <c>null</c> for never.
    /// </summary>
    public DateTime? ExpiresAt { get; set; }

    /// <summary>
    /// Why a held memory was held, for example <c>echoes-content</c>.
    /// </summary>
    public string? HoldReason { get; set; }

    /// <summary>
    /// The user who saved it, or <c>null</c> when that user was deleted.
    /// </summary>
    public MemoryCreatedByModel? CreatedBy { get; set; }

    /// <summary>
    /// When the memory was created.
    /// </summary>
    [Required]
    public DateTime DateCreated { get; set; }

    /// <summary>
    /// When the memory last changed.
    /// </summary>
    [Required]
    public DateTime DateModified { get; set; }

    /// <summary>
    /// Whether the signed-in user may edit, move or delete it.
    /// </summary>
    [Required]
    public bool CanEdit { get; set; }
}
