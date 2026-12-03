import { css, html, customElement, state, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import {
    getAgentCreateOptions,
    navigateToCreateAgent,
    openAgentCreateOptions,
} from "../../entity-actions/agent-create-options.js";
import type { UaiAgentTemplateItem, UaiAgentType } from "../../types.js";

/**
 * Collection action button for creating a new agent.
 * Shows a dropdown when workflows or templates are available: Standard, Orchestrated (with workflows) and
 * From template (with templates, which opens the template list). Falls back to a simple create button for
 * Standard agents when neither is registered.
 */
@customElement("uai-agent-create-collection-action")
export class UaiAgentCreateCollectionActionElement extends UmbLitElement {
    @state()
    private _popoverOpen = false;

    @state()
    private _hasWorkflows = false;

    @state()
    private _templates: UaiAgentTemplateItem[] = [];

    override async connectedCallback() {
        super.connectedCallback();
        const { hasWorkflows, templates } = await getAgentCreateOptions(this);
        this._hasWorkflows = hasWorkflows;
        this._templates = templates;
    }

    #navigate(agentType: UaiAgentType) {
        navigateToCreateAgent(agentType);
        this._popoverOpen = false;
    }

    async #openTemplates() {
        this._popoverOpen = false;
        await openAgentCreateOptions(this, {
            headline: "Create Agent from Template",
            showAgentTypes: false,
            templates: this._templates,
        });
    }

    #onTogglePopover() {
        this._popoverOpen = !this._popoverOpen;
    }

    render() {
        if (!this._hasWorkflows && this._templates.length === 0) {
            return html`
                <uui-button color="default" look="outline" label="Create" @click=${() => this.#navigate("standard")}>
                    Create
                </uui-button>
            `;
        }

        return html`
            <uui-button
                popovertarget="create-agent-popover"
                color="default"
                look="outline"
                label="Create"
                @click=${this.#onTogglePopover}
            >
                Create
                <uui-symbol-expand slot="extra" .open=${this._popoverOpen}></uui-symbol-expand>
            </uui-button>
            <uui-popover-container id="create-agent-popover" placement="bottom-end">
                <umb-popover-layout>
                    <uui-menu-item label="Standard Agent" @click=${() => this.#navigate("standard")}>
                        <uui-icon slot="icon" name="icon-bot"></uui-icon>
                    </uui-menu-item>
                    ${this._hasWorkflows
                        ? html`<uui-menu-item label="Orchestrated Agent" @click=${() => this.#navigate("orchestrated")}>
                              <uui-icon slot="icon" name="icon-mindmap"></uui-icon>
                          </uui-menu-item>`
                        : nothing}
                    ${this._templates.length > 0
                        ? html`<uui-menu-item label="From template..." @click=${this.#openTemplates}>
                              <uui-icon slot="icon" name="icon-document-dashed-line"></uui-icon>
                          </uui-menu-item>`
                        : nothing}
                </umb-popover-layout>
            </uui-popover-container>
        `;
    }

    static styles = [
        UmbTextStyles,
        css`
            :host {
                height: 100%;
                display: flex;
                align-items: center;
            }
        `,
    ];
}

export default UaiAgentCreateCollectionActionElement;

declare global {
    interface HTMLElementTagNameMap {
        "uai-agent-create-collection-action": UaiAgentCreateCollectionActionElement;
    }
}
