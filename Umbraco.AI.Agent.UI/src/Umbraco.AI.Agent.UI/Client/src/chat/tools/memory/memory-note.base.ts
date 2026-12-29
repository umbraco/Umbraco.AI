import { css, html, nothing, property, state } from "@umbraco-cms/backoffice/external/lit";
import type { TemplateResult } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import {
    isMemoryNotFound,
    memoryErrorKey,
    memoryHoldReasonKey,
    UAI_MEMORY_CHANGED_EVENT,
    UaiMemoryRepository,
} from "@umbraco-ai/agent";
import type { UaiMemoryModel } from "@umbraco-ai/agent";
import type { UaiAgentToolElementProps, UaiAgentToolStatus } from "../../types/tool.types.js";

/** A memory as the `remember` and `forget` tools report it. */
export interface UaiMemoryToolMemory {
    id: string;
    text: string;
    kind?: string;
    spaceType?: string;
    spaceKey?: string;
    agentId?: string | null;
    expiresAt?: string | null;
    holdReason?: string | null;
}

/** One button in a note. */
export interface UaiMemoryNoteButton {
    label: string;
    onClick: () => void;
}

/** What a note shows, before the base turns it into markup. */
export interface UaiMemoryNoteView {
    variant: "default" | "held" | "not-saved" | "muted";
    icon: string;
    label: string;
    /** The memory's own text. Rendered as plain text, never localized or parsed as HTML. */
    text?: string;
    detail?: string;
    /** Extra small words after the text, such as "until 01-03-2027". */
    extras?: string[];
    buttons?: UaiMemoryNoteButton[];
}

/** The memory object from a tool result, when it has an id and text. */
export function readToolMemory(value: unknown): UaiMemoryToolMemory | undefined {
    if (!value || typeof value !== "object") return undefined;
    const memory = value as Partial<UaiMemoryToolMemory>;
    return typeof memory.id === "string" && typeof memory.text === "string"
        ? (memory as UaiMemoryToolMemory)
        : undefined;
}

/** True when two memories sit in the same layer (the server's casing of space types varies). */
export function sameLayer(
    a: { spaceType?: string; spaceKey?: string; agentId?: string | null },
    b: { spaceType?: string; spaceKey?: string; agentId?: string | null },
): boolean {
    const norm = (v?: string | null) => (v ?? "").toLowerCase();
    return (
        norm(a.spaceType) === norm(b.spaceType) &&
        norm(a.spaceKey) === norm(b.spaceKey) &&
        norm(a.agentId) === norm(b.agentId)
    );
}

/**
 * Shared base of the `remember` and `forget` notes: the memory API calls, the in-place error, and the
 * note's layout. Memory text is user and model content, so it only ever reaches the page as a plain text binding.
 */
export abstract class UaiMemoryNoteBase extends UmbLitElement implements UaiAgentToolElementProps {
    @property({ type: Object })
    args: Record<string, unknown> = {};

    @property({ type: String })
    status: UaiAgentToolStatus = "pending";

    @property({ type: Object })
    result?: unknown;

    /** The chat is read-only for this viewer (a recipient, or an archived chat). */
    @property({ type: Boolean })
    readonly = false;

    protected readonly repository = new UaiMemoryRepository(this);

    @state() protected _busy = false;
    @state() protected _error?: string;

    /** The memory an earlier read or button gave us, newer than the tool result. */
    @state() protected _memory?: UaiMemoryModel;
    /** The memory is gone: the server answered 404. */
    @state() protected _gone = false;

    #refreshedFor?: string;
    /** The server's last word on whether the memory can be changed; undefined until it has given one. */
    #canEdit?: boolean;
    /** The newest read; an older one that answers late is ignored. */
    #readToken = 0;
    /** Set once this note has been seen not complete: it is being saved live, not reopened from history. */
    #sawIncomplete = false;

    protected abstract readonly toolMemory: UaiMemoryToolMemory | undefined;
    protected abstract buildView(): UaiMemoryNoteView;

    override willUpdate(changed: Map<string, unknown>) {
        super.willUpdate(changed);
        // The chat turning read-only, or back, can mean the user's role changed. What the old role was told is
        // dropped before anything renders.
        if (changed.get("readonly") !== undefined) this.#canEdit = undefined;
    }

    override updated(changed: Map<string, unknown>) {
        super.updated(changed);
        if (this.status !== "complete") this.#sawIncomplete = true;
        // A note mounted from history (or just completed) reads the memory's state now, not at save time.
        const id = this.toolMemory?.id;
        if (changed.get("readonly") !== undefined && id && id === this.#refreshedFor) void this.#refresh(id);
        if (changed.has("result") && id && id !== this.#refreshedFor) {
            this.#refreshedFor = id;
            void this.#refresh(id);
            // Only a save that finished in this session is news. Reopening a chat must not reload every list.
            if (this.#sawIncomplete && this.status === "complete") this.#announceChange();
        }
    }

    /**
     * Whether to offer the actions that change the memory. The server's answer to the newest read decides, as an
     * archived chat is read-only yet its memory can still be changed. Until there is one, a read-only chat offers
     * nothing. A button's response never decides it, as it may answer after the role has changed.
     */
    protected get canChange(): boolean {
        return this.#canEdit ?? !this.readonly;
    }

    async #refresh(id: string) {
        const token = ++this.#readToken;
        const { data, error } = await this.repository.getById(id);
        if (token !== this.#readToken) return;
        if (data) {
            this.#canEdit = data.canEdit;
            // The memory itself may be the same as before, which alone wouldn't render again.
            this.requestUpdate();
            this._memory = data;
            this._gone = false;
        } else if (isMemoryNotFound(error)) {
            this._memory = undefined;
            this._gone = true;
        }
        // Any other failure (offline, 5xx) keeps what the tool result said.
    }

    /** Runs a memory call from a button. A failure shows in the note and the buttons stay. */
    protected async run<T>(call: () => Promise<{ data?: T; error?: unknown }>): Promise<T | undefined> {
        if (this._busy) return undefined;
        this._busy = true;
        this._error = undefined;
        const { data, error } = await call();
        this._busy = false;
        if (error || data === undefined) {
            this._error = this.localize.term(memoryErrorKey(error, "uaiMemoryNote_actionFailed"));
            return undefined;
        }
        this.#announceChange();
        return data;
    }

    // Lets lists outside the chat (a shared chat's side panel) load their memories again.
    #announceChange() {
        window.dispatchEvent(new CustomEvent(UAI_MEMORY_CHANGED_EVENT));
    }

    /**
     * The name of a move target. The two personal layers have no name of their own, so they use this
     * browser's wording, and a note saved before a rename still shows the current one. Projects, chats
     * and custom layers keep the name the server sent (a project's title, say).
     */
    protected targetLabel(target: { spaceType: string; label?: string | null }): string {
        const personal = ["user", "user-agent"];
        if (personal.includes(target.spaceType.toLowerCase())) return this.layerLabel(target.spaceType);
        return target.label ?? this.layerLabel(target.spaceType);
    }

    /** Why a save failed, from the tool's reason code. An unknown code shows no reason, only "Not saved". */
    protected notSavedReason(code?: string): string | undefined {
        if (!code) return undefined;
        const hold = memoryHoldReasonKey(code);
        if (hold) return this.localize.term(hold);
        const key = `uaiMemoryNote_reason${code.replace(/(^|-)(\w)/g, (_, __, c: string) => c.toUpperCase())}`;
        const text = this.localize.term(key);
        return text === key ? undefined : text;
    }

    /** "About you", "project memory" and so on, for where a memory lives. */
    protected layerLabel(spaceType?: string): string {
        switch ((spaceType ?? "").toLowerCase()) {
            case "user":
                return this.localize.term("uaiMemoryNote_layerUser");
            case "user-agent":
                return this.localize.term("uaiMemoryNote_layerUserAgent");
            case "project":
                return this.localize.term("uaiMemoryNote_layerProject");
            case "conversation":
                return this.localize.term("uaiMemoryNote_layerConversation");
            default:
                return this.localize.term("uaiMemoryNote_layerOther");
        }
    }

    protected holdReasonText(reason?: string | null): string | undefined {
        const key = memoryHoldReasonKey(reason);
        return key ? this.localize.term(key) : undefined;
    }

    protected undoButton(onClick: () => void): UaiMemoryNoteButton {
        return { label: this.localize.term("buttons_undo"), onClick };
    }

    #renderButton(button: UaiMemoryNoteButton) {
        return html`<uui-button
            compact
            look="secondary"
            label=${button.label}
            ?disabled=${this._busy}
            @click=${() => button.onClick()}
        >
            ${button.label}
        </uui-button>`;
    }

    override render(): TemplateResult {
        const view = this.buildView();
        return html`
            <div class="memory-note ${view.variant}">
                <div class="memory-note-main">
                    <uui-icon name=${view.icon}></uui-icon>
                    <div class="memory-note-body">
                        <span
                            ><span class="memory-note-label">${view.label}</span>${view.text
                                ? html` <span class="memory-note-text">${view.text}</span>`
                                : nothing}${(view.extras ?? []).map((extra) => html` · <span>${extra}</span>`)}</span
                        >
                        ${view.detail ? html`<span class="memory-note-reason">${view.detail}</span>` : nothing}
                        ${this._error
                            ? html`<span class="memory-note-error" role="alert">${this._error}</span>`
                            : nothing}
                    </div>
                </div>
                ${view.buttons?.length
                    ? html`<div class="memory-note-actions">${view.buttons.map((b) => this.#renderButton(b))}</div>`
                    : nothing}
            </div>
        `;
    }

    static override styles = css`
        :host {
            display: block;
            flex-basis: 100%;
        }

        .memory-note {
            display: flex;
            align-items: center;
            gap: var(--uui-size-space-2);
            box-sizing: border-box;
            padding: var(--uui-size-space-2) var(--uui-size-space-3);
            background: var(--uai-chat-surface-alt, var(--uui-color-surface-alt));
            border-radius: var(--uui-border-radius);
            font-size: var(--uui-type-small-size);
            color: var(--uui-color-text);
            line-height: 1.5;
        }

        /* Icon and text move together, centered against the buttons; the icon sits on the first line of text. */
        .memory-note-main {
            display: flex;
            align-items: flex-start;
            gap: var(--uui-size-space-2);
            flex: 1;
            min-width: 0;
        }

        .memory-note-main > uui-icon {
            flex: none;
            align-self: flex-start;
            height: 1.5em;
        }

        .memory-note-body {
            display: flex;
            flex-direction: column;
            gap: var(--uui-size-space-1);
            min-width: 0;
            flex: 1;
        }

        .memory-note-label {
            font-weight: 500;
        }

        .memory-note-text {
            overflow-wrap: anywhere;
        }

        .memory-note-reason {
            color: var(--uui-color-text-alt);
        }

        .memory-note-error {
            color: var(--uui-color-danger);
        }

        /* Secondary pills, so the actions read as buttons against the note. */
        .memory-note-actions {
            display: flex;
            flex: none;
            gap: var(--uui-size-space-2);
        }

        /* compact drops the side padding to 1 step; the pills need a little more to read as buttons. */
        .memory-note-actions uui-button {
            --uui-button-padding-left-factor: 2;
            --uui-button-padding-right-factor: 2;
        }

        .memory-note.held {
            outline: 1px solid var(--uui-color-warning);
            outline-offset: -1px;
        }

        .memory-note.held .memory-note-main > uui-icon {
            color: var(--uui-color-warning-standalone);
        }

        .memory-note.not-saved {
            color: var(--uui-color-danger);
        }

        .memory-note.muted {
            color: var(--uui-color-text-alt);
        }
    `;
}
