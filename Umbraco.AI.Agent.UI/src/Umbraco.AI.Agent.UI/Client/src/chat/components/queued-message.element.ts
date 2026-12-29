import { css, customElement, html, nothing, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { UaiQueuedMessage } from "../types/index.js";

/**
 * A message waiting for its turn, greyed under the thread.
 *
 * @fires queued-edit - The user wants their queued message back in the composer, detail: its id
 * @fires queued-delete - The user wants their queued message removed, detail: its id
 */
@customElement("uai-queued-message")
export class UaiQueuedMessageElement extends UmbLitElement {
    @property({ attribute: false })
    item!: UaiQueuedMessage;

    #ask(action: "edit" | "delete") {
        this.dispatchEvent(new CustomEvent(`queued-${action}`, { detail: this.item.id }));
    }

    #renderButton(action: "edit" | "delete", icon: string, label: string) {
        return html`<uui-button compact label=${label} title=${label} @click=${() => this.#ask(action)}>
            <uui-icon name=${icon}></uui-icon>
        </uui-button>`;
    }

    override render() {
        const { text, attachmentNames, senderName, isCurrentUser, waitingForApproval } = this.item;
        const name = isCurrentUser ? this.localize.term("uaiChat_queuedYou") : senderName;
        // Only the sender has something to do about it; everyone else just sees it queued.
        const queued = this.localize.term(
            isCurrentUser && waitingForApproval ? "uaiChat_queuedWaitingForApproval" : "uaiChat_queued",
        );

        return html`
            <div class="message ${isCurrentUser ? "" : "other"}">
                <div class="attribution">
                    <uui-icon name="icon-time"></uui-icon>
                    <span>${name ? `${name} · ${queued}` : queued}</span>
                    ${isCurrentUser
                        ? html`${this.#renderButton("edit", "icon-edit", this.localize.term("uaiChat_queuedEdit"))}
                          ${this.#renderButton("delete", "icon-trash", this.localize.term("uaiChat_queuedDelete"))}`
                        : nothing}
                </div>
                <div class="bubble">
                    ${text ? html`<p>${text}</p>` : nothing}
                    ${(attachmentNames ?? []).map(
                        (file) => html`<p><uui-icon name="icon-document"></uui-icon> ${file}</p>`,
                    )}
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
            flex-direction: column;
            align-items: flex-end;
            gap: var(--uui-size-space-1);
            padding: var(--uui-size-space-3) var(--uui-size-space-3) 0;
        }

        .attribution {
            display: flex;
            align-items: center;
            gap: var(--uui-size-space-1);
            font-size: 0.75rem;
            color: var(--uui-color-text-alt);
        }

        .bubble {
            max-width: 90%;
            padding: var(--uui-size-space-2) var(--uui-size-space-3);
            border-radius: var(--uui-border-radius);
            background: var(--uui-color-selected);
            color: var(--uui-color-selected-contrast);
            opacity: 0.55;
            overflow-wrap: anywhere;
        }

        .other .bubble {
            background: var(--uui-color-current);
            color: var(--uui-color-current-contrast);
        }

        p {
            margin: 0;
            white-space: pre-wrap;
        }
    `;
}

export default UaiQueuedMessageElement;

declare global {
    interface HTMLElementTagNameMap {
        "uai-queued-message": UaiQueuedMessageElement;
    }
}
