using System.ComponentModel.DataAnnotations;

using Umbraco.AI.Web.Api.Management.Common.Models;
using Umbraco.AI.Web.Api.Management.Provider.Models;

namespace Umbraco.AI.Web.Api.Management.ContextResourceTypes.Models;

/// <summary>
/// Response model for a context resource type.
/// </summary>
public class ContextResourceTypeResponseModel
{
    /// <summary>
    /// The unique identifier of the resource type (e.g., "text", "brand-voice").
    /// </summary>
    public required string Id { get; set; }

    /// <summary>
    /// The display name for the resource type.
    /// </summary>
    public required string Name { get; set; }

    /// <summary>
    /// The description of the resource type.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// The icon alias for the resource type.
    /// </summary>
    public string? Icon { get; set; }

    /// <summary>
    /// The injection mode a new resource of this type starts with ("Always" or "OnDemand"), matching
    /// the <c>injectionMode</c> values on a context resource.
    /// </summary>
    [Required]
    public string DefaultInjectionMode { get; set; } = "Always";

    /// <summary>
    /// The settings schema for this resource type, describing the fields configurable by the user.
    /// </summary>
    public EditableModelSchemaModel? SettingsSchema { get; set; }
}
