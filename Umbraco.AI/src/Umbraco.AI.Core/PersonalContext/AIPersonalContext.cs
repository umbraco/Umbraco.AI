using Umbraco.AI.Core.Contexts;

namespace Umbraco.AI.Core.PersonalContext;

/// <summary>
/// A user's own AI Contexts and resources, read by every feature that loads personal context.
/// </summary>
public sealed class AIPersonalContext
{
    /// <summary>
    /// The key of the user who owns this set.
    /// </summary>
    public required Guid UserKey { get; init; }

    /// <summary>
    /// The AI Contexts the user picked, in the user's order.
    /// </summary>
    public IList<Guid> ContextIds { get; set; } = [];

    /// <summary>
    /// The user's own resources.
    /// </summary>
    public IList<AIContextResource> Resources { get; set; } = [];

    /// <summary>
    /// When the set was last saved.
    /// </summary>
    public DateTime DateModified { get; set; }
}
