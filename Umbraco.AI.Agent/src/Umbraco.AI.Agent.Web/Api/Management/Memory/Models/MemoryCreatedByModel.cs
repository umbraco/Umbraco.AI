using System.ComponentModel.DataAnnotations;

namespace Umbraco.AI.Agent.Web.Api.Management.Memory.Models;

/// <summary>
/// The user who saved a memory.
/// </summary>
public class MemoryCreatedByModel
{
    /// <summary>
    /// The user's key.
    /// </summary>
    [Required]
    public Guid Key { get; set; }

    /// <summary>
    /// The user's name.
    /// </summary>
    [Required]
    public string Name { get; set; } = string.Empty;
}
