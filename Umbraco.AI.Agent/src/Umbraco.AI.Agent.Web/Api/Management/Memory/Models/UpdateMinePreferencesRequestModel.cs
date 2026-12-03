using System.ComponentModel.DataAnnotations;

namespace Umbraco.AI.Agent.Web.Api.Management.Memory.Models;

/// <summary>
/// Request model for the signed-in user's memory preferences.
/// </summary>
public class UpdateMinePreferencesRequestModel
{
    /// <summary>
    /// Whether agents may remember things about the user.
    /// </summary>
    [Required]
    public bool AboutYouEnabled { get; set; }
}
