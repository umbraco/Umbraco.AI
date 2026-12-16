import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import type { UmbExtensionElementInitializer } from "@umbraco-cms/backoffice/extension-api";
import type { UaiContextPickerElement } from "../../context/components/context-picker/context-picker.element.js";
import type { UaiResourceListElement } from "../../context/components/resource-list/resource-list.element.js";
import type { ManifestUaiUserProfileProperty } from "../extensions/uai-user-profile-property.extension.js";
import { personalContextRepository } from "../repository/personal-context.repository.js";
import type { UaiPersonalContextModel, UaiPersonalContextSetModel } from "../types.js";
import { UaiPersonalContextSaveQueue } from "./personal-context-save-queue.js";

const elementName = "uai-your-ai-user-profile-app";

/**
 * The "Your AI" user profile app: the user's own AI Contexts and resources, plus any rows other
 * packages add through `uaiUserProfileProperty`. There is no Save button; each change saves at once.
 */
@customElement(elementName)
export class UaiYourAiUserProfileAppElement extends UmbLitElement {
    #notificationContext?: typeof UMB_NOTIFICATION_CONTEXT.TYPE;
    #queue?: UaiPersonalContextSaveQueue;

    @state()
    private _model?: UaiPersonalContextModel;

    constructor() {
        super();
        this.consumeContext(UMB_NOTIFICATION_CONTEXT, (context) => {
            this.#notificationContext = context;
        });
        void this.#load();
    }

    async #load() {
        try {
            const model = await personalContextRepository.get();
            this.#queue = new UaiPersonalContextSaveQueue(
                { contextIds: model.contextIds, resources: model.resources },
                (set) => personalContextRepository.save(set),
                (lastSaved) => this.#onSaveFailed(lastSaved),
            );
            this._model = model;
        } catch {
            this.#notificationContext?.peek("danger", {
                data: { message: this.localize.term("uaiPersonalContext_loadFailed") },
            });
        }
    }

    #onSaveFailed(lastSaved: UaiPersonalContextSetModel) {
        if (this._model) this._model = { ...this._model, ...lastSaved };
        this.#notificationContext?.peek("danger", {
            data: { message: this.localize.term("uaiPersonalContext_saveFailed") },
        });
    }

    #change(patch: Partial<UaiPersonalContextSetModel>) {
        if (!this._model || !this.#queue) return;
        this._model = { ...this._model, ...patch };
        this.#queue.enqueue({ contextIds: this._model.contextIds, resources: this._model.resources });
    }

    #onContextsChange(event: Event) {
        const value = (event.target as UaiContextPickerElement).value;
        this.#change({ contextIds: Array.isArray(value) ? value : value ? [value] : [] });
    }

    #onResourcesChange(event: Event) {
        this.#change({ resources: (event.target as UaiResourceListElement).items });
    }

    override render() {
        if (!this._model) return html`<uui-loader-bar></uui-loader-bar>`;
        return html`
            <uui-box headline=${this.localize.term("uaiPersonalContext_yourAiHeadline")}>
                ${this._model.personalContextEnabled ? this.#renderRows(this._model) : this.#renderDisabledNote()}
                <umb-extension-slot
                    type="uaiUserProfileProperty"
                    .renderMethod=${this.#renderProperty}
                ></umb-extension-slot>
            </uui-box>
        `;
    }

    #renderRows(model: UaiPersonalContextModel) {
        return html`
            <umb-property-layout
                label=${this.localize.term("uaiPersonalContext_contextsLabel")}
                description=${this.localize.term("uaiPersonalContext_contextsDescription")}
            >
                <uai-context-picker
                    slot="editor"
                    multiple
                    compact
                    .value=${model.contextIds}
                    @change=${this.#onContextsChange}
                ></uai-context-picker>
            </umb-property-layout>
            <umb-property-layout
                label=${this.localize.term("uaiPersonalContext_resourcesLabel")}
                description=${this.localize.term("uaiPersonalContext_resourcesDescription")}
            >
                <uai-resource-list
                    slot="editor"
                    compact
                    .items=${model.resources}
                    @change=${this.#onResourcesChange}
                ></uai-resource-list>
            </umb-property-layout>
        `;
    }

    #renderDisabledNote() {
        return html`<p id="disabled-note">${this.localize.term("uaiPersonalContext_disabledNote")}</p>`;
    }

    #renderProperty = (extension: UmbExtensionElementInitializer<ManifestUaiUserProfileProperty>) => {
        const meta = extension.manifest?.meta;
        if (!meta) return nothing;
        return html`
            <umb-property-layout
                style="padding-block: var(--uui-size-space-4)"
                label=${this.localize.string(meta.label)}
                description=${meta.description ? this.localize.string(meta.description) : ""}
            >
                <div slot="editor">${extension.component}</div>
            </umb-property-layout>
        `;
    };

    static override styles = [
        UmbTextStyles,
        css`
            :host {
                display: block;
            }

            /* The CMS spaces fields 48px apart, too loose for this narrow dialog. The rows get 12px each side
               (24px between), and the box adds a little above the first and below the last. */
            uui-box {
                --uui-box-default-padding: var(--uui-size-space-2) var(--uui-size-space-5);
            }

            umb-property-layout {
                padding-block: var(--uui-size-space-4);
            }

            #disabled-note {
                margin: var(--uui-size-space-5) 0;
                color: var(--uui-color-text-alt);
            }
        `,
    ];
}

export default UaiYourAiUserProfileAppElement;

declare global {
    interface HTMLElementTagNameMap {
        [elementName]: UaiYourAiUserProfileAppElement;
    }
}
