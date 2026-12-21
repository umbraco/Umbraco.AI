import { css, customElement, html, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import { myMemoryStore } from "./my-memory.store.js";
import type { UaiMyMemoryModel } from "../types.js";

const elementName = "uai-my-memory-switch";

/**
 * The personal memory switch: the editor of a `uaiUserProfileProperty` row in core's "Your AI" box.
 * Saves at once; under the Not allowed policy the switch gives way to a note.
 */
@customElement(elementName)
export class UaiMyMemorySwitchElement extends UmbLitElement {
    #notificationContext?: typeof UMB_NOTIFICATION_CONTEXT.TYPE;

    @state() private _model?: UaiMyMemoryModel;

    constructor() {
        super();
        this.consumeContext(UMB_NOTIFICATION_CONTEXT, (context) => {
            this.#notificationContext = context;
        });
        this.observe(myMemoryStore.model, (model) => (this._model = model));
        void this.#load();
    }

    async #load() {
        const { error } = await myMemoryStore.load(this);
        if (error) this.#fail("uaiMemory_loadFailed");
    }

    #fail(key: string) {
        this.#notificationContext?.peek("danger", { data: { message: this.localize.term(key) } });
    }

    async #onChange(event: Event) {
        event.stopPropagation();
        const checked = (event.target as HTMLElement & { checked?: boolean }).checked ?? false;
        const { error } = await myMemoryStore.setAboutYouEnabled(this, checked);
        if (error) this.#fail("uaiMemory_preferenceSaveFailed");
    }

    override render() {
        if (!this._model) return html`<uui-loader-bar></uui-loader-bar>`;
        if (this._model.personalMemoryPolicy.toLowerCase() === "notallowed") {
            return html`<p id="not-allowed-note">${this.localize.term("uaiMemory_personalNotAllowedNote")}</p>`;
        }
        // The row above already shows this text as its label, so an empty label slot hides the toggle's own
        // copy. The label still reaches screen readers as the input's aria-label.
        return html`<uui-toggle
            label=${this.localize.term("uaiMemory_personalSwitchLabel")}
            ?checked=${this._model.aboutYouEnabled}
            ?disabled=${!this._model.siteMemoryEnabled}
            @change=${this.#onChange}
            ><span></span
        ></uui-toggle>`;
    }

    static override styles = [
        css`
            :host {
                display: block;
            }

            #not-allowed-note {
                margin: 0;
                color: var(--uui-color-text-alt);
            }
        `,
    ];
}

export default UaiMyMemorySwitchElement;

declare global {
    interface HTMLElementTagNameMap {
        [elementName]: UaiMyMemorySwitchElement;
    }
}
