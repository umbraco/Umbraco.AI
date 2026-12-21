using System.ComponentModel.DataAnnotations;
using Umbraco.AI.Web.Api.Management.Context.Models;

namespace Umbraco.AI.Web.Api.Management.PersonalContext.Models;

/// <summary>
/// Response model for the signed-in user's personal context.
/// </summary>
public class PersonalContextResponseModel
{
    /// <summary>
    /// The AI Contexts the user picked, in the user's order.
    /// </summary>
    [Required]
    public IReadOnlyList<Guid> ContextIds { get; set; } = [];

    /// <summary>
    /// The user's own resources.
    /// </summary>
    [Required]
    public IReadOnlyList<ContextResourceModel> Resources { get; set; } = [];

    /// <summary>
    /// Whether the site adds personal context to AI runs. Saved sets are returned either way.
    /// </summary>
    [Required]
    public bool PersonalContextEnabled { get; set; }
}
