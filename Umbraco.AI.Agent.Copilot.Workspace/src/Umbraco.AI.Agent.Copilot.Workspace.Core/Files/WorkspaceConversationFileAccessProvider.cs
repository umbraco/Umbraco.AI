using Umbraco.AI.Agent.Conversations.Core.Conversations;
using Umbraco.AI.Agent.Core.FileStore;
using Umbraco.Cms.Core.Services;

namespace Umbraco.AI.Agent.Copilot.Workspace.Core.Files;

/// <summary>
/// Opens a Workspace chat's files to whoever can read the chat and still has the Copilot Workspace section,
/// and to nobody else, their uploader included. Threads that aren't stored chats are left alone.
/// </summary>
internal sealed class WorkspaceConversationFileAccessProvider : IAIFileThreadAccessProvider
{
    private readonly ConversationFileAccess _conversationFileAccess;
    private readonly IUserService _userService;

    public WorkspaceConversationFileAccessProvider(ConversationFileAccess conversationFileAccess, IUserService userService)
    {
        _conversationFileAccess = conversationFileAccess;
        _userService = userService;
    }

    /// <inheritdoc />
    public async Task<AIFileThreadAccess> GetAccessAsync(
        string threadId,
        string fileId,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        var access = await _conversationFileAccess.GetAccessAsync(threadId, fileId, userKey, cancellationToken);
        if (access != AIFileThreadAccess.Allowed)
        {
            return access;
        }

        var user = await _userService.GetAsync(userKey);
        return user?.AllowedSections.Contains(CopilotWorkspaceConstants.Sections.CopilotWorkspace) == true
            ? AIFileThreadAccess.Allowed
            : AIFileThreadAccess.Denied;
    }
}
