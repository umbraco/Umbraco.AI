namespace Umbraco.AI.Persistence.PersonalContext;

/// <summary>
/// EF Core entity for a user's personal context. One row per user.
/// </summary>
internal class AIPersonalContextEntity
{
    /// <summary>
    /// The key of the user who owns the set. Primary key.
    /// </summary>
    public Guid UserKey { get; set; }

    /// <summary>
    /// JSON array of the picked context ids, in the user's order.
    /// </summary>
    public string ContextIds { get; set; } = "[]";

    /// <summary>
    /// Date and time when the set was last saved.
    /// </summary>
    public DateTime DateModified { get; set; }

    /// <summary>
    /// The user's resources.
    /// </summary>
    public ICollection<AIPersonalContextResourceEntity> Resources { get; set; } = [];
}
