import { css, html, customElement, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import type { UUIInputElement, UUITextareaElement } from "@umbraco-cms/backoffice/external/uui";
import { UaiPartialUpdateCommand } from "@umbraco-ai/core";
import type { UaiContextPickerElement } from "@umbraco-ai/core";
import { UAI_PROJECT_WORKSPACE_CONTEXT } from "../project-workspace.context-token.js";
import { UAI_EMPTY_GUID, type UaiProjectDetailModel } from "../../types.js";
import "../project-shared-with.element.js";
import { UMB_CURRENT_USER_CONTEXT } from "@umbraco-cms/backoffice/current-user";
import {
    uaiAttachmentAddedBy,
    uaiCanAddAttachments,
    uaiCanRemoveAttachment,
    uaiStampContexts,
    uaiStampResources,
    type UaiAttachedResource,
} from "../../../attachments/attachments.helpers.js";

/** Minimal structural type for the globally-registered (but not type-exported) `uai-resource-list`. */
interface ResourceListElement extends HTMLElement {
    items: UaiAttachedResource[];
}

/**
 * Details view for the project workspace — the shared instructions, attached contexts, and resources
 * every conversation in the project inherits. Standard `uui-box` + `umb-property-layout` rows; writes
 * go through the workspace context's command handler (like the core Context view).
 */
@customElement("uai-copilot-workspace-project-details-view")
export class UaiCopilotWorkspaceProjectDetailsViewElement extends UmbLitElement {
    #workspaceContext?: typeof UAI_PROJECT_WORKSPACE_CONTEXT.TYPE;

    @state() private _model?: UaiProjectDetailModel;
    @state() private _currentUserKey?: string;

    constructor() {
        super();
        this.consumeContext(UAI_PROJECT_WORKSPACE_CONTEXT, (context) => {
            this.#workspaceContext = context;
            if (context) this.observe(context.model, (model) => (this._model = model));
        });
        this.consumeContext(UMB_CURRENT_USER_CONTEXT, (context) => {
            this.observe(context?.unique, (unique) => (this._currentUserKey = unique), "uaiProjectCurrentUser");
        });
    }

    #update(part: Partial<UaiProjectDetailModel>, correlationId: string) {
        this.#workspaceContext?.handleCommand(new UaiPartialUpdateCommand<UaiProjectDetailModel>(part, correlationId));
    }

    #addedByText(userKey?: string | null, name?: string | null): string | undefined {
        const owner = {
            isCurrentUser: (this._model?.access ?? "Owner") === "Owner",
            name: this._model?.ownerName,
        };
        const by = uaiAttachmentAddedBy({ userKey, name }, owner, this._currentUserKey);
        if (!by) return undefined;
        return by.you
            ? this.localize.term("uaiCopilotWorkspace_attachmentAddedByYou")
            : this.localize.term("uaiCopilotWorkspace_attachmentAddedBy", by.name);
    }

    #contextAttribution(id: string) {
        return this._model?.contextAttributions?.find((a) => a.contextId === id);
    }

    #onContextsChange(event: Event) {
        if (!this._model) return;
        const contextIds = ((event.target as UaiContextPickerElement).value as string[] | undefined) ?? [];
        const contextAttributions = uaiStampContexts(this._model, contextIds, this._currentUserKey);
        this.#update({ contextIds, contextAttributions }, "contextIds");
    }

    #onResourcesChange(event: Event) {
        if (!this._model) return;
        const items = [...(event.target as ResourceListElement).items];
        this.#update({ resources: uaiStampResources(this._model, items, this._currentUserKey) }, "resources");
    }

    render() {
        if (!this._model) return html`<uui-loader></uui-loader>`;
        // Only the owner changes what the project is; collaborators still attach things to it.
        const isOwner = (this._model.access ?? "Owner") === "Owner";
        const isSaved = this._model.unique !== UAI_EMPTY_GUID;
        return html`<div id="columns" class=${isSaved ? "shared" : ""}>
            <uui-box headline=${this.localize.term("uaiCopilotWorkspace_projectDetailsHeadline")}>
                <umb-property-layout label=${this.localize.term("uaiCopilotWorkspace_projectDescriptionLabel")}>
                    <div slot="editor">
                        <uui-input
                            ?readonly=${!isOwner}
                            .value=${this._model.description ?? ""}
                            @input=${(e: InputEvent) =>
                                this.#update(
                                    { description: (e.target as UUIInputElement).value?.toString() ?? "" },
                                    "description",
                                )}
                        ></uui-input>
                    </div>
                </umb-property-layout>

                <umb-property-layout
                    label=${this.localize.term("uaiCopilotWorkspace_projectInstructionsLabel")}
                    description=${this.localize.term("uaiCopilotWorkspace_projectInstructionsHelp")}
                >
                    <div slot="editor">
                        <uui-textarea
                            ?readonly=${!isOwner}
                            .value=${this._model.instructions ?? ""}
                            rows="6"
                            @input=${(e: InputEvent) =>
                                this.#update(
                                    { instructions: (e.target as UUITextareaElement).value?.toString() ?? "" },
                                    "instructions",
                                )}
                        ></uui-textarea>
                    </div>
                </umb-property-layout>

                <umb-property-layout label=${this.localize.term("uaiCopilotWorkspace_projectContextsLabel")}>
                    <div slot="editor">
                        <uai-context-picker
                            multiple
                            ?readonly=${!uaiCanAddAttachments(this._model.access)}
                            .value=${this._model.contextIds}
                            .itemDetail=${(id: string) => {
                                const added = this.#contextAttribution(id);
                                return this.#addedByText(added?.addedByUserKey, added?.addedByName);
                            }}
                            .canRemove=${(id: string) =>
                                uaiCanRemoveAttachment(
                                    this._model?.access,
                                    this.#contextAttribution(id)?.addedByUserKey,
                                    this._currentUserKey,
                                )}
                            @change=${this.#onContextsChange}
                        ></uai-context-picker>
                    </div>
                </umb-property-layout>

                <umb-property-layout label=${this.localize.term("uaiCopilotWorkspace_projectResourcesLabel")}>
                    <div slot="editor">
                        <uai-resource-list
                            compact
                            ?readonly=${!uaiCanAddAttachments(this._model.access)}
                            .items=${this._model.resources}
                            .itemDetail=${(r: UaiAttachedResource) =>
                                this.#addedByText(r.addedByUserKey, r.addedByName)}
                            .canChange=${(r: UaiAttachedResource) =>
                                uaiCanRemoveAttachment(this._model?.access, r.addedByUserKey, this._currentUserKey)}
                            @change=${this.#onResourcesChange}
                        ></uai-resource-list>
                    </div>
                </umb-property-layout>
            </uui-box>
            ${isSaved
                ? html`<uai-copilot-workspace-project-shared-with></uai-copilot-workspace-project-shared-with>`
                : nothing}
        </div>`;
    }

    static styles = [
        UmbTextStyles,
        css`
            :host {
                display: block;
                padding: var(--uui-size-layout-1);
                container-type: inline-size;
            }
            /* As core's user group editor: the members box in a column of its own, below on a narrow screen. */
            #columns {
                display: grid;
                grid-template-columns: minmax(0, 1fr);
                gap: var(--uui-size-layout-1);
                align-items: start;
            }
            #columns.shared {
                grid-template-columns: minmax(0, 1fr) 350px;
            }
            @container (max-width: 800px) {
                #columns.shared {
                    grid-template-columns: minmax(0, 1fr);
                }
            }
            uui-box {
                --uui-box-default-padding: 0 var(--uui-size-space-5);
            }
            uui-input,
            uui-textarea {
                width: 100%;
            }
        `,
    ];
}

export default UaiCopilotWorkspaceProjectDetailsViewElement;

declare global {
    interface HTMLElementTagNameMap {
        "uai-copilot-workspace-project-details-view": UaiCopilotWorkspaceProjectDetailsViewElement;
    }
}
