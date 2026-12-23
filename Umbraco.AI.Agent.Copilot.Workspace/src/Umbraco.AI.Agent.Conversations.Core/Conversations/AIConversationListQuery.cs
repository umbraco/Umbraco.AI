using Umbraco.Cms.Core;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// Which of a user's conversations to list, and in what order. It only ever narrows what they can already see.
/// </summary>
public sealed class AIConversationListQuery
{
    /// <summary>Only conversations in this project.</summary>
    public Guid? ProjectId { get; init; }

    // Only this conversation: one person's own row of it, as the list gives it.
    internal Guid? ConversationId { get; init; }

    /// <summary>Only conversations whose title or message content contains this, ignoring case.</summary>
    public string? Search { get; init; }

    /// <summary>
    /// Only conversations whose title contains this, ignoring case. Every character is matched as itself.
    /// </summary>
    public string? Filter { get; init; }

    /// <summary>Whether to include conversations archived for everyone, or by the acting user for themselves.</summary>
    public bool IncludeArchived { get; init; }

    /// <summary>Only conversations the acting user started, or has been handed.</summary>
    public bool StartedByMe { get; init; }

    /// <summary>What to sort by.</summary>
    public AIConversationOrderBy OrderBy { get; init; }

    /// <summary>
    /// The sort direction. Null is A to Z for <see cref="AIConversationOrderBy.Name"/> and newest first otherwise.
    /// </summary>
    public Direction? OrderDirection { get; init; }
}
