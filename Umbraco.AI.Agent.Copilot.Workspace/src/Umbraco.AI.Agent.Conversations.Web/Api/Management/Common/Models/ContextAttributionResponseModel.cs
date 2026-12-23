namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Common.Models;

/// <summary>
/// Who attached one of a conversation's or project's contexts. A context with no entry counts as the owner's.
/// </summary>
public sealed class ContextAttributionResponseModel
{
    /// <summary>The attached context.</summary>
    public Guid ContextId { get; set; }

    /// <summary>The user who attached it.</summary>
    public Guid AddedByUserKey { get; set; }

    /// <summary>That user's display name, resolved at request time.</summary>
    public string AddedByName { get; set; } = string.Empty;
}
