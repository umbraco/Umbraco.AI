using Umbraco.AI.Web.Api.Management.Context.Models;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;

/// <summary>
/// API request model for replacing a conversation's own contexts and resources. Both are the full lists.
/// </summary>
public sealed class ConversationAttachmentsRequestModel
{
    /// <summary>Referenced <c>AIContext</c> ids attached to this conversation only.</summary>
    public IEnumerable<Guid> ContextIds { get; set; } = [];

    /// <summary>Resources attached to this conversation only.</summary>
    public IEnumerable<ContextResourceModel> Resources { get; set; } = [];
}
