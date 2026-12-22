namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Models;

/// <summary>
/// API request model for handing a project to a collaborator.
/// </summary>
public sealed class TransferProjectOwnerRequestModel
{
    /// <summary>The collaborator who becomes the owner.</summary>
    public Guid UserKey { get; set; }

    /// <summary>Whether the old owner leaves, rather than staying as a collaborator.</summary>
    public bool Leave { get; set; }
}
