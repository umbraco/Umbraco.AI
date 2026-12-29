import { UmbContextToken } from "@umbraco-cms/backoffice/context-api";
import type { UmbContextMinimal } from "@umbraco-cms/backoffice/context-api";
import type { Observable } from "rxjs";
import type {
    UaiChatMessage,
    UaiAgentState,
    UaiInterruptInfo,
    UaiAgentItem,
    UaiInputContent,
    UaiApprovalAnswer,
    UaiObservedReply,
    UaiQueuedDraft,
    UaiQueuedMessage,
} from "./types/index.js";
import type { PendingApproval } from "./services/hitl.context.js";
import type { UaiToolRendererManager } from "./services/tool-renderer.manager.js";

/**
 * A single starter-prompt chip shown in an empty chat, ready to send as-is.
 *
 * `display` is kept separate from `prompt` so a future entry source (e.g. a clamped preview of a long
 * prompt) can differ from what actually gets sent -- v1 always sets `display = prompt`.
 */
export interface UaiStarterPromptEntry {
    /** The full prompt text sent when the chip is clicked. */
    prompt: string;

    /** The label shown on the chip. Equal to `prompt` in v1. */
    display: string;

    /** The agent this entry pins the conversation to when clicked, via `selectAgent`. */
    agentId?: string;

    /** Shown as a tag on the chip only when the surrounding list spans more than one agent. */
    agentName?: string;
}

/**
 * Shared chat context interface.
 *
 * Both UaiCopilotContext and the future UaiChatContext implement this interface.
 * Shared chat components consume UAI_CHAT_CONTEXT. Each surface provides its own implementation.
 *
 * Extends UmbContextMinimal so it can be used with UmbContextToken.
 */
export interface UaiChatContextApi extends UmbContextMinimal {
    /** Observable list of chat messages in the current conversation. */
    readonly messages$: Observable<UaiChatMessage[]>;

    /** Observable for streaming text content during assistant response. */
    readonly streamingContent$: Observable<string>;

    /** Observable for the current agent execution state. */
    readonly agentState$: Observable<UaiAgentState | undefined>;

    /** Observable indicating whether an agent run is in progress. */
    readonly isRunning$: Observable<boolean>;

    /** Observable for HITL interrupt state. */
    readonly hitlInterrupt$: Observable<UaiInterruptInfo | undefined>;

    /** Observable for pending approval with target message for inline rendering. */
    readonly pendingApproval$: Observable<PendingApproval | undefined>;

    /** Observable list of available agents. */
    readonly agents: Observable<UaiAgentItem[]>;

    /** Observable for the currently selected agent. */
    readonly selectedAgent: Observable<UaiAgentItem | undefined>;

    /** Observable for the agent resolved in auto mode (contains agent info from agent_selected event). */
    readonly resolvedAgent$: Observable<
        | { agentId: string; agentName: string; agentAlias: string; selectorId?: string; reason?: string | null }
        | undefined
    >;

    /** Tool renderer manager for manifest/element lookup. */
    readonly toolRendererManager: UaiToolRendererManager;

    /** Send a user message to the agent, optionally with multimodal content parts. */
    sendUserMessage(content: string, contentParts?: UaiInputContent[]): Promise<void>;

    /** Abort the current agent run. */
    abortRun(): void;

    /** Regenerate the answer to the last user message, replacing the response that followed it. */
    regenerateLastMessage(): Promise<void>;

    /** Select an agent by ID. */
    selectAgent(agentId: string | undefined): void;

    /** Respond to a HITL interrupt. */
    respondToHitl(response: string): void;

    /**
     * Optional observable of starter-prompt chips for the current empty state. Undefined for a
     * surface that supplies no starters. `<uai-chat>` only renders the starter-prompts element when
     * both this and {@link sendStarterPrompt} are present, so a surface supplying neither renders
     * today's empty state unchanged.
     */
    starterPrompts$?: Observable<UaiStarterPromptEntry[]>;

    /**
     * Optional handler for clicking a starter-prompt chip: pins the conversation to the entry's agent
     * (if any) via {@link selectAgent}, then sends its prompt via {@link sendUserMessage} -- the same
     * path as typing, so a server-persisted surface's pending-first-message flow stays intact.
     * `contentParts` carries files waiting in the composer, shaped as for {@link sendUserMessage}. The
     * composer has already handed them over, so pass them on or they are lost.
     */
    sendStarterPrompt?(entry: UaiStarterPromptEntry, contentParts?: UaiInputContent[]): void;

    // The members below are for a chat that several people take part in. All are optional.

    /** True while the user may see the chat's agent but not change it. */
    agentReadonly$?: Observable<boolean>;

    /** Someone else's reply in progress, shown above the composer. */
    observedReply$?: Observable<UaiObservedReply | undefined>;

    /** Names of the other people typing now. */
    typingNames$?: Observable<string[]>;

    /** Called on every keystroke that leaves text in the composer, so the surface has to throttle it. */
    userTyping?(): void;

    /**
     * Messages waiting for their turn. While it emits a list, even an empty one, the composer stays open
     * during a run, and {@link sendUserMessage} is expected to queue what can't be sent yet. `undefined`
     * behaves as without it.
     */
    queue$?: Observable<UaiQueuedMessage[] | undefined>;

    /**
     * Takes the user's own queued message out of the queue and hands it back to be edited. Returns
     * `undefined` when it can't be, for example because its turn has started.
     */
    editQueuedMessage?(id: string): UaiQueuedDraft | undefined | Promise<UaiQueuedDraft | undefined>;

    /** A message that couldn't be sent, handed back for the composer to hold again. */
    returnedDraft$?: Observable<UaiQueuedDraft>;

    /** Removes the user's own queued message. */
    deleteQueuedMessage?(id: string): void;

    /**
     * Answers tool calls that wait for this user and have no live approval card, such as after a reload.
     * Without it such a call shows who it waits for and no buttons.
     */
    respondToApprovals?(answers: UaiApprovalAnswer[]): void;
}

/**
 * Context token for consuming the shared chat context.
 * This is the primary context that shared chat UI components should consume.
 */
export const UAI_CHAT_CONTEXT = new UmbContextToken<UaiChatContextApi>("UaiChatContext");
