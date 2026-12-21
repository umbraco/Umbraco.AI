namespace Umbraco.AI.Web.Api.Management.ContextResourceTypes.Models;

/// <summary>
/// Request model for measuring a context resource, as the editor holds it.
/// </summary>
public class MeasureContextResourceRequestModel
{
    /// <summary>
    /// The resource's settings, in the shape of the resource type's settings schema.
    /// </summary>
    public object? Settings { get; set; }
}
