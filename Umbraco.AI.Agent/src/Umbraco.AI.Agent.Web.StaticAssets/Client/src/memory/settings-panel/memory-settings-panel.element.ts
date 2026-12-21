import { css, customElement, html, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UAI_SETTINGS_WORKSPACE_CONTEXT } from "@umbraco-ai/core";

/** Site-wide Agent Memory switch (bool, default on). */
export const UAI_MEMORY_ENABLED_SETTING_KEY = "Agent.Memory.Enabled";
/** Site-wide personal memory policy (enum, default Allowed). */
export const UAI_PERSONAL_MEMORY_SETTING_KEY = "Agent.Memory.PersonalMemory";

type UaiPersonalMemoryPolicy = "Allowed" | "OptIn" | "NotAllowed";
const POLICIES: UaiPersonalMemoryPolicy[] = ["Allowed", "OptIn", "NotAllowed"];

/**
 * The "Agent Memory" box on the AI Settings screen (a `uaiSettingsPanel`). Reads and writes its two
 * settings through the settings workspace context, so the screen's one Save button saves them.
 */
@customElement("uai-memory-settings-panel")
export class UaiMemorySettingsPanelElement extends UmbLitElement {
    #context?: typeof UAI_SETTINGS_WORKSPACE_CONTEXT.TYPE;

    @state() private _enabled = true;
    @state() private _policy: UaiPersonalMemoryPolicy = "Allowed";

    constructor() {
        super();
        this.consumeContext(UAI_SETTINGS_WORKSPACE_CONTEXT, (context) => {
            if (!context) return;
            this.#context = context;
            // The additional values live inside the model, so re-read them whenever it changes.
            this.observe(context.model, () => this.#readValues());
        });
    }

    #readValues(): void {
        const enabled = this.#context?.getAdditionalValue<boolean>(UAI_MEMORY_ENABLED_SETTING_KEY);
        this._enabled = enabled ?? true;
        // Compared without case: the server may send the name in either casing.
        const saved = String(this.#context?.getAdditionalValue(UAI_PERSONAL_MEMORY_SETTING_KEY) ?? "").toLowerCase();
        this._policy = POLICIES.find((p) => p.toLowerCase() === saved) ?? "Allowed";
    }

    #onEnabledChange(e: Event): void {
        e.stopPropagation();
        const checked = (e.target as HTMLElement & { checked?: boolean }).checked ?? true;
        this.#context?.setAdditionalValue(UAI_MEMORY_ENABLED_SETTING_KEY, checked);
    }

    #onPolicyChange(e: Event): void {
        e.stopPropagation();
        const value = (e.target as HTMLElement & { value?: string }).value as UaiPersonalMemoryPolicy;
        this.#context?.setAdditionalValue(UAI_PERSONAL_MEMORY_SETTING_KEY, value);
    }

    override render() {
        const label = (key: string) => this.localize.term(key);
        return html`
            <umb-property-layout
                label=${label("uaiAgentMemorySettings_enabledLabel")}
                description=${label("uaiAgentMemorySettings_enabledDescription")}
            >
                <div slot="editor">
                    <uui-toggle
                        label=${label("uaiAgentMemorySettings_enabledLabel")}
                        .checked=${this._enabled}
                        @change=${this.#onEnabledChange}
                        ><span></span
                    ></uui-toggle>
                </div>
            </umb-property-layout>
            <umb-property-layout
                label=${label("uaiAgentMemorySettings_personalLabel")}
                description=${label("uaiAgentMemorySettings_personalDescription")}
            >
                <div slot="editor">
                    <uui-select
                        label=${label("uaiAgentMemorySettings_personalLabel")}
                        ?disabled=${!this._enabled}
                        .value=${this._policy}
                        .options=${POLICIES.map((value) => ({
                            value,
                            name: label(`uaiAgentMemorySettings_personal${value}`),
                            selected: value === this._policy,
                        }))}
                        @change=${this.#onPolicyChange}
                    ></uui-select>
                </div>
            </umb-property-layout>
        `;
    }

    static override styles = [
        css`
            :host {
                display: block;
            }
        `,
    ];
}

export default UaiMemorySettingsPanelElement;

declare global {
    interface HTMLElementTagNameMap {
        "uai-memory-settings-panel": UaiMemorySettingsPanelElement;
    }
}
