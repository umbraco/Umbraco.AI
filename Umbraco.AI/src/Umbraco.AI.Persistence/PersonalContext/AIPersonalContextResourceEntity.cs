namespace Umbraco.AI.Persistence.PersonalContext;

/// <summary>
/// EF Core entity for a resource in a user's personal context.
/// </summary>
internal class AIPersonalContextResourceEntity
{
    /// <summary>
    /// Unique identifier for the resource.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Foreign key to the owning personal context.
    /// </summary>
    public Guid UserKey { get; set; }

    /// <summary>
    /// The resource type identifier (e.g., "text").
    /// </summary>
    public string ResourceTypeId { get; set; } = string.Empty;

    /// <summary>
    /// Display name for the resource.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Optional description of the resource.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Sort order within the set.
    /// </summary>
    public int SortOrder { get; set; }

    /// <summary>
    /// JSON-serialized resource settings, with sensitive fields encrypted.
    /// </summary>
    public string Settings { get; set; } = string.Empty;

    /// <summary>
    /// Injection mode (0=Always, 1=OnDemand).
    /// </summary>
    public int InjectionMode { get; set; }

    /// <summary>
    /// Navigation property to the owning personal context.
    /// </summary>
    public AIPersonalContextEntity? PersonalContext { get; set; }
}
