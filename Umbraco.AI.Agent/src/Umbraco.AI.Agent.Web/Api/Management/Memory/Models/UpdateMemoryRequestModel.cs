using System.ComponentModel.DataAnnotations;

namespace Umbraco.AI.Agent.Web.Api.Management.Memory.Models;

/// <summary>
/// Request model for editing a memory's text or end date.
/// </summary>
public class UpdateMemoryRequestModel
{
    /// <summary>
    /// The new text, at most 300 characters.
    /// </summary>
    [Required]
    public string Text { get; set; } = string.Empty;

    /// <summary>
    /// When the memory stops loading, or <c>null</c> for never.
    /// </summary>
    public DateTime? ExpiresAt { get; set; }
}
