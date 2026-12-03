import { css, html, customElement, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";

/**
 * Shows an agent's instructions as one box: the template's instructions as a muted, read-only block on
 * top, and the slotted editor for the site's own text below it. The editor stays a plain
 * `umb-input-markdown` in the slot, so typing, pasting, undo and validation work as they do elsewhere.
 *
 * Without `templateInstructions` it renders only the slot.
 *
 * @slot - The editor for the site's own instructions.
 */
@customElement("uai-agent-instructions-input")
export class UaiAgentInstructionsInputElement extends UmbLitElement {
    /** The template's instructions, shown read-only above the site's own. */
    @property({ type: String, attribute: false })
    templateInstructions?: string;

    /** The template's name, shown on the read-only block. */
    @property({ type: String, attribute: false })
    templateName?: string;

    override render() {
        if (!this.templateInstructions) return html`<slot></slot>`;

        const heading = this.templateName ? `From template: ${this.templateName}` : "From template";
        return html`
            <div id="template" role="note" aria-label=${heading}>
                <div id="heading"><uui-icon name="icon-lock"></uui-icon> ${heading}</div>
                <div id="text">${this.templateInstructions}</div>
            </div>
            <div id="site-hint">Your instructions below are added after the template's.</div>
            <slot></slot>
        `;
    }

    static override styles = [
        UmbTextStyles,
        css`
            :host {
                display: block;
            }

            /* Sits flush on top of the editor's own border, so the two read as one box. */
            #template {
                border: 1px solid var(--uui-color-border);
                border-bottom: none;
                border-radius: var(--uui-border-radius) var(--uui-border-radius) 0 0;
                background: var(--uui-color-surface-alt);
                color: var(--uui-color-text-alt);
                padding: var(--uui-size-space-3) var(--uui-size-space-4);
                max-height: 240px;
                overflow-y: auto;
            }

            #heading {
                font-size: var(--uui-type-small-size);
                font-weight: 700;
                margin-bottom: var(--uui-size-space-2);
            }

            #text {
                white-space: pre-wrap;
                font-family: var(--uui-font-monospace, monospace);
                font-size: var(--uui-type-small-size);
            }

            #site-hint {
                border-left: 1px solid var(--uui-color-border);
                border-right: 1px solid var(--uui-color-border);
                background: var(--uui-color-surface-alt);
                color: var(--uui-color-text-alt);
                font-size: var(--uui-type-small-size);
                padding: 0 var(--uui-size-space-4) var(--uui-size-space-2);
            }
        `,
    ];
}

export default UaiAgentInstructionsInputElement;

declare global {
    interface HTMLElementTagNameMap {
        "uai-agent-instructions-input": UaiAgentInstructionsInputElement;
    }
}
