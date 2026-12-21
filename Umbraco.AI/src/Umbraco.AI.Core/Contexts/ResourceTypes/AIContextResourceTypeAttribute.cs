namespace Umbraco.AI.Core.Contexts.ResourceTypes;

/// <summary>
/// Attribute to mark AI context resource type implementations for auto-discovery.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class AIContextResourceTypeAttribute : Attribute
{
    /// <summary>
    /// Gets the unique identifier of the resource type.
    /// </summary>
    public string Id { get; }

    /// <summary>
    /// Gets the display name of the resource type.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets or sets the description of the resource type for the UI.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Gets or sets the Umbraco icon alias for the UI.
    /// </summary>
    public string? Icon { get; set; }

    /// <summary>
    /// Gets or sets the injection mode a new resource of this type starts with in the UI.
    /// Defaults to <see cref="AIContextResourceInjectionMode.Always"/>.
    /// </summary>
    public AIContextResourceInjectionMode DefaultInjectionMode { get; set; } = AIContextResourceInjectionMode.Always;

    /// <summary>
    /// Initializes a new instance of the <see cref="AIContextResourceTypeAttribute"/> class.
    /// </summary>
    /// <param name="id">The unique identifier (e.g., "brand-voice", "text").</param>
    /// <param name="name">The display name (e.g., "Brand Voice", "Text").</param>
    public AIContextResourceTypeAttribute(string id, string name)
    {
        Id = id;
        Name = name;
    }
}
