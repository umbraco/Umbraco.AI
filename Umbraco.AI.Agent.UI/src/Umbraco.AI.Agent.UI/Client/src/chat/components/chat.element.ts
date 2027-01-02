import {
    customElement,
    property,
    state,
    css,
    html,
    nothing,
    repeat,
    ref,
    createRef,
} from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type {
    UaiChatMessage,
    UaiAgentState,
    UaiInputContent,
    UaiApprovalAnswer,
    UaiObservedReply,
    UaiQueuedDraft,
    UaiQueuedMessage,
} from "../types/index.js";
import { UAI_CHAT_CONTEXT, type UaiChatContextApi, type UaiStarterPromptEntry } from "../context.js";
import type { PendingApproval } from "../services/hitl.context.js";
import { isNearBottom } from "../utils/scroll.js";

/**
 * Main chat component.
 * Renders observables from the shared chat context and forwards user input.
 * Consumes UAI_CHAT_CONTEXT -- works in any surface (copilot, chat, etc.).
 */
@customElement("uai-chat")
export class UaiChatElement extends UmbLitElement {
    /**
     * Renders the conversation as read-only: the composer, agent-status and per-message regenerate are
     * suppressed and an optional {@link readonlyNotice} is shown in the composer's place. Default false,
     * so surfaces that don't opt in (e.g. the contextual Copilot) are completely unaffected.
     */
    @property({ type: Boolean, reflect: true })
    readonly = false;

    /** Optional message shown in place of the composer when {@link readonly}. */
    @property({ type: String, attribute: "readonly-notice" })
    readonlyNotice = "";

    /**
     * Whether the surface has resolved which input mode to show. Defaults true so surfaces that never
     * set it (e.g. the contextual Copilot) are unaffected; a host that resolves its mode asynchronously
     * (e.g. the workspace, which must fetch a conversation to learn if it is archived) sets this false
     * until known, so neither the composer nor the read-only notice flashes prematurely.
     */
    @property({ type: Boolean })
    ready = true;

    /** Placeholder for the message input. Falls back to the input's own default when unset. */
    @property({ type: String })
    placeholder?: string;

    @state()
    private _agentName = "";

    @state()
    private _messages: UaiChatMessage[] = [];

    @state()
    private _agentState?: UaiAgentState;

    @state()
    private _pendingApproval?: PendingApproval;

    @state()
    private _isRunning = false;

    @state()
    private _starterPrompts: UaiStarterPromptEntry[] = [];

    @state()
    private _observedReply?: UaiObservedReply;

    @state()
    private _typingNames: string[] = [];

    /** Undefined where the surface doesn't queue. */
    @state()
    private _queue?: UaiQueuedMessage[];

    /**
     * True only when the surface's context supplies both `starterPrompts$` and `sendStarterPrompt` --
     * both optional, so a surface supplying neither renders today's empty state unchanged.
     */
    @state()
    private _supportsStarterPrompts = false;

    #chatContext?: UaiChatContextApi;
    #messagesRef = createRef<HTMLElement>();
    #isFollowingBottom = true;

    constructor() {
        super();
        this.consumeContext(UAI_CHAT_CONTEXT, (context) => {
            if (!context) return;
            this.#chatContext = context;

            this.observe(context.selectedAgent, (agent) => (this._agentName = agent?.name ?? ""));

            this.observe(context.messages$, (messages) => {
                this._messages = messages;
                this.#scrollToBottom();
            });
            this.observe(context.agentState$, (state) => {
                this._agentState = state;
            });
            this.observe(context.isRunning$, (isRunning) => {
                this._isRunning = isRunning;
            });

            this.observe(context.pendingApproval$, (approval) => {
                this._pendingApproval = approval;
                if (approval) {
                    this._isRunning = false;
                }
            });

            this._supportsStarterPrompts = !!(context.starterPrompts$ && context.sendStarterPrompt);
            if (context.starterPrompts$) {
                this.observe(context.starterPrompts$, (entries) => {
                    this._starterPrompts = entries;
                });
            }

            if (context.observedReply$) {
                this.observe(context.observedReply$, (reply) => {
                    this._observedReply = reply;
                });
            }
            if (context.typingNames$) {
                this.observe(context.typingNames$, (names) => {
                    this._typingNames = names;
                });
            }
            if (context.returnedDraft$) {
                this.observe(context.returnedDraft$, (draft) => this.#restore(draft));
            }
            if (context.queue$) {
                this.observe(context.queue$, (queue) => {
                    this._queue = queue;
                    this.#scrollToBottom();
                });
            }
        });
    }

    async #handleStarterPromptSelect(e: CustomEvent<UaiStarterPromptEntry>) {
        // Files waiting in the composer go with the starter, as they would with a typed message.
        const input = this.shadowRoot?.querySelector("uai-chat-input") as
            | (HTMLElement & { takeAttachmentContentParts?: (text: string) => Promise<UaiInputContent[] | undefined> })
            | null;
        const contentParts = await input?.takeAttachmentContentParts?.(e.detail.prompt);
        this.#chatContext?.sendStarterPrompt?.(e.detail, contentParts);
    }

    #handleSendMessage(e: CustomEvent<{ text: string; contentParts?: import("../types/index.js").UaiInputContent[] }>) {
        const { text, contentParts } = e.detail;
        this.#chatContext?.sendUserMessage(text, contentParts);
    }

    #handleInterruptResponse(e: CustomEvent<string>) {
        const response = e.detail;
        this.#chatContext?.respondToHitl(response);
    }

    get #input() {
        return this.shadowRoot?.querySelector("uai-chat-input") as
            | (HTMLElement & { restoreDraft?: (draft: UaiQueuedDraft) => void })
            | null
            | undefined;
    }

    async #handleQueuedEdit(e: CustomEvent<string>) {
        const draft = await this.#chatContext?.editQueuedMessage?.(e.detail);
        if (draft) this.#restore(draft);
    }

    #restore(draft: UaiQueuedDraft | undefined) {
        if (!draft) return;
        this.#input?.restoreDraft?.(draft);
        this.focusComposer();
    }

    #handleQueuedDelete(e: CustomEvent<string>) {
        this.#chatContext?.deleteQueuedMessage?.(e.detail);
        // The button that had focus goes with the message.
        this.focusComposer();
    }

    #handleApprovalRespond(e: CustomEvent<UaiApprovalAnswer[]>) {
        this.#chatContext?.respondToApprovals?.(e.detail);
    }

    #handleCancel() {
        this.#chatContext?.abortRun();
    }

    #handleRegenerate() {
        // Fire-and-forget: the controller reports its own failures and leaves the thread untouched.
        void this.#chatContext?.regenerateLastMessage();
    }

    #getLastAssistantMessageId(): string | undefined {
        for (let i = this._messages.length - 1; i >= 0; i--) {
            if (this._messages[i].role === "assistant") {
                return this._messages[i].id;
            }
        }
        return undefined;
    }

    #handleMessagesScroll() {
        const container = this.#messagesRef.value;
        if (!container) return;
        this.#isFollowingBottom = isNearBottom(container);
    }

    /**
     * Re-arms auto-follow so the next message update scrolls to the bottom, regardless of where a
     * previous message source (e.g. a different conversation) left the scroll position. Consumers that
     * reuse a single `<uai-chat>` across multiple message sources -- Copilot Workspace switching between
     * saved conversations without remounting the element -- must call this when the source changes, or a
     * scroll-up left over from the previous conversation silently suppresses the new one's initial scroll.
     */
    resetScrollFollow(): void {
        this.#isFollowingBottom = true;
    }

    #scrollToBottom() {
        if (!this.#isFollowingBottom) return;
        requestAnimationFrame(() => {
            const container = this.#messagesRef.value;
            if (container) {
                container.scrollTop = container.scrollHeight;
            }
        });
    }

    /**
     * The message the live approval card belongs under. A card outlives a reload of the messages, which
     * gives them new ids, so it falls back to the message holding the call it asks about.
     */
    #liveApprovalMessageId(): string | undefined {
        const approval = this._pendingApproval;
        if (!approval) return undefined;
        const { interrupt, targetMessageId } = approval;
        if (targetMessageId && this._messages.some((msg) => msg.id === targetMessageId)) return targetMessageId;

        const callId = interrupt.payload?.toolCallId;
        const holder = this._messages.find((msg) => msg.toolCalls?.some((tc) => tc.id === callId));
        return holder?.id ?? this.#getLastAssistantMessageId();
    }

    #renderMessages() {
        const lastAssistantId = this.#getLastAssistantMessageId();
        const liveApprovalMessageId = this.#liveApprovalMessageId();
        const canAnswerApprovals = !!this.#chatContext?.respondToApprovals && !this._isRunning && !this._observedReply;
        const firstUserId = this._messages.find((msg) => msg.role === "user")?.id;

        return html`
            ${repeat(
                this._messages,
                (msg) => msg.id,
                (msg) => html`
                    <uai-chat-message
                        .message=${msg}
                        ?is-last-assistant-message=${msg.id === lastAssistantId}
                        ?is-running=${this._isRunning || !!this._observedReply}
                        ?readonly=${this.readonly}
                        .canAnswerApprovals=${canAnswerApprovals}
                        .hasLiveApproval=${msg.id === liveApprovalMessageId}
                        @regenerate=${this.#handleRegenerate}
                        @approval-respond=${this.#handleApprovalRespond}
                    ></uai-chat-message>
                    ${msg.id === firstUserId
                        ? html`<uai-disclosure-notice location="chat"></uai-disclosure-notice>`
                        : nothing}
                    ${msg.id === liveApprovalMessageId ? this.#renderInlineHitl() : nothing}
                `,
            )}
        `;
    }

    #renderInlineHitl() {
        return html`
            <uai-hitl-approval
                .interrupt=${this._pendingApproval!.interrupt}
                @respond=${this.#handleInterruptResponse}
            ></uai-hitl-approval>
        `;
    }

    #renderQueue() {
        return repeat(
            this._queue ?? [],
            (item) => item.id,
            (item) =>
                html`<uai-queued-message
                    .item=${item}
                    @queued-edit=${this.#handleQueuedEdit}
                    @queued-delete=${this.#handleQueuedDelete}
                ></uai-queued-message>`,
        );
    }

    #renderActivity() {
        const reply = this._observedReply;
        return html`
            <div class="observed-reply ${reply ? "active" : ""}" role="status">
                ${reply
                    ? html`<uui-loader-circle></uui-loader-circle>
                          <span
                              >${this.localize.term(
                                  reply.isStreaming ? "uaiChat_replyingTo" : "uaiChat_replyRunning",
                                  reply.userName,
                              )}</span
                          >`
                    : nothing}
            </div>
            <uai-typing-indicator .names=${this._typingNames}></uai-typing-indicator>
        `;
    }

    #renderComposer() {
        return html`
            ${this._agentState?.status && this._agentState.status !== "idle"
                ? html`<uai-agent-status .state=${this._agentState} @cancel=${this.#handleCancel}></uai-agent-status>`
                : ""}
            <uai-chat-input
                ?disabled=${!this._queue && (this._isRunning || !!this._pendingApproval)}
                placeholder=${this.placeholder ?? "Type a message..."}
                @send=${this.#handleSendMessage}
            ></uai-chat-input>
        `;
    }

    #renderReadonlyNotice() {
        if (!this.readonlyNotice) return nothing;
        return html`<div class="readonly-notice"><uui-icon name="icon-lock"></uui-icon>${this.readonlyNotice}</div>`;
    }

    override render() {
        return html`
            <div class="chat-container">
                <div class="messages-area" ${ref(this.#messagesRef)} @scroll=${this.#handleMessagesScroll}>
                    <div class="content-column">
                        ${this._messages.length === 0 && !this._queue?.length
                            ? html`
                                  <div class="empty-state">
                                      <slot name="empty-state-message">
                                          <uui-icon name="icon-chat"></uui-icon>
                                          <p>Start a conversation with ${this._agentName || "an agent"}</p>
                                      </slot>
                                      <slot name="empty-state-suggestions">
                                          ${this._supportsStarterPrompts && this.ready && !this.readonly
                                              ? html`<uai-starter-prompts
                                                    .entries=${this._starterPrompts}
                                                    @select=${this.#handleStarterPromptSelect}
                                                ></uai-starter-prompts>`
                                              : nothing}
                                      </slot>
                                  </div>
                              `
                            : html`${this.#renderMessages()}${this.#renderQueue()}`}
                    </div>
                </div>

                <div class="content-column composer">
                    ${this.#renderActivity()}
                    ${!this.ready ? nothing : this.readonly ? this.#renderReadonlyNotice() : this.#renderComposer()}
                </div>
            </div>
        `;
    }

    /** Focuses the message composer. Delegates to the chat input; safe to call before it renders. */
    focusComposer(): void {
        const input = this.shadowRoot?.querySelector("uai-chat-input") as
            | (HTMLElement & { focusComposer?: () => void })
            | null;
        input?.focusComposer?.();
    }

    static override styles = css`
        :host {
            display: flex;
            flex-direction: column;
            height: 100%;
        }

        .chat-container {
            display: flex;
            flex-direction: column;
            height: 100%;
            overflow: hidden;
        }

        .messages-area {
            flex: 1;
            overflow-y: auto;
            padding: var(--uui-size-space-2);
        }

        /*
         * Centres the message list and composer to an optional comfortable reading width while the
         * scroll container (.messages-area) stays full width — so the scrollbar sits at the far edge.
         * Defaults to no cap (full width), so surfaces that don't opt in (e.g. the Copilot sidebar)
         * are unchanged; set --uai-chat-content-max-width to enable it.
         */
        .content-column {
            width: 100%;
            max-width: var(--uai-chat-content-max-width, none);
            margin-inline: auto;
            box-sizing: border-box;
        }

        /* Let the column fill the scroll area's height so the empty state can centre vertically. */
        .messages-area > .content-column {
            display: flex;
            flex-direction: column;
            min-height: 100%;
        }

        .empty-state {
            display: flex;
            flex: 1;
            flex-direction: column;
            align-items: center;
            justify-content: center;
            color: var(--uui-color-text-alt);
            text-align: center;
            padding: var(--uui-size-space-5);
            box-sizing: border-box;
        }

        /* Let projected empty-state content (and the default fallback) participate directly in the
           centered flex column above, rather than nesting inside an inline slot box. */
        .empty-state slot {
            display: contents;
        }

        .empty-state uui-icon {
            font-size: 48px;
            margin-bottom: var(--uui-size-space-4);
            opacity: 0.5;
        }

        /* Styled like the assistant message bubble in message.element.ts */
        uai-disclosure-notice[visible] {
            max-width: 90%;
            margin: var(--uui-size-space-3) var(--uui-size-space-3) 0;
            --uai-disclosure-notice-padding: var(--uui-size-space-2) var(--uui-size-space-3);
            --uai-disclosure-notice-border-radius: var(--uui-border-radius);
            --uai-disclosure-notice-background: var(--uui-color-surface-alt);
        }

        .empty-state p {
            margin: 0;
            font-size: var(--uui-type-default-size);
            color: var(--uui-color-text-alt);
        }

        .observed-reply {
            display: flex;
            align-items: center;
            gap: var(--uui-size-space-2);
            padding: 0 var(--uui-size-space-5);
            font-size: 0.75rem;
            color: var(--uui-color-text-alt);
        }

        .observed-reply.active {
            padding-bottom: var(--uui-size-space-2);
        }

        .observed-reply uui-loader-circle {
            --uui-loader-circle-size: 14px;
        }

        .readonly-notice {
            display: flex;
            align-items: center;
            justify-content: center;
            gap: var(--uui-size-space-2);
            padding: var(--uui-size-space-4);
            margin: var(--uui-size-space-4);
            border: 1px dashed var(--uui-color-border);
            border-radius: var(--uui-border-radius);
            color: var(--uui-color-text-alt);
            font-size: var(--uui-type-small-size);
            text-align: center;
        }
    `;
}

export default UaiChatElement;

declare global {
    interface HTMLElementTagNameMap {
        "uai-chat": UaiChatElement;
    }
}
