using Umbraco.AI.Web.Api.Management.Context.Models;

namespace Umbraco.AI.Agent.Conversations.Web.Api.Management.Conversations.Models;

/// <summary>
/// API request model for updating a conversation's metadata (rename, pin, archive, re-home to a
/// project, change agent/profile, and its own attached contexts/resources). Ownership is enforced
/// server-side.
/// </summary>
public sealed class UpdateConversationRequestModel
{
    private bool _isArchived;

    /// <summary>Display title.</summary>
    public string? Title { get; set; }

    /// <summary>Owning project id (null detaches from any project).</summary>
    public Guid? ProjectId { get; set; }

    /// <summary>The agent id or alias this conversation runs (null uses "Auto").</summary>
    public string? AgentIdOrAlias { get; set; }

    /// <summary>Optional profile id override.</summary>
    public Guid? ProfileId { get; set; }

    /// <summary>Referenced <c>AIContext</c> ids attached to this conversation only.</summary>
    public IEnumerable<Guid> ContextIds { get; set; } = [];

    /// <summary>Resources attached to this conversation only.</summary>
    public IEnumerable<ContextResourceModel> Resources { get; set; } = [];

    /// <summary>Whether the acting user pins the conversation. Nobody else's pin changes.</summary>
    public bool IsPinned { get; set; }

    /// <summary>
    /// Left out, the archive stays as it is. Sent, it is compared with what the response reports now:
    /// the same changes nothing; newly true archives it for everyone; newly false restores it for everyone and
    /// for the acting user.
    /// </summary>
    public bool IsArchived
    {
        get => _isArchived;
        set
        {
            _isArchived = value;
            IsArchivedSent = true;
        }
    }

    /// <summary>Whether <see cref="IsArchived"/> was set at all, as the serializer only does for a sent field.</summary>
    internal bool IsArchivedSent { get; private set; }
}
