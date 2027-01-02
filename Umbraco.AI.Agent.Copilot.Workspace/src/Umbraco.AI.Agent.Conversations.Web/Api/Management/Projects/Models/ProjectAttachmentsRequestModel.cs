using Umbraco.AI.Web.Api.Management.Context.Models;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Projects.Models;

/// <summary>
/// API request model for replacing a project's contexts and resources. Both are the full lists.
/// </summary>
public sealed class ProjectAttachmentsRequestModel
{
    /// <summary>Referenced <c>AIContext</c> ids attached to the project.</summary>
    public IEnumerable<Guid> ContextIds { get; set; } = [];

    /// <summary>Resources attached to the project.</summary>
    public IEnumerable<ContextResourceModel> Resources { get; set; } = [];
}
