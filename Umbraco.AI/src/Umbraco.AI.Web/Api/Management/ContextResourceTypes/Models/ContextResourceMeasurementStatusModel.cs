using System.Text.Json.Serialization;

namespace Umbraco.AI.Web.Api.Management.ContextResourceTypes.Models;

/// <summary>
/// The outcome of measuring a context resource.
/// </summary>
public enum ContextResourceMeasurementStatusModel
{
    /// <summary>The resource was read and holds text.</summary>
    [JsonStringEnumMemberName("ok")]
    Ok = 0,

    /// <summary>The resource was read but holds no text.</summary>
    [JsonStringEnumMemberName("empty")]
    Empty = 1,

    /// <summary>The resource's source has no text reader.</summary>
    [JsonStringEnumMemberName("unsupported")]
    Unsupported = 2,

    /// <summary>The resource could not be resolved, for example nothing is picked or the user may not read it.</summary>
    [JsonStringEnumMemberName("unavailable")]
    Unavailable = 3,

    /// <summary>The resource's source is over the size limit and was not read.</summary>
    [JsonStringEnumMemberName("tooLarge")]
    TooLarge = 4,

    /// <summary>The resource's source could not be read.</summary>
    [JsonStringEnumMemberName("failed")]
    Failed = 5,
}
