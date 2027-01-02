namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;

/// <summary>
/// API request model for handing a conversation to a collaborator.
/// </summary>
public sealed class TransferConversationOwnerRequestModel
{
    /// <summary>The collaborator who becomes the owner.</summary>
    public Guid UserKey { get; set; }

    /// <summary>Whether the old owner leaves, rather than staying as a collaborator.</summary>
    public bool Leave { get; set; }
}
