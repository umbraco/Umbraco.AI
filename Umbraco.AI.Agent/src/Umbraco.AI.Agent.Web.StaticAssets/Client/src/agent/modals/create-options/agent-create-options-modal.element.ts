import { html, customElement, css, nothing, repeat } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import type { UaiAgentTemplateItem, UaiAgentType } from "../../types.js";
import type {
    UaiAgentCreateOptionsModalData,
    UaiAgentCreateOptionsModalValue,
} from "./agent-create-options-modal.token.js";

@customElement("uai-agent-create-options-modal")
export class UaiAgentCreateOptionsModalElement extends UmbModalBaseElement<
    UaiAgentCreateOptionsModalData,
    UaiAgentCreateOptionsModalValue
> {
    #onSelect(value: UaiAgentCreateOptionsModalValue) {
        this.value = value;
        this.modalContext?.submit();
    }

    #renderAgentType(agentType: UaiAgentType, name: string, detail: string, icon: string) {
        return html`
            <uui-ref-node
                name=${name}
                detail=${detail}
                select-only
                selectable
                @selected=${() => this.#onSelect({ agentType })}
                @open=${() => this.#onSelect({ agentType })}
            >
                <umb-icon slot="icon" name=${icon}></umb-icon>
            </uui-ref-node>
        `;
    }

    #renderAgentTypes() {
        if (this.data?.showAgentTypes === false) return nothing;

        return html`
            <uui-ref-list>
                ${this.#renderAgentType(
                    "standard",
                    "Standard Agent",
                    "An agent with instructions, context, and tool permissions",
                    "icon-bot",
                )}
                ${this.data?.hasWorkflows
                    ? this.#renderAgentType(
                          "orchestrated",
                          "Orchestrated Agent",
                          "A workflow that composes multiple agents into a graph",
                          "icon-mindmap",
                      )
                    : nothing}
            </uui-ref-list>
        `;
    }

    #renderTemplate(template: UaiAgentTemplateItem) {
        return html`
            <uui-ref-node
                name=${template.name}
                detail=${this.#templateDetail(template)}
                select-only
                selectable
                @selected=${() => this.#onSelect({ templateId: template.id })}
                @open=${() => this.#onSelect({ templateId: template.id })}
            >
                <umb-icon slot="icon" name=${template.icon ?? "icon-bot"}></umb-icon>
                ${template.warnings.length > 0
                    ? html`<uui-tag slot="tag" color="warning" look="secondary">
                          ${template.warnings.length === 1 ? "1 warning" : `${template.warnings.length} warnings`}
                      </uui-tag>`
                    : nothing}
            </uui-ref-node>
        `;
    }

    // Warnings go in the visible detail text, not only the tag's tooltip, so every user can read them.
    #templateDetail(template: UaiAgentTemplateItem) {
        const warnings = template.warnings.map((warning) => `Warning: ${warning}`);
        return [template.description, ...warnings].filter((part) => !!part).join(" ");
    }

    #renderTemplates() {
        const templates = this.data?.templates ?? [];
        if (templates.length === 0) return nothing;

        return html`
            ${this.data?.showAgentTypes === false ? nothing : html`<h5>From a template</h5>`}
            <uui-ref-list>
                ${repeat(
                    templates,
                    (template) => template.id,
                    (template) => this.#renderTemplate(template),
                )}
            </uui-ref-list>
        `;
    }

    override render() {
        return html`
            <uui-dialog-layout headline=${this.data?.headline ?? "Create Agent"}>
                ${this.#renderAgentTypes()} ${this.#renderTemplates()}
                <uui-button slot="actions" label="Cancel" @click=${() => this.modalContext?.reject()}>
                    Cancel
                </uui-button>
            </uui-dialog-layout>
        `;
    }

    static override styles = [
        css`
            uui-ref-list {
                display: block;
                min-width: 300px;
            }

            h5 {
                margin: var(--uui-size-space-5) 0 var(--uui-size-space-2);
            }
        `,
    ];
}

declare global {
    interface HTMLElementTagNameMap {
        "uai-agent-create-options-modal": UaiAgentCreateOptionsModalElement;
    }
}

export default UaiAgentCreateOptionsModalElement;
