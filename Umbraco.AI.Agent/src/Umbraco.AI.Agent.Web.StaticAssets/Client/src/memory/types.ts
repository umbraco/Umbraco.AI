/** Longest a memory may be. The server enforces the same limit. */
export const UAI_MEMORY_MAX_LENGTH = 300;

/** Who saved a memory. Empty when that user has been deleted. */
export interface UaiMemorySavedByModel {
    key: string;
    name: string;
}

/** One saved memory, as the lists and the edit dialog see it. */
export interface UaiMemoryModel {
    id: string;
    text: string;
    spaceType: string;
    spaceKey: string;
    agentId: string | null;
    /** "Fact" or "Lesson". */
    kind: string;
    /** "Active" or "Held" (held memories are saved but not loaded until kept). */
    status: string;
    /** ISO date after which the agent stops using the memory. */
    expiresAt: string | null;
    holdReason: string | null;
    savedBy: UaiMemorySavedByModel | null;
    dateCreated: string;
    dateModified: string;
    canEdit: boolean;
}

/** A titled run of rows in a memory list, such as "About you" or one agent. */
export interface UaiMemoryGroupModel {
    key: string;
    headline: string;
    /** Shown after the headline, e.g. "used by every agent". */
    note?: string;
    memories: UaiMemoryModel[];
}

/** What an edit sends. */
export interface UaiMemoryUpdateModel {
    text: string;
    expiresAt: string | null;
}

/** The layer a memory moves to. */
export interface UaiMemoryMoveTargetModel {
    spaceType: string;
    spaceKey: string;
    agentId?: string | null;
}

/** A place the edit dialog offers to move a memory to, such as "About you" or one agent. */
export interface UaiMemoryMoveOption {
    label: string;
    target: UaiMemoryMoveTargetModel;
}

/** One agent's memories in "Your AI". */
export interface UaiMyAgentMemoryModel {
    agentId: string;
    agentName: string;
    /** The agent's memory mode is Off, so it neither saves nor uses these. */
    memoryOff: boolean;
    memories: UaiMemoryModel[];
}

/** The signed-in user's own memories and the site settings that shape them. */
export interface UaiMyMemoryModel {
    aboutYou: UaiMemoryModel[];
    agents: UaiMyAgentMemoryModel[];
    /** The user's personal switch, after the site policy. */
    aboutYouEnabled: boolean;
    siteMemoryEnabled: boolean;
    /** "allowed", "optIn" or "notAllowed". */
    personalMemoryPolicy: string;
}
