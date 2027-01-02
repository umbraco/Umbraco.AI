import type { UmbLocalizationDictionary } from "@umbraco-cms/backoffice/localization-api";

export default {
    // Labels for the `copilot-workspace` agent surface, shown in the agent Availability picker.
    // Convention (see IAIAgentSurface): `uaiAgentSurface_{surfaceId}{Label|Description}`.
    uaiAgentSurface: {
        "copilot-workspaceLabel": "Copilot Workspace",
        "copilot-workspaceDescription": "Make this agent available in the Copilot Workspace.",
    },
    uaiCopilotWorkspace: {
        sectionLabel: "Copilot",
        dashboardLabel: "Workspace",

        // Launcher (section landing)
        launcherHeading: "Start a conversation",
        launcherSubtitle: "Ask anything, or pick up where you left off.",
        launcherStartInProject: "Start in a project",
        launcherRecent: "Recent",

        // Conversation list / tree
        newChat: "New chat",
        newChatInProject: "New chat in a project",
        treeCreate: "Create",
        treeProjectsHeading: "Projects",
        treeRecentHeading: "Recent",
        searchPlaceholder: "Search conversations",
        listEmpty: "Your conversations will appear here.",
        listNoResults: "No conversations match your search.",
        untitledConversation: "Untitled conversation",
        sharedBadgeLabel: "Shared",
        sharedByOwner: "Shared by %0%",

        // Sidebar group headers
        groupPinned: "Pinned",
        groupSharedWithMe: "Shared with me",
        groupToday: "Today",
        groupYesterday: "Yesterday",
        groupPrevious7Days: "Previous 7 days",
        groupOlder: "Older",
        groupUnknownProject: "Project",
        groupArchived: "Archived",

        // Per-conversation actions
        actionPin: "Pin",
        actionUnpin: "Unpin",
        actionRename: "Rename",
        actionMoveToProject: "Move to project…",
        moveHeadline: "Move to project",
        moveNoProject: "No project",
        actionArchive: "Archive",
        actionRestore: "Restore",
        archiveHeadline: "Archive chat",
        archiveQuestion: "Archive this chat for just you, or for everyone?",
        archiveForMe: "Just me",
        archiveForEveryone: "Everyone",
        archivedForEveryone: "Archived for everyone",
        actionDelete: "Delete",
        renamePrompt: "Conversation title",
        deleteConfirmTitle: "Delete conversation",
        deleteConfirmMessage: "Are you sure you want to delete this conversation? This cannot be undone.",

        // Share-picker modal
        sharePickerHeadline: 'Share "%0%"',
        sharePersonLabel: "Person",
        sharePersonHelp: "Pick one colleague — not a link anyone can open.",
        sharePersonChoose: "Choose a person",
        sharePickDifferentPerson: "Pick a different person",
        shareRoleLabel: "Role",
        shareRoleCollaboratorOption: "Collaborator — sends messages and attaches context",
        shareRoleViewerOption: "Viewer — read only",
        shareRoleCollaboratorHelp: "Collaborator: they can send messages and add contexts and resources.",
        shareRoleViewerHelp: "Viewer: they can read the chat but not send messages or change it.",
        shareRoleViewerHelpProject: "Viewer: they can read the project and its chats but not change anything.",
        shareProjectNotice: "They'll see every chat in this project, including existing ones.",
        shareDisclosureBannerProject:
            "The person you share with will see everything referenced in this project, including pages or files they might not otherwise have permission to open.",
        projectShareDescription: "Collaborators see every chat in this project and can start new ones.",
        projectShareStopConfirm: "Everyone you've shared this project with loses access. You stay its owner.",
        shareUpdatesLabel: "Updates",
        shareUpdatesLive: "Live: includes new messages",
        shareUpdatesSnapshot: "Snapshot: messages so far",
        shareUpdatesLiveHelp: "Live: they see the chat as it carries on.",
        shareUpdatesSnapshotHelp: "Snapshot: they see the messages up to now, and nothing added later.",

        // "Shared with" rows
        shareRoleOwner: "Owner",
        shareRoleCollaborator: "Collaborator",
        shareRoleViewer: "Viewer",
        shareRoleViewerSnapshot: "Viewer (snapshot)",
        shareYou: "%0% (you)",
        shareMakeOwner: "Make owner",
        shareMakeOwnerConfirm: "Make %0% the owner? You'll stay as a collaborator.",
        shareMakeOwnerNeedsProject:
            "They need to be a collaborator on this chat's project first, and able to use the backoffice.",
        shareMakeOwnerNotCollaborator:
            "They can't be made owner. They need to be a collaborator who can use the backoffice.",
        shareMakeOwnerFailed: "They couldn't be made owner. Try again.",
        // Leaving
        actionLeave: "Leave…",
        leave: "Leave",
        leaveChatButton: "Leave conversation",
        leaveChatHeadline: "Leave conversation",
        leaveChatConfirm:
            "Leave <strong>%0%</strong>? It disappears from your list, and you can't open it again unless %1% adds you back. Your messages stay in the chat.",
        leaveChatConfirmInProject:
            "Leave <strong>%0%</strong>? It's removed from Shared with me. You can still read it in its project.",
        leaveProjectHeadline: "Leave project",
        leaveProjectConfirm:
            "Leave <strong>%0%</strong>? Chats you started stay in the project. You'll get them back if you're added again.",
        leaveOwnerHeadline: "Choose a new owner first",
        leaveOwnerDescription:
            "You own <strong>%0%</strong>. Before you leave, hand it to one of its collaborators. They'll be able to add and remove people.",
        leaveStay: "Stay as a collaborator",
        leaveChooseOwner: "Choose new owner…",
        leftNotice: "You left %0%",
        handedOverNotice: "%0% now owns %1%. You're a collaborator.",
        leaveFailed: "You couldn't leave %0%. Try again.",
        leaveUnavailable: "You can't leave this right now. Who has access may have changed.",

        shareStop: "Stop sharing",
        shareStopConfirm: "Everyone you've shared this chat with loses access. You stay its owner.",
        shareStopConfirmStandIn:
            "Everyone this chat is shared with on its own loses that access. People in its project still have it.",

        // Placeholder copy pending real product/legal review (ARCHITECTURE.md decision 2) — same status
        // as the share-notification email's copy.
        shareDisclosureBanner:
            "The person you share with will see everything referenced in this conversation, including pages or files they might not otherwise have permission to open.",
        shareMemoryWarning: "This chat has memory. The person you share with will see replies shaped by your memory.",
        shareMemoryCollaboratorWarning: "This chat has memory. The person you share with can see it and change it.",
        shareProjectMemoryViewerWarning:
            "This project has memory. The person you share with can see it, and will see replies shaped by it.",
        shareProjectMemoryCollaboratorWarning:
            "This project has memory. The person you share with can see it and change it.",
        shareSubmit: "Share",

        // Read-only (archived or shared) conversation
        readOnlyNotice: "This conversation is archived. Restore it to continue chatting.",
        archivedForEveryoneReadOnlyNotice:
            "This conversation was archived for everyone. Only its owner can restore it.",
        sharedReadOnlyNotice: "This conversation is read-only — shared by %0%.",

        // Projects
        newProject: "New project",
        newProjectDefaultName: "Untitled project",
        projectNameLabel: "Name",
        projectNamePlaceholder: "Project name",
        projectDescriptionLabel: "Description",
        projectInstructionsLabel: "Instructions",
        projectInstructionsHelp: "Added to every chat in the project. Only the owner can change these.",
        projectContextsLabel: "Contexts",
        projectResourcesLabel: "Resources",
        projectSave: "Save",
        projectNewChat: "New chat in this project",
        projectDelete: "Delete project",
        projectDeleteConfirmTitle: "Delete project",
        projectDeleteConfirmMessage:
            "Delete this project? This cannot be undone. A project that still has conversations can't be deleted — move or delete them first.",
        projectNotFound: "This project could not be found.",
        projectNoConversations: "No conversations yet",
        projectBack: "Back",
        projectDetailsHeadline: "Details",
        projectInfoHeadline: "Info",
        projectMemoryHeadline: "Memory",
        projectChatsHeadline: "Chats",
        projectChatsLoadFailed: "Couldn't load the chats",
        chatsStartedBy: "Started by",
        chatsLastActivity: "Last activity",
        chatsEmpty: "No chats in this project yet",
        chatsFilterLabel: "Show",
        chatsFilterEveryone: "Everyone's",
        chatsFilterMine: "Started by me",
        projectMemoryEmptyHeadline: "Nothing remembered yet",
        projectMemoryEmptyDescription: "The agent saves facts about the project as you chat.",
        projectMemoryLocation: (name: string) => `the ${name} project`,
        projectMemoryFull: "Project memory is full: delete or edit a memory first",
        projectMemoryKeepFailed: "The memory couldn't be kept.",
        projectMemoryLoadFailed: "The project's memories couldn't be loaded.",
        projectInfoId: "Id",
        projectInfoCreated: "Created",
        projectInfoModified: "Last modified",
        projectInfoUnsaved: "Unsaved",

        // Context panel
        contextTitle: "Context",
        contextCollapse: "Collapse context panel",
        contextExpand: "Show context panel",
        contextInstructionsHeading: "Instructions",
        contextContextsHeading: "Contexts",
        contextResourcesHeading: "Resources",
        contextNoInstructions: "No instructions.",
        contextNoContexts: "No contexts attached.",
        contextNoResources: "No resources attached.",
        contextInheritedHint: "Inherited from the project",
        contextSharedHeading: "Shared with",
        contextNoShares: "Not shared with anyone yet.",
        contextNoSharesInProject: "Not shared on its own. Everyone in this project can see it.",
        contextShareChoose: "Choose",
        contextMemoryHeading: "Memory",
        contextMemoryInfoLabel: "About memory",
        contextMemoryInfo:
            "Facts saved in this shared chat. Everyone it's shared with sees replies that use them. The owner and collaborators can change them.",
        contextMemoryThisChat: "this chat",
        contextNoMemory: "Nothing remembered in this chat yet",

        // Attachments
        attachmentAddedByYou: "Added by you",
        attachmentAddedBy: "Added by %0%",
        attachmentsRefused:
            "Your change to the contexts and resources wasn't saved. You might not have access to one of them, or someone else has changed them. Check what's attached and try again.",
        chatCreateRefused:
            "The chat wasn't created, because you might not have access to one of its contexts or resources. Remove it and try again.",
        projectCreateRefused:
            "The project wasn't saved, because you might not have access to one of its contexts or resources. Remove it and try again.",
        saveFailed: "Your change couldn't be saved. Try again.",

        // Shared chats
        accessRemoved: "You no longer have access",
        queueRefused: "Your message couldn't be queued. %0% It's still under the chat for you to edit or delete.",
        queueTooLong: "Your message is too long to queue. It's still under the chat for you to edit or delete.",
        queueSendFailed: "Your queued message couldn't be sent. It's still under the chat for you to edit or delete.",
        queueReplyFailed: "Your queued message was sent, but the reply to it failed.",
        queueLost: "Your queued message wasn't sent, because you can no longer send to that chat.",
        replyRunning: "Another reply is running. Send your message again when it has finished.",
        approvalClosed: "That approval is no longer open.",
        firstMessageWaiting: "This chat couldn't be loaded. Your message is sent when it loads, so stay on this chat.",
        firstMessageLost: "Your first message wasn't sent, because you left the chat before it loaded.",
    },
} satisfies UmbLocalizationDictionary;
