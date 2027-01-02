import { customElement, property, state, css, html, nothing } from "@umbraco-cms/backoffice/external/lit";
import { unsafeHTML, repeat } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { parseUaiFileUrl, resolveUaiFileObjectUrl } from "@umbraco-ai/agent";
import { renderChatMarkdown, UAI_HIDDEN_IMAGE_SRC_ATTRIBUTE } from "../utils/markdown.js";
import type {
    UaiChatMessage,
    UaiInputContent,
    UaiInputContentSource,
    UaiInputContentDataSource,
    UaiInputContentUrlSource,
    UaiApprovalAnswer,
    UaiToolApproval,
} from "../types/index.js";
import type { UaiApprovalBaseConfig } from "./approval-base.element.js";

/**
 * Chat message component.
 * Renders a single message with markdown support and embedded tool status.
 */
@customElement("uai-chat-message")
export class UaiChatMessageElement extends UmbLitElement {
    @property({ type: Object })
    message!: UaiChatMessage;

    @property({ type: Boolean, attribute: "is-last-assistant-message" })
    isLastAssistantMessage = false;

    @property({ type: Boolean, attribute: "is-running" })
    isRunning = false;

    /** Read-only mode (e.g. an archived conversation): suppresses the regenerate action. */
    @property({ type: Boolean, attribute: "readonly" })
    readonly = false;

    /** Whether this user's waiting tool calls get approve and deny buttons here. */
    @property({ attribute: false })
    canAnswerApprovals = false;

    /** A live approval card for this message is showing, and it has the buttons. */
    @property({ attribute: false })
    hasLiveApproval = false;

    /** Answers chosen so far. Every waiting call of one reply is answered before any is sent. */
    @state()
    private _approvalAnswers: ReadonlyMap<string, boolean> = new Map();

    /** Card settings by call id, kept so a render doesn't rebuild a card and lose what was typed in it. */
    #approvalCards = new Map<string, { key: string; config: UaiApprovalBaseConfig }>();

    /**
     * Object URLs for stored files, keyed by their server URL. Stored files sit behind the
     * authenticated management API, so their bytes are fetched with the access token and rendered
     * from an object URL rather than by pointing `<img src>` at the endpoint.
     */
    @state()
    private _objectUrls: Record<string, string> = {};

    /** Server URLs already requested, so a re-render does not refetch. */
    #requestedUrls = new Set<string>();

    /** Outside image URLs in the message text that the user chose to show. */
    @state()
    private _shownImageUrls: ReadonlySet<string> = new Set<string>();

    #onMarkdownClick = (event: Event) => {
        const button = (event.target as Element | null)?.closest(`[${UAI_HIDDEN_IMAGE_SRC_ATTRIBUTE}]`);
        const src = button?.getAttribute(UAI_HIDDEN_IMAGE_SRC_ATTRIBUTE);
        if (!src) {
            return;
        }

        this._shownImageUrls = new Set([...this._shownImageUrls, src]);
    };

    override disconnectedCallback() {
        super.disconnectedCallback();

        // Object URLs pin their blob in memory until revoked.
        for (const objectUrl of Object.values(this._objectUrls)) {
            URL.revokeObjectURL(objectUrl);
        }

        this._objectUrls = {};
        this.#requestedUrls.clear();
    }

    async #requestObjectUrl(serverUrl: string) {
        if (this.#requestedUrls.has(serverUrl)) {
            return;
        }

        this.#requestedUrls.add(serverUrl);

        const objectUrl = await resolveUaiFileObjectUrl(serverUrl);
        if (!objectUrl) {
            return;
        }

        // The element may have been torn down while the fetch was in flight.
        if (!this.isConnected) {
            URL.revokeObjectURL(objectUrl);
            return;
        }

        this._objectUrls = { ...this._objectUrls, [serverUrl]: objectUrl };
    }

    #renderAgentAttribution() {
        if (this.message.role !== "assistant" || !this.message.agentName) {
            return html``;
        }

        return html`<div class="agent-attribution">
            <uui-icon name="icon-bot"></uui-icon>
            ${this.message.agentName}
        </div>`;
    }

    #renderContent() {
        const isUser = this.message.role === "user";

        // Render multimodal content parts if present
        if (isUser && this.message.contentParts?.length) {
            const textParts = this.message.contentParts.filter((p) => p.type === "text");
            const mediaParts = this.message.contentParts.filter((p) => p.type !== "text");
            const textContent = textParts.map((p) => (p as { text: string }).text).join("");

            return html`
                ${textContent ? html`<p>${textContent}</p>` : ""}
                ${mediaParts.length
                    ? html`<div class="attachments">${mediaParts.map((part) => this.#renderMediaPart(part))}</div>`
                    : ""}
            `;
        }

        if (!this.message.content) {
            return html``;
        }

        if (isUser) {
            return html`<p>${this.message.content}</p>`;
        }

        const markdownHtml = renderChatMarkdown(this.message.content, {
            shownImageUrls: this._shownImageUrls,
            hiddenImageLabel: (host) =>
                this.localize.termOrDefault("uaiChat_showImageFrom", `Show image from ${host}`, host),
        });
        return html`<div class="markdown-content" @click=${this.#onMarkdownClick}>${unsafeHTML(markdownHtml)}</div>`;
    }

    #renderMediaPart(part: UaiInputContent) {
        if (part.type === "text") {
            return html``;
        }

        const source = (part as { source: UaiInputContentSource }).source;
        const metadata = (part as { metadata?: Record<string, unknown> }).metadata;
        const filename = typeof metadata?.filename === "string" ? metadata.filename : undefined;

        if (part.type === "image") {
            const src = this.#sourceToImageSrc(source);
            if (src) {
                return html`<img class="inline-image" src=${src} alt=${filename ?? "Attached image"} />`;
            }

            // A stored image resolves asynchronously. Hold the space with a placeholder rather than
            // falling through to the generic file chip and then swapping to an image.
            if (source.type === "url") {
                return html`
                    <div class="inline-image-loading">
                        <uui-loader></uui-loader>
                    </div>
                `;
            }
        }

        return html`
            <div class="file-chip">
                <uui-icon name="icon-document"></uui-icon>
                <span>${filename ?? "File"}</span>
            </div>
        `;
    }

    #sourceToImageSrc(source: UaiInputContentSource): string | undefined {
        if (source.type === "data") {
            const data = source as UaiInputContentDataSource;
            return `data:${data.mimeType};base64,${data.value}`;
        }

        if (source.type === "url") {
            const serverUrl = (source as UaiInputContentUrlSource).value;

            // Only URLs from the stored-file endpoint resolve to an object URL. Anything else —
            // an externally hosted image, say — is rendered directly.
            if (!parseUaiFileUrl(serverUrl)) {
                return serverUrl;
            }

            // Fetched on first render and cached; the object URL arrives via _objectUrls and
            // re-renders this message.
            void this.#requestObjectUrl(serverUrl);
            return this._objectUrls[serverUrl];
        }

        return undefined;
    }

    #renderToolCalls() {
        if (!this.message.toolCalls?.length) {
            return html``;
        }

        return html`
            <div class="tool-calls">
                ${repeat(
                    this.message.toolCalls,
                    (tc) => tc.id,
                    (tc) => html`<uai-tool-renderer .toolCall=${tc} ?readonly=${this.readonly}></uai-tool-renderer>`,
                )}
            </div>
        `;
    }

    #isAnswerable(approval: UaiToolApproval): boolean {
        return (
            approval.status === "Waiting" &&
            approval.isCurrentUser &&
            this.canAnswerApprovals &&
            !this.hasLiveApproval &&
            !this.readonly
        );
    }

    #answer(toolCallId: string, approved: boolean) {
        this._approvalAnswers = new Map(this._approvalAnswers).set(toolCallId, approved);

        const waiting = (this.message.toolApprovals ?? []).filter((a) => this.#isAnswerable(a));
        if (!waiting.every((a) => this._approvalAnswers.has(a.toolCallId))) return;

        const answers: UaiApprovalAnswer[] = waiting.map((a) => ({
            toolCallId: a.toolCallId,
            approved: this._approvalAnswers.get(a.toolCallId)!,
        }));
        this._approvalAnswers = new Map();
        this.dispatchEvent(new CustomEvent("approval-respond", { detail: answers }));
    }

    #approvalText(approval: UaiToolApproval): string | undefined {
        const { status, cancelReason, isCurrentUser } = approval;
        const term = (key: string, ...args: unknown[]) => this.localize.term(key, ...args);
        const name = approval.userName || term("uaiChat_approvalSomeone");

        switch (status) {
            case "Waiting":
                if (isCurrentUser) return term("uaiChat_approvalWaitingForYou");
                return approval.userName
                    ? term("uaiChat_approvalWaitingFor", name)
                    : term("uaiChat_approvalWaitingUnknown");
            case "Denied":
                return isCurrentUser ? term("uaiChat_approvalDeniedByYou") : term("uaiChat_approvalDeniedBy", name);
            case "Cancelled":
                if (cancelReason === "SameAction") return term("uaiChat_approvalCancelledSameAction");
                if (cancelReason === "AccessChanged") return term("uaiChat_approvalCancelledAccessChanged");
                if (cancelReason !== "NotAnswered") return term("uaiChat_approvalCancelled");
                return isCurrentUser
                    ? term("uaiChat_approvalCancelledNotAnsweredByYou")
                    : term("uaiChat_approvalCancelledNotAnswered", name);
            case "Unconfirmed":
                return term("uaiChat_approvalUnconfirmed");
            default:
                return undefined;
        }
    }

    #approvalCard(approval: UaiToolApproval, severalWait: boolean): UaiApprovalBaseConfig {
        const call = this.message.toolCalls?.find((tc) => tc.id === approval.toolCallId);
        const name = call?.name ?? approval.toolCallId;
        const args = call?.arguments && call.arguments !== "{}" ? call.arguments : undefined;
        // Without the request's own title nobody knows whether it wanted a typed phrase, so it can only be denied.
        const denyOnly = !approval.title;
        const config = {
            denyOnly,
            title: approval.title ?? name,
            message: denyOnly
                ? [args, this.localize.term("uaiChat_approvalDenyOnly")].filter(Boolean).join(" ")
                : (approval.message ?? args),
            confirmPhrase: approval.confirmPhrase,
            approveName: severalWait ? this.localize.term("uaiChat_approvalApproveTool", name) : undefined,
            denyName: severalWait ? this.localize.term("uaiChat_approvalDenyTool", name) : undefined,
        };

        const key = JSON.stringify(config);
        let card = this.#approvalCards.get(approval.toolCallId);
        if (card?.key !== key) {
            card = { key, config: { elementAlias: "Uai.AgentApprovalElement.Default", config } };
            this.#approvalCards.set(approval.toolCallId, card);
        }
        return card.config;
    }

    #renderApproval(approval: UaiToolApproval) {
        const text = this.#approvalText(approval);
        if (!text) return nothing;

        const answerable = this.#isAnswerable(approval);
        const answered = answerable && this._approvalAnswers.has(approval.toolCallId);

        const severalWait = (this.message.toolApprovals ?? []).filter((a) => this.#isAnswerable(a)).length > 1;

        return html`<div class="approval">
            <div class="approval-text">
                <uui-icon name=${approval.status === "Waiting" ? "icon-time" : "icon-info"}></uui-icon>
                <span>${answered ? this.localize.term("uaiChat_approvalAnswered") : text}</span>
            </div>
            ${answerable && !answered
                ? html`<uai-approval-base
                      .config=${this.#approvalCard(approval, severalWait)}
                      .onResponse=${(response: unknown) =>
                          this.#answer(approval.toolCallId, (response as { approved?: boolean }).approved === true)}
                  ></uai-approval-base>`
                : nothing}
        </div>`;
    }

    #renderSender() {
        const sender = this.message.sender;
        if (this.message.role !== "user" || !sender || sender.isCurrentUser) return nothing;

        return html`<div class="agent-attribution">
            <uui-icon name="icon-user"></uui-icon>
            ${sender.name}
        </div>`;
    }

    #renderActions() {
        if (this.message.role !== "assistant" || !this.message.content?.trim()) {
            return html``;
        }

        const isHidden = this.isRunning && this.isLastAssistantMessage;
        const visibilityClass = isHidden ? "hidden" : this.isLastAssistantMessage ? "always-visible" : "";

        return html`
            <div class="message-actions ${visibilityClass}">
                ${this.isLastAssistantMessage && !this.readonly
                    ? html`<uai-message-regenerate-button></uai-message-regenerate-button>`
                    : ""}
                <uai-message-copy-button .content=${this.message.content}></uai-message-copy-button>
            </div>
        `;
    }

    override render() {
        if (this.message.role === "tool") {
            return html``;
        }

        const fromAnother = this.message.role === "user" && this.message.sender?.isCurrentUser === false;

        return html`
            <div class="message ${this.message.role} ${fromAnother ? "other" : ""}">
                <div class="message-content">
                    ${this.#renderSender()} ${this.#renderAgentAttribution()} ${this.#renderContent()}
                    ${this.#renderToolCalls()}
                    ${(this.message.toolApprovals ?? []).map((approval) => this.#renderApproval(approval))}
                    ${this.#renderActions()}
                </div>
            </div>
        `;
    }

    static override styles = css`
        :host {
            display: block;
        }

        .message {
            display: flex;
            gap: var(--uui-size-space-3);
            padding: var(--uui-size-space-3);
            padding-bottom: 0;
        }

        .message.user {
            flex-direction: row-reverse;
        }

        .message-content {
            flex: 1;
            max-width: 90%;
            overflow-wrap: break-word;
        }

        .message.user .message-content {
            text-align: right;
        }

        .message.user .message-content p {
            background: var(--uui-color-selected);
            color: var(--uui-color-selected-contrast);
            padding: var(--uui-size-space-2) var(--uui-size-space-3);
            border-radius: var(--uui-border-radius);
            display: inline-block;
            margin: 0;
        }

        .message.user.other .message-content p {
            background: var(--uui-color-current);
            color: var(--uui-color-current-contrast);
        }

        .approval {
            display: flex;
            flex-direction: column;
            align-items: flex-start;
            gap: var(--uui-size-space-2);
            margin-top: var(--uui-size-space-2);
            font-size: var(--uui-type-small-size);
            color: var(--uui-color-text-alt);
        }

        .approval-text {
            display: flex;
            align-items: center;
            gap: var(--uui-size-space-2);
        }

        .approval uai-approval-base {
            padding: var(--uui-size-space-5);
            background: var(--uai-chat-surface-alt, var(--uui-color-surface-alt));
            border-radius: var(--uui-border-radius);
            color: var(--uui-color-text);
            font-size: var(--uui-type-default-size);
            text-align: left;
        }

        .markdown-content {
            background: var(--uai-chat-surface-alt, var(--uui-color-surface-alt));
            padding: var(--uui-size-space-3);
            border-radius: var(--uui-border-radius);
        }

        .markdown-content :first-child {
            margin-top: 0;
        }

        .markdown-content :last-child {
            margin-bottom: 0;
        }

        .markdown-content img {
            max-width: 100%;
            height: auto;
        }

        .markdown-content [data-uai-image-src] {
            margin: var(--uui-size-space-1) 0;
        }

        .markdown-content pre {
            background: var(--uui-color-surface-emphasis);
            padding: var(--uui-size-space-3);
            border-radius: var(--uui-border-radius);
            overflow-x: auto;
        }

        .markdown-content code {
            font-family: var(--uui-font-monospace);
            font-size: 0.9em;
        }

        .markdown-content p code {
            background: var(--uui-color-surface-emphasis);
            padding: 2px 6px;
            border-radius: 3px;
        }

        .markdown-content ul,
        .markdown-content ol {
            padding-left: var(--uui-size-space-6);
            margin-top: var(--uui-size-space-2);
            margin-bottom: var(--uui-size-space-2);
        }

        .markdown-content h1,
        .markdown-content h2,
        .markdown-content h3,
        .markdown-content h4 {
            margin-top: var(--uui-size-space-4);
            margin-bottom: var(--uui-size-space-2);
            font-size: 1.2em;
        }

        .markdown-content h1 {
            font-size: 1.4em;
            line-height: 1.2;
        }

        /* A wide table scrolls sideways inside the message instead of stretching it. */
        .markdown-content table {
            display: block;
            max-width: 100%;
            width: max-content;
            overflow-x: auto;
            margin: var(--uui-size-space-3) 0;
            border: 1px solid var(--uui-color-border);
            border-radius: var(--uui-border-radius);
            border-spacing: 0;
            background: var(--uui-color-surface);
            font-size: 0.95em;
        }

        .markdown-content th,
        .markdown-content td {
            padding: var(--uui-size-space-2) var(--uui-size-space-3);
            vertical-align: top;
        }

        /* Keep the column alignment markdown asks for (:---: and ---:). */
        .markdown-content th:not([align]),
        .markdown-content td:not([align]) {
            text-align: left;
        }

        .markdown-content th {
            background: var(--uui-color-surface-alt);
            border-bottom: 1px solid var(--uui-color-border);
            font-weight: 700;
            white-space: nowrap;
        }

        .markdown-content tbody tr + tr td {
            border-top: 1px solid var(--uui-color-divider);
        }

        .attachments {
            display: flex;
            flex-wrap: wrap;
            gap: var(--uui-size-space-1);
            margin-top: var(--uui-size-space-1);
            justify-content: flex-end;
        }

        .inline-image {
            max-width: 200px;
            max-height: 200px;
            border-radius: var(--uui-border-radius);
            border: 1px solid var(--uui-color-border);
            display: block;
            margin-top: var(--uui-size-space-1);
        }

        .inline-image-loading {
            width: 200px;
            height: 100px;
            border-radius: var(--uui-border-radius);
            border: 1px solid var(--uui-color-border);
            margin-top: var(--uui-size-space-1);
            display: flex;
            align-items: center;
            justify-content: center;
        }

        .file-chip {
            display: inline-flex;
            align-items: center;
            gap: var(--uui-size-space-1);
            padding: var(--uui-size-space-1) var(--uui-size-space-2);
            background: var(--uai-chat-surface-alt, var(--uui-color-surface-alt));
            border: 1px solid var(--uui-color-border);
            border-radius: var(--uui-border-radius);
            font-size: 0.8rem;
            margin-top: var(--uui-size-space-1);
            font-style: italic;
            opacity: 0.8;
        }

        .tool-calls {
            margin-top: var(--uui-size-space-2);
            display: flex;
            flex-wrap: wrap;
            gap: var(--uui-size-space-2);
        }

        .message-actions {
            display: flex;
            gap: var(--uui-size-space-1);
            margin-top: var(--uui-size-space-1);
            opacity: 0;
            transition: opacity 0.15s ease;
        }

        .message:hover .message-actions,
        .message-actions.always-visible {
            opacity: 1;
        }

        .message-actions.hidden {
            visibility: hidden;
        }

        .agent-attribution {
            font-size: 0.75rem;
            color: var(--uui-color-text-alt);
            margin-bottom: var(--uui-size-space-1);
            display: block;
            opacity: 0.8;
        }
    `;
}

export default UaiChatMessageElement;

declare global {
    interface HTMLElementTagNameMap {
        "uai-chat-message": UaiChatMessageElement;
    }
}
