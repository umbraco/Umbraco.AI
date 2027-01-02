import type { UmbLocalizationDictionary } from "@umbraco-cms/backoffice/localization-api";

export default {
    uaiAgentPermissions: {
        manageLabel: "Manage agents",
        manageDescription: "Create, edit and delete agents, and choose which user groups can use them",
    },
    uaiAgent: {
        deleteConfirm: "Are you sure you want to delete this agent?",
        bulkDeleteConfirm: (count: number) => `Are you sure you want to delete ${count} agent(s)?`,

        selectScope: "Select Scope",
        addScope: "Add Scope",
        noScopesAvailable: "No scopes available. Scopes are registered by add-on packages.",
        scopesDescription: "Categorize this agent for specific purposes (e.g., Copilot chat)",
        noToolScopesAvailable: "No tool scopes available",

        selectSurface: "Select Surface",
        addSurface: "Add Surface",
        noSurfacesAvailable: "No surfaces available. Surfaces are registered by add-on packages.",

        // Tool permissions
        toolScopeOverrides: "Tool Scope Overrides",
        toolIdOverrides: "Tool Overrides",
        allowedToolScopes: "Allowed Tool Scopes",
        allowedToolIds: "Allowed Tools",
        noDefaultPermissions: "No default permissions configured",

        // Starter prompts
        starterPrompts: "Starter Prompts",
        starterPromptsDescription: "Up to 4 prompts shown as clickable chips in an empty chat for this agent",
        starterPromptTooLong: (max: number) => `A starter prompt cannot exceed ${max} characters.`,
        suggestStarters: "Suggest starters",
        suggestStartersUnsavedAgent: "Save the agent before suggesting starters.",
        suggestStartersNoProfile:
            "Select a profile for this agent, or configure a default chat profile in Settings, before suggesting starters.",
        // Memory
        memory: "Memory",
        memoryDescription:
            "What this agent learns in chats and saves for next time. Users can see and delete what it saves.",
        memoryOff: "Off",
        memoryWork: "Work only: learns about projects and chats, never about the person",
        memoryWorkAndPerson: "Work and person: also remembers each user's preferences",
        memorySiteOff: "Memory is turned off for all agents in AI Settings",
        // Personal context
        includePersonalContext: "Include Personal Context",
        includePersonalContextDescription:
            "Reads what each user wrote about themselves in their profile: their own AI Contexts and resources. The agent never changes it.",
        suggestStartersFailed: "Couldn't suggest starter prompts. Try again, or add them manually.",
    },
    uaiAgentMemorySettings: {
        enabledLabel: "Agent Memory",
        enabledDescription:
            "Let agents that have memory turned on remember facts between chats. Turning this off stops every agent using memory. Saved memories are kept.",
        personalLabel: "Personal Memory",
        personalDescription:
            'Whether agents may remember things about each person, like their preferences and role. Only agents set to "Work and person" use it. Turning it off keeps saved memories, paused.',
        personalAllowed: "Allowed - On for everyone; each user can turn it off",
        personalOptIn: "Opt-in - Off until each user turns it on",
        personalNotAllowed: "Not allowed - Agents never remember things about people",
    },
    uaiMemory: {
        memory: "Memory",
        kind: "Kind",
        kindFact: "Fact",
        kindLesson: "Lesson",
        until: "Until",
        untilDate: (date: string) => `Until ${date}`,
        savedByColumn: "Saved by",
        saved: "Saved",
        savedOn: (date: string) => `Saved ${date}`,
        statusHeld: "Held",
        holdEchoesContent: "This looks like it came from the page, not from you.",
        holdInstructionLike: "This reads like an instruction to the agent.",
        holdSharedAfterContent: "This would be shared, and the agent read other content first.",
        holdPersonalInShared: "This is about a person, and everyone in this space would see it.",
        keep: "Keep",
        layerFull: "This memory layer is full: delete or edit a memory first",
        keepFailed: "The memory couldn't be kept.",
        deletedUser: "A deleted user",
        editHeadline: "Edit memory",
        textDescription: "Keep it to one short fact.",
        forgetAfter: "Forget after",
        forgetAfterDescription: "Optional. The agent stops using this memory after this date.",
        usedBy: "Used by",
        usedByDescription: "Which agents can use this memory.",
        usedByEveryAgent: "Every agent",
        usedByAgentOnly: (agent: string) => `${agent} only`,
        usedByOneAgent: "One agent only",
        moveFailed: "The memory was saved but couldn't be moved.",
        savedBy: (name: string, date: string) => `Saved by ${name} on ${date}.`,
        savedByIn: (name: string, date: string, location: string) => `Saved by ${name} on ${date} in ${location}.`,
        saveFailed: "The memory couldn't be saved.",
        errorNotFound: "That memory is gone.",
        errorCancelled: "The change was cancelled.",
        errorEmptyText: "The memory can't be empty.",
        errorTextTooLong: "That memory is too long. Keep it short.",
        errorFull: "This memory is full. Delete or edit a memory first.",
        errorLessonInPersonal: "A lesson can't go in personal memory.",
        errorPersonalNotAllowed: "Personal memory is switched off for you, this agent or the site.",
        errorMemoryHeld: "A held memory can't be moved. Keep it first.",
        errorInvalidReplaces: "That memory can't replace those memories.",
        errorInvalidSpace: "That place isn't valid.",
        errorPreferenceNotSaved: "Your choice couldn't be saved.",
        errorSecret: "This looks like a secret, such as a password or key. Memories can't hold those.",
        errorSaveRefused: "This text can't be saved as a memory.",
        errorAgentMemoryOff: "Memory is switched off for that agent.",
        deleteHeadline: "Delete memory",
        deleteConfirm: (text: string) => `Are you sure you want to delete "${text}"?`,
        myMemoryHeadline: "Your AI memory",
        aboutYouGroup: "About you",
        aboutYouNote: "used by every agent, except in chats where others can write",
        aboutYouNotePaused: "used by every agent, except in chats where others can write · paused",
        agentGroupNote: "your private chats",
        agentGroupNoteOff: "memory is off for this agent",
        personalSwitchLabel: "Let agents remember things about me",
        personalSwitchDescription: "Turns off 'About you' for every agent. Project and chat memory carry on.",
        personalNotAllowedNote: "Your admin has turned off personal memory",
        siteOffNote: "Your admin has turned off agent memory",
        emptyState:
            "Nothing is saved yet. Agents can remember facts about you, used by every agent except in chats where others can write, and things from your private chats with each agent. They will show up here.",
        loadFailed: "Your memories couldn't be loaded.",
        preferenceSaveFailed: "Your choice couldn't be saved.",
        eraseItem: '"About you" and agent memories',
        eraseItemNote: "Memories they saved in projects and shared chats stay with those spaces.",
    },
    uaiAgentSurface: {
        automationsLabel: "Automations",
        automationsDescription: "Make this agent available to Umbraco Automate workflows.",
    },
    uaiToolScope: {
        // Content scopes
        contentReadLabel: "Content (Read)",
        contentReadDescription: "Read content operations - get, search, and list content items",
        contentWriteLabel: "Content (Write)",
        contentWriteDescription: "Modify content operations - create, update, publish, and delete content",

        // Media scopes
        mediaReadLabel: "Media (Read)",
        mediaReadDescription: "Read media operations - get, search, and list media items",
        mediaWriteLabel: "Media (Write)",
        mediaWriteDescription: "Modify media operations - upload, update, delete, and move media",

        // Navigation scope
        navigationLabel: "Navigation",
        navigationDescription: "Site structure navigation - tree, breadcrumb, and children operations",

        // Search scope
        searchLabel: "Search",
        searchDescription: "Search operations - fulltext, semantic, and similarity search",

        // Translation scope
        translationLabel: "Translation",
        translationDescription: "Translation operations - translate and detect language",

        // Web scope
        webLabel: "Web",
        webDescription: "External web operations - fetch and scrape web content",

        // Entity scopes
        entityReadLabel: "Entity (Read)",
        entityReadDescription: "Read entity operations - get and serialize entities",
        entityWriteLabel: "Entity (Write)",
        entityWriteDescription: "Modify entity operations - set properties and save entities",

        // Automate scopes
        automateReadLabel: "Automations (Read)",
        automateReadDescription: "List available automations and check run status",
        automateExecuteLabel: "Automations (Execute)",
        automateExecuteDescription: "Trigger automations to run",
    },
    uaiToolScopeDomain: {
        content: "Content",
        media: "Media",
        general: "General",
        entity: "Entity",
        automations: "Automations",
    },
} as UmbLocalizationDictionary;
