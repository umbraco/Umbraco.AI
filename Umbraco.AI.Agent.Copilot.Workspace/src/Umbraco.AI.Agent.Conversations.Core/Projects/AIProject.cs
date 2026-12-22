using Umbraco.AI.Agent.Conversations.Core.Access;

namespace Umbraco.AI.Agent.Conversations.Core.Projects;

// AIAttachedResource lives in the parent namespace (shared with conversations).

/// <summary>
/// A project (domain model): a named container grouping conversations plus reusable context
/// attachments. A project has TWO distinct attachment mechanisms:
/// <list type="bullet">
/// <item><description><see cref="ContextIds"/> — references to existing <c>AIContext</c> entities.</description></item>
/// <item><description><see cref="Resources"/> — its own directly-attached resources.</description></item>
/// </list>
/// Projects are private per user for MVP.
/// </summary>
public sealed class AIProject
{
    /// <summary>Unique identifier.</summary>
    public Guid Id { get; set; }

    /// <summary>Display name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Optional description.</summary>
    public string? Description { get; set; }

    /// <summary>Optional custom instructions injected into every chat in the project.</summary>
    public string? Instructions { get; set; }

    /// <summary>The key (GUID) of the owning backoffice user.</summary>
    public Guid UserKey { get; set; }

    /// <summary>Referenced <c>AIContext</c> ids (the "attach a context" mechanism).</summary>
    public IList<Guid> ContextIds { get; set; } = [];

    /// <summary>
    /// Who attached each of <see cref="ContextIds"/>, keyed by context id. Maintained from the acting
    /// user, never taken from a caller's request. A context id with no entry counts as the owner's; an
    /// entry for an id not in <see cref="ContextIds"/> is ignored.
    /// </summary>
    public IDictionary<Guid, Guid> ContextAddedBy { get; set; } = new Dictionary<Guid, Guid>();

    /// <summary>Directly-attached resources (the "attach a direct resource" mechanism).</summary>
    public IList<AIAttachedResource> Resources { get; set; } = [];

    /// <summary>
    /// What the acting user can do with this project. Server-computed by the reads and writes that return a
    /// project, never stored or taken from a caller; <see cref="AIConversationAccessLevel.None"/> otherwise.
    /// </summary>
    public AIConversationAccessLevel Access { get; set; }

    /// <summary>
    /// Whether the project has at least one active (non-revoked) share. Server-computed by the reads that
    /// return a project; never stored or taken from a caller.
    /// </summary>
    public bool HasActiveShares { get; set; }

    /// <summary>Creation timestamp.</summary>
    public DateTime DateCreated { get; set; }

    /// <summary>Last modification timestamp.</summary>
    public DateTime DateModified { get; set; }

    /// <summary>Optimistic-concurrency / change version.</summary>
    public int Version { get; set; } = 1;
}
