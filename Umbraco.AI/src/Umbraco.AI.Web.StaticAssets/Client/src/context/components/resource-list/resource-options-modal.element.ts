import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import type { UaiContextResourceInjectionMode } from "../../types.js";
import type { UaiContextResourceMeasurementModel } from "../../../context-resource-type/types.js";
import {
    UAI_MEDIA_RESOURCE_SETTINGS_KEY,
    UAI_MEDIA_RESOURCE_TYPE_ID,
} from "../../../context-resource-type/constants.js";
import { UaiContextResourceTypeDetailRepository } from "../../../context-resource-type/repository/detail/context-resource-type-detail.repository.js";
import type {
    UaiResourceOptionsModalData,
    UaiResourceOptionsModalValue,
    UaiResourceOptionsData,
} from "./resource-options-modal.token.js";
import type { UaiModelEditorChangeEventDetail } from "../../../core/components/exports.js";

const elementName = "uai-resource-options-modal";

/** How long the settings must be still before the size is measured again. */
const MEASURE_DEBOUNCE_MS = 500;

type UaiSizeState =
    | { kind: "measuring" }
    | { kind: "noFile" }
    | { kind: "unknown" }
    | { kind: "result"; measurement: UaiContextResourceMeasurementModel };

@customElement(elementName)
export class UaiResourceOptionsModalElement extends UmbModalBaseElement<
    UaiResourceOptionsModalData,
    UaiResourceOptionsModalValue
> {
    @state()
    private _resourceName = "";

    @state()
    private _resourceDescription = "";

    @state()
    private _resourceSettings: Record<string, unknown> = {};

    @state()
    private _descriptionTouched = false;

    @state()
    private _injectionMode: UaiContextResourceInjectionMode = "Always";

    @state()
    private _size: UaiSizeState = { kind: "measuring" };

    #repository = new UaiContextResourceTypeDetailRepository(this);
    #measureTimer?: ReturnType<typeof setTimeout>;
    #measureSequence = 0;

    override connectedCallback() {
        super.connectedCallback();

        // Populate from existing resource if editing
        if (this.data?.resource) {
            this._resourceName = this.data.resource.name;
            this._resourceDescription = this.data.resource.description ?? "";
            this._resourceSettings = this.data.resource.settings ?? {};
            this._injectionMode = this.data.resource.injectionMode;
        } else {
            // Default name from resource type
            this._resourceName = this.data?.resourceType?.name ?? "New Resource";
            this._injectionMode = this.data?.resourceType?.defaultInjectionMode ?? "Always";
        }

        void this.#measure();
    }

    override disconnectedCallback() {
        super.disconnectedCallback();
        clearTimeout(this.#measureTimer);
        // Invalidate any request still in flight.
        this.#measureSequence++;
    }

    #hasNoFilePicked() {
        if (this.data?.resourceType?.id !== UAI_MEDIA_RESOURCE_TYPE_ID) return false;
        const media = this._resourceSettings[UAI_MEDIA_RESOURCE_SETTINGS_KEY];
        return !Array.isArray(media) || media.length === 0;
    }

    async #measure() {
        const sequence = ++this.#measureSequence;
        const resourceTypeId = this.data?.resourceType?.id;
        if (!resourceTypeId) {
            this._size = { kind: "unknown" };
            return;
        }

        if (this.#hasNoFilePicked()) {
            this._size = { kind: "noFile" };
            return;
        }

        this._size = { kind: "measuring" };

        const { data, error } = await this.#repository.measure(resourceTypeId, this._resourceSettings);
        const state: UaiSizeState = error || !data ? { kind: "unknown" } : { kind: "result", measurement: data };

        // A newer check has started since this one; its answer is the one to show.
        if (sequence !== this.#measureSequence) return;
        this._size = state;
    }

    #scheduleMeasure() {
        clearTimeout(this.#measureTimer);
        this.#measureTimer = setTimeout(() => void this.#measure(), MEASURE_DEBOUNCE_MS);
    }

    #isDescriptionMissing() {
        return this._injectionMode === "OnDemand" && !this._resourceDescription.trim();
    }

    #handleSubmit() {
        if (!this._resourceName.trim()) return;
        if (this.#isDescriptionMissing()) {
            this._descriptionTouched = true;
            return;
        }

        const resource: UaiResourceOptionsData = {
            name: this._resourceName.trim(),
            description: this._resourceDescription.trim() || null,
            settings: this._resourceSettings,
            injectionMode: this._injectionMode,
        };

        this.modalContext?.setValue({ resource });
        this.modalContext?.submit();
    }

    #handleCancel() {
        this.modalContext?.reject();
    }

    #onNameChange(e: Event) {
        this._resourceName = (e.target as HTMLInputElement).value;
    }

    #onDescriptionChange(e: Event) {
        this._resourceDescription = (e.target as HTMLInputElement).value;
    }

    #onDescriptionBlur() {
        this._descriptionTouched = true;
    }

    #onSettingsChange(e: CustomEvent<UaiModelEditorChangeEventDetail>) {
        this._resourceSettings = e.detail.model;
        this.#scheduleMeasure();
    }

    #onInjectionModeChange(e: Event) {
        this._injectionMode = (e.target as HTMLSelectElement).value as UaiContextResourceInjectionMode;
    }

    #renderSize() {
        const size = this._size;
        switch (size.kind) {
            case "measuring":
                return html`${this.localize.term("uaiContext_sizeMeasuring")}`;
            case "noFile":
                return html`${this.localize.term("uaiContext_sizePickFile")}`;
            case "unknown":
                return html`${this.localize.term("uaiContext_sizeUnknown")}`;
            case "result":
                return this.#renderMeasurement(size.measurement);
        }
    }

    #renderMeasurement({ status, words, detail }: UaiContextResourceMeasurementModel) {
        // The headline is localized from the status and numbers. The server's detail line names the
        // file and page count, which the response has no numeric fields for, so it is shown as is.
        const detailLine = detail ? html`<div class="size-detail">${detail}</div>` : nothing;
        switch (status) {
            case "ok":
                return html`<strong>${this.localize.term("uaiContext_sizeWords", words ?? 0)}</strong>${detailLine}`;
            case "empty":
                return html`<strong>${this.localize.term("uaiContext_sizeEmpty")}</strong>${detailLine}`;
            case "unsupported":
                return html`<strong>${this.localize.term("uaiContext_sizeUnsupported")}</strong>${detailLine}`;
            case "unavailable":
                return html`${this.localize.term("uaiContext_sizeUnavailable")}`;
            case "tooLarge":
                return html`${this.localize.term("uaiContext_sizeTooLarge")}`;
            default:
                return html`${this.localize.term("uaiContext_sizeUnknown")}`;
        }
    }

    #renderAlwaysWarning() {
        if (this._injectionMode !== "Always" || this._size.kind !== "result") return nothing;
        const { characters, words, alwaysLimitCharacters } = this._size.measurement;
        if (typeof characters !== "number" || characters <= alwaysLimitCharacters) return nothing;

        // Express the character limit in words using this file's own words-per-character ratio.
        const limitWords = words && words > 0 ? Math.round((alwaysLimitCharacters * words) / characters) : null;
        const message =
            limitWords !== null
                ? this.localize.term("uaiContext_alwaysTooBigWords", limitWords)
                : this.localize.term("uaiContext_alwaysTooBigCharacters", alwaysLimitCharacters);
        return html`<div id="always-warning" class="always-warning-text">${message}</div>`;
    }

    override render() {
        const isEditing = !!this.data?.resource;
        const headline = isEditing
            ? `Edit ${this.data?.resourceType?.name ?? "Resource"}`
            : `Add ${this.data?.resourceType?.name ?? "Resource"}`;

        const descriptionRequired = this._injectionMode === "OnDemand";
        const descriptionInvalid = this._descriptionTouched && this.#isDescriptionMissing();

        return html`
            <umb-body-layout headline=${headline}>
                <div>
                    <uui-box headline="General">
                        <umb-property-layout
                            label="Name"
                            description="The name of the resource as referenced by AI models."
                        >
                            <div slot="editor">
                                <uui-input
                                    id="name"
                                    .value=${this._resourceName}
                                    @input=${this.#onNameChange}
                                    placeholder="Enter resource name"
                                    required
                                ></uui-input>
                            </div>
                        </umb-property-layout>

                        <umb-property-layout
                            label="Description"
                            description=${descriptionRequired
                                ? this.localize.term("uaiContext_descriptionRequiredHelp")
                                : "An optional description for the resource."}
                            ?mandatory=${descriptionRequired}
                            ?invalid=${descriptionInvalid}
                        >
                            <div slot="editor">
                                <uui-input
                                    id="description"
                                    .value=${this._resourceDescription}
                                    @input=${this.#onDescriptionChange}
                                    @blur=${this.#onDescriptionBlur}
                                    placeholder="Enter description"
                                ></uui-input>
                                ${descriptionInvalid
                                    ? html`<div class="description-error">
                                          ${this.localize.term("uaiContext_descriptionRequiredError")}
                                      </div>`
                                    : nothing}
                            </div>
                        </umb-property-layout>

                        <umb-property-layout
                            label="Injection Mode"
                            description="How this resource should be injected into AI requests"
                        >
                            <div slot="editor">
                                <uui-select
                                    id="injectionMode"
                                    .value=${this._injectionMode}
                                    .options=${[
                                        {
                                            value: "Always",
                                            name: " Always - Include in every request",
                                            selected: this._injectionMode === "Always",
                                        },
                                        {
                                            value: "OnDemand",
                                            name: "On-Demand - Available via tool for LLM to retrieve",
                                            selected: this._injectionMode === "OnDemand",
                                        },
                                    ]}
                                    @change=${this.#onInjectionModeChange}
                                >
                                </uui-select>
                                ${this.#renderAlwaysWarning()}
                            </div>
                        </umb-property-layout>

                        <umb-property-layout
                            label=${this.localize.term("uaiContext_sizeLabel")}
                            description=${this.localize.term("uaiContext_sizeDescription")}
                        >
                            <div slot="editor" id="size">${this.#renderSize()}</div>
                        </umb-property-layout>
                    </uui-box>

                    <uai-model-editor
                        .schema=${this.data?.resourceType?.settingsSchema}
                        .model=${this._resourceSettings}
                        @change=${this.#onSettingsChange}
                        default-group="#uaiFieldGroups_settingsLabel"
                        style="margin-top: var(--uui-size-layout-1);"
                    >
                    </uai-model-editor>
                </div>
                <div slot="actions">
                    <uui-button label="Cancel" @click=${this.#handleCancel}> Cancel </uui-button>
                    <uui-button
                        look="primary"
                        color="positive"
                        label=${isEditing ? "Save" : "Add"}
                        @click=${this.#handleSubmit}
                        ?disabled=${!this._resourceName.trim() || this.#isDescriptionMissing()}
                    >
                        ${isEditing ? "Save" : "Add"}
                    </uui-button>
                </div>
            </umb-body-layout>
        `;
    }

    static override styles = [
        css`
            #main {
                padding: var(--uui-size-layout-1);
            }

            uui-box {
                --uui-box-default-padding: 0 var(--uui-size-space-5);
            }
            uui-box:not(:first-child) {
                margin-top: var(--uui-size-layout-1);
            }

            uui-form-layout-item {
                margin-bottom: var(--uui-size-space-5);
            }

            .size-detail {
                color: var(--uui-color-text-alt);
                margin-top: var(--uui-size-space-1);
            }

            .description-error {
                color: var(--uui-color-danger);
                margin-top: var(--uui-size-space-1);
            }

            .always-warning-text {
                color: var(--uui-color-danger);
                margin-top: var(--uui-size-space-1);
            }

            uui-input,
            uui-select {
                width: 100%;
            }
        `,
    ];
}

export { UaiResourceOptionsModalElement as element };

declare global {
    interface HTMLElementTagNameMap {
        [elementName]: UaiResourceOptionsModalElement;
    }
}
