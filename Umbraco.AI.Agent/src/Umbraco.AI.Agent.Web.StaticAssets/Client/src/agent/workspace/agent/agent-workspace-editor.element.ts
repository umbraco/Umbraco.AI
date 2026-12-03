import { css, html, customElement, state, when, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { UUIInputElement, UUIInputEvent } from "@umbraco-cms/backoffice/external/uui";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { umbBindToValidation, UmbFormControlMixin } from "@umbraco-cms/backoffice/validation";
import { UaiPartialUpdateCommand, UAI_EMPTY_GUID } from "@umbraco-ai/core";
import { UAI_AGENT_WORKSPACE_CONTEXT } from "./agent-workspace.context-token.js";
import { UAI_AGENT_WORKSPACE_ALIAS } from "../../constants.js";
import type { UaiAgentDetailModel } from "../../types.js";
import { UAI_AGENT_ROOT_WORKSPACE_PATH } from "../agent-root/paths.js";
import { generateAgentAlias } from "./agent-alias.js";
import { tryExecute } from "@umbraco-cms/backoffice/resources";
import { AgentsService } from "../../../api/index.js";

@customElement("uai-agent-workspace-editor")
export class UaiAgentWorkspaceEditorElement extends UmbFormControlMixin(UmbLitElement) {
    #workspaceContext?: typeof UAI_AGENT_WORKSPACE_CONTEXT.TYPE;

    @state()
    private _model?: UaiAgentDetailModel;

    @state()
    private _isNew?: boolean;

    @state()
    private _aliasLocked = true;

    @state()
    private _aliasCheckInProgress = false;

    @state()
    private _aliasExists = false;

    private _aliasCheckTimeout?: number;

    // A new agent can start with an alias (from a template), which is checked once.
    #scaffoldAliasChecked = false;

    constructor() {
        super();

        this.consumeContext(UAI_AGENT_WORKSPACE_CONTEXT, (context) => {
            if (!context) return;
            this.#workspaceContext = context;

            this.observe(context.model, (model) => {
                this._model = model;
                this.#checkScaffoldAlias();
            });
            this.observe(context.isNew, (isNew) => {
                this._isNew = isNew;
                this.#scaffoldAliasChecked = false;
                this.#checkScaffoldAlias();
                if (isNew) {
                    requestAnimationFrame(() => {
                        (this.shadowRoot?.querySelector("#name") as HTMLElement)?.focus();
                    });
                }
            });
        });
    }

    protected override firstUpdated(_changedProperties: any) {
        super.firstUpdated(_changedProperties);
        // Register form control elements to enable HTML5 validation
        const nameInput = this.shadowRoot?.querySelector<UUIInputElement>("#name");
        if (nameInput) this.addFormControlElement(nameInput as any);
    }

    #checkScaffoldAlias() {
        if (!this._isNew || this.#scaffoldAliasChecked || !this._model?.alias) return;
        this.#scaffoldAliasChecked = true;
        this.#checkAliasUniqueness(this._model.alias);
    }

    async #checkAliasUniqueness(alias: string): Promise<void> {
        if (!alias) {
            this._aliasExists = false;
            return;
        }

        this._aliasCheckInProgress = true;

        // Set temporary validity state while checking to prevent submission during debounce
        const nameInput = this.shadowRoot?.querySelector<UUIInputElement>("#name");
        nameInput?.setCustomValidity("Checking alias availability...");
        this.checkValidity();

        try {
            const { data } = await tryExecute(
                this,
                AgentsService.agentAliasExists({
                    path: { alias },
                    query: {
                        excludeId: this._model?.unique !== UAI_EMPTY_GUID ? this._model?.unique : undefined,
                    },
                }),
            );

            this._aliasExists = data === true;

            // The alias input doesn't seem to support validation styling
            // so we'll record the error against the name input since it's the most relevant field
            // and has the same error (required) when empty
            const nameInput = this.shadowRoot?.querySelector<UUIInputElement>("#name");

            // Add/remove validation message on the workspace validation context
            if (this._aliasExists) {
                // Set custom validity to trigger :invalid state for visual styling
                nameInput?.setCustomValidity(this.localize.term("uaiValidation_aliasExists"));
            } else {
                // Clear custom validity
                nameInput?.setCustomValidity("");
            }

            // Trigger validation re-check to update UI
            this.checkValidity();
        } finally {
            this._aliasCheckInProgress = false;
        }
    }

    #onNameChange(event: UUIInputEvent) {
        event.stopPropagation();
        const target = event.composedPath()[0] as UUIInputElement;
        const name = target.value.toString();

        // If alias is locked and creating new, generate alias from name
        if (this._aliasLocked && this._isNew) {
            const alias = generateAgentAlias(name);
            this.#workspaceContext?.handleCommand(
                new UaiPartialUpdateCommand<UaiAgentDetailModel>({ name, alias }, "name-alias"),
            );

            // Trigger alias uniqueness check for auto-generated alias
            this._aliasExists = false;
            if (this._aliasCheckTimeout) {
                clearTimeout(this._aliasCheckTimeout);
            }
            this._aliasCheckTimeout = window.setTimeout(() => {
                this.#checkAliasUniqueness(alias);
            }, 500);
        } else {
            this.#workspaceContext?.handleCommand(new UaiPartialUpdateCommand<UaiAgentDetailModel>({ name }, "name"));
        }
    }

    #onAliasChange(event: UUIInputEvent) {
        event.stopPropagation();
        const target = event.composedPath()[0] as UUIInputElement;
        const alias = target.value.toString();

        this.#workspaceContext?.handleCommand(new UaiPartialUpdateCommand<UaiAgentDetailModel>({ alias }, "alias"));

        // Reset uniqueness flag when user changes value
        this._aliasExists = false;

        // Debounced uniqueness check
        if (this._aliasCheckTimeout) {
            clearTimeout(this._aliasCheckTimeout);
        }
        this._aliasCheckTimeout = window.setTimeout(() => {
            this.#checkAliasUniqueness(alias);
        }, 500);
    }

    #onToggleAliasLock() {
        this._aliasLocked = !this._aliasLocked;
    }

    #onActiveChange(e: CustomEvent<{ value: boolean }>) {
        this.#workspaceContext?.handleCommand(
            new UaiPartialUpdateCommand<UaiAgentDetailModel>({ isActive: e.detail.value }, "isActive"),
        );
    }

    render() {
        if (!this._model) return html`<uui-loader></uui-loader>`;

        return html`
            <umb-workspace-editor alias="${UAI_AGENT_WORKSPACE_ALIAS}">
                <div id="header" slot="header">
                    <uui-button href=${UAI_AGENT_ROOT_WORKSPACE_PATH} label="Back to Agents" compact>
                        <uui-icon name="icon-arrow-left"></uui-icon>
                    </uui-button>
                    <uui-input
                        id="name"
                        .value=${this._model.name}
                        @input="${this.#onNameChange}"
                        label=${this.localize.term("uaiLabels_name")}
                        placeholder=${this.localize.term("uaiPlaceholders_enterName")}
                        required
                        maxlength="255"
                        .requiredMessage=${this.localize.term("uaiValidation_required")}
                        .maxlengthMessage=${this.localize.term("uaiValidation_maxLength", 255)}
                        ${umbBindToValidation(this, "$.name", this._model.name)}
                    >
                        <uui-input-lock
                            slot="append"
                            id="alias"
                            name="alias"
                            label=${this.localize.term("uaiLabels_alias")}
                            .value=${this._model.alias}
                            ?auto-width=${!!this._model.name}
                            ?locked=${this._aliasLocked}
                            ?readonly=${this._aliasLocked || !this._isNew}
                            @input=${this.#onAliasChange}
                            @lock-change=${this.#onToggleAliasLock}
                            required
                            maxlength="100"
                            pattern="^[a-z0-9\\-]+$"
                            .requiredMessage=${this.localize.term("uaiValidation_required")}
                            .maxlengthMessage=${this.localize.term("uaiValidation_maxLength", 100)}
                            .patternMessage=${this.localize.term("uaiValidation_aliasFormat")}
                            ${umbBindToValidation(this, "$.alias", this._model.alias)}
                        >
                            ${this._aliasCheckInProgress ? html`<uui-loader slot="append"></uui-loader>` : nothing}
                        </uui-input-lock>
                    </uui-input>

                    ${this.#renderTemplateTag()}

                    <uai-status-selector
                        .value=${this._model.isActive}
                        @change=${this.#onActiveChange}
                    ></uai-status-selector>
                </div>

                ${when(
                    !this._isNew && this._model,
                    () =>
                        html`<umb-workspace-entity-action-menu slot="action-menu"></umb-workspace-entity-action-menu>`,
                )}

                <div slot="footer-info" id="footer">
                    <a href=${UAI_AGENT_ROOT_WORKSPACE_PATH}>Agents</a>
                    / ${this._model.name || "Untitled"}
                </div>
            </umb-workspace-editor>
        `;
    }

    #renderTemplateTag() {
        const model = this._model;
        if (!model?.templateId) return nothing;

        if (model.templateStatus === "missing") {
            return html`<uui-tag
                id="template-tag"
                color="danger"
                look="primary"
                title=${`Template "${model.templateId}" isn't installed`}
                >Template missing</uui-tag
            >`;
        }

        // A new agent from a template has no template values until it's saved, so fall back to the id.
        const name = model.template?.name ?? model.templateId;
        return html`<uui-tag id="template-tag" look="secondary" title=${model.templateId}
            >From template: ${name}</uui-tag
        >`;
    }

    static styles = [
        UmbTextStyles,
        css`
            :host {
                display: block;
                width: 100%;
                height: 100%;
            }

            #header {
                display: flex;
                flex: 1 1 auto;
                gap: var(--uui-size-space-3);
            }

            #name {
                width: 100%;
                flex: 1 1 auto;
                align-items: center;
            }

            #template-tag {
                align-self: center;
                white-space: nowrap;
            }

            #footer {
                padding: 0 var(--uui-size-layout-1);
            }

            uui-loader {
                display: block;
                margin: auto;
                position: absolute;
                top: 50%;
                left: 50%;
                transform: translate(-50%, -50%);
            }
        `,
    ];
}

export default UaiAgentWorkspaceEditorElement;

declare global {
    interface HTMLElementTagNameMap {
        "uai-agent-workspace-editor": UaiAgentWorkspaceEditorElement;
    }
}
