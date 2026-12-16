using System.ComponentModel.DataAnnotations;
using Umbraco.AI.Web.Api.Management.Context.Models;

namespace Umbraco.AI.Web.Api.Management.PersonalContext.Models;

/// <summary>
/// Request model that replaces the signed-in user's whole personal context.
/// </summary>
public class UpdatePersonalContextRequestModel
{
    /// <summary>
    /// The picked AI Context ids, in the user's order.
    /// </summary>
    [Required]
    public IReadOnlyList<Guid> ContextIds { get; set; } = [];

    /// <summary>
    /// The user's resources. A resource without an ID gets one.
    /// </summary>
    [Required]
    public IReadOnlyList<ContextResourceModel> Resources { get; set; } = [];
}
