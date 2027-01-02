namespace Umbraco.AI.Agent.Copilot.Workspace.Core.Sharing;

/// <summary>
/// What one invite email says. The phrases and footnote are fixed text of this package, written into the
/// email as they are; <see cref="ItemName"/> is user text.
/// </summary>
internal sealed record AIShareInvite
{
    public required Guid RecipientUserKey { get; init; }

    public required Guid SharedByUserKey { get; init; }

    /// <summary><c>conversation</c> or <c>project</c>: the route segment of the link, also used in logs.</summary>
    public required string ItemKind { get; init; }

    public required Guid ItemId { get; init; }

    public required string ItemName { get; init; }

    public required string EmailType { get; init; }

    /// <summary>Follows the sharer's name in the subject.</summary>
    public required string SubjectPhrase { get; init; }

    /// <summary>Follows the sharer's name in the first line of the body.</summary>
    public required string LeadPhrase { get; init; }

    public required string ButtonLabel { get; init; }

    public required string Footnote { get; init; }
}
