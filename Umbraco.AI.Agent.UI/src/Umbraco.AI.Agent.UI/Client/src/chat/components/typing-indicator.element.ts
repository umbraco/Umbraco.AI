import { css, customElement, html, nothing, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";

/**
 * Says who else is typing. The live region stays in the page while nobody is, so screen readers announce
 * the text when it appears, and it only changes when the people typing do.
 */
@customElement("uai-typing-indicator")
export class UaiTypingIndicatorElement extends UmbLitElement {
    @property({ attribute: false })
    names: string[] = [];

    #text(): string {
        const [first, second, third] = this.names;
        if (third !== undefined) return this.localize.term("uaiChat_typingMany");
        if (second !== undefined) return this.localize.term("uaiChat_typingTwo", first, second);
        return first === undefined ? "" : this.localize.term("uaiChat_typingOne", first);
    }

    override render() {
        const text = this.#text();
        return html`<div class=${text ? "active" : ""} role="status" aria-live="polite">
            ${text ? html`<uui-icon name="icon-edit"></uui-icon><span>${text}</span>` : nothing}
        </div>`;
    }

    static override styles = css`
        :host {
            display: block;
        }

        div {
            display: flex;
            align-items: center;
            gap: var(--uui-size-space-2);
            padding: 0 var(--uui-size-space-5);
            font-size: 0.75rem;
            color: var(--uui-color-text-alt);
        }

        div.active {
            padding-bottom: var(--uui-size-space-2);
        }
    `;
}

export default UaiTypingIndicatorElement;

declare global {
    interface HTMLElementTagNameMap {
        "uai-typing-indicator": UaiTypingIndicatorElement;
    }
}
