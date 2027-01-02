namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

internal static class AIStoredSenders
{
    /// <summary>
    /// A user message saved with no sender is from before sharing, so it is the owner's. For rows about to be
    /// shown; nothing is saved.
    /// </summary>
    internal static void FillOwner(IEnumerable<AIMessage> rows, Guid ownerUserKey)
    {
        foreach (var row in rows.Where(r => r.Role == "user"))
        {
            row.SenderUserKey ??= ownerUserKey;
        }
    }
}
