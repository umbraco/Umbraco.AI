using System.ComponentModel.DataAnnotations;

namespace Umbraco.AI.Agent.Web.Api.Management.Memory.Models;

/// <summary>
/// The signed-in user's own memory layers, and the site settings that shape them.
/// </summary>
public class MineMemoryResponseModel
{
    /// <summary>
    /// The user's "about you" memories.
    /// </summary>
    [Required]
    public IReadOnlyList<MemoryResponseModel> AboutYou { get; set; } = [];

    /// <summary>
    /// The user's memories per agent. Only agents the user has memories with are listed.
    /// </summary>
    [Required]
    public IReadOnlyList<MineAgentMemoryResponseModel> Agents { get; set; } = [];

    /// <summary>
    /// The user's personal switch, after the site policy.
    /// </summary>
    [Required]
    public bool AboutYouEnabled { get; set; }

    /// <summary>
    /// The site's Agent Memory switch.
    /// </summary>
    [Required]
    public bool SiteMemoryEnabled { get; set; }

    /// <summary>
    /// The site's personal memory policy: <c>allowed</c>, <c>optIn</c> or <c>notAllowed</c>.
    /// </summary>
    [Required]
    public string PersonalMemoryPolicy { get; set; } = string.Empty;
}
