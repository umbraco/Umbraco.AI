import { css, html, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import type { UaiMemoryModel } from "@umbraco-ai/agent";
import { UAI_PROJECT_WORKSPACE_CONTEXT } from "../project-workspace.context-token.js";
import type { UaiProjectMemoryManager, UaiProjectMemoryStatus } from "../project-memory.manager.js";
import {
    uaiIsProjectMemoryReadOnly,
    uaiKeepFailedMessageKey,
    uaiProjectMemoryGroups,
} from "../project-memory.helpers.js";
import type { UaiProjectDetailModel } from "../../types.js";

/**
 * The project's Memory tab: the shared memory list over what the agent has saved about the project, held
 * rows first. The data and the tab badge live on the workspace's memory manager; this view only shows them
 * and passes the list's edits and deletes back. A Viewer gets the list with no actions.
 */
@customElement("uai-copilot-workspace-project-memory-view")
export class UaiCopilotWorkspaceProjectMemoryViewElement extends UmbLitElement {
    #manager?: UaiProjectMemoryManager;
    #notificationContext?: typeof UMB_NOTIFICATION_CONTEXT.TYPE;

    @state() private _memories: UaiMemoryModel[] = [];
    @state() private _status: UaiProjectMemoryStatus = "loading";
    @state() private _model?: UaiProjectDetailModel;

    constructor() {
        super();
        this.consumeContext(UMB_NOTIFICATION_CONTEXT, (context) => {
            this.#notificationContext = context;
        });
        this.consumeContext(UAI_PROJECT_WORKSPACE_CONTEXT, (context) => {
            if (!context) return;
            this.#manager = context.memory;
            this.observe(context.model, (model) => (this._model = model), "observeModel");
            this.observe(context.memory.memories, (memories) => (this._memories = memories), "observeMemories");
            this.observe(context.memory.status, (status) => (this._status = status), "observeStatus");
        });
    }

    #onUpdated(event: Event) {
        this.#manager?.replace((event as CustomEvent<UaiMemoryModel>).detail);
    }

    #onDeleted(event: Event) {
        this.#manager?.remove((event as CustomEvent<string>).detail);
    }

    #onKeepFailed(event: Event) {
        event.preventDefault(); // The project words this failure itself; the list would show its general toast.
        const { error } = (event as CustomEvent<{ error: unknown }>).detail;
        this.#notificationContext?.peek("danger", {
            data: { message: this.localize.term(uaiKeepFailedMessageKey(error)) },
        });
    }

    #renderBody() {
        if (this._status === "loading") return html`<uui-loader-bar></uui-loader-bar>`;
        if (this._status === "unavailable") {
            return html`<p class="note">${this.localize.term("uaiCopilotWorkspace_projectMemoryLoadFailed")}</p>`;
        }
        if (this._memories.length === 0) {
            return html`<div id="empty">
                <h4>${this.localize.term("uaiCopilotWorkspace_projectMemoryEmptyHeadline")}</h4>
                <p>${this.localize.term("uaiCopilotWorkspace_projectMemoryEmptyDescription")}</p>
            </div>`;
        }
        return html`<uui-box>
            <uai-memory-list
                .groups=${uaiProjectMemoryGroups(this._memories)}
                .location=${this._model
                    ? this.localize.term("uaiCopilotWorkspace_projectMemoryLocation", this._model.name)
                    : undefined}
                ?readonly=${this._model?.access === "Viewer" || uaiIsProjectMemoryReadOnly(this._memories)}
                hide-status
                @uai-memory-updated=${this.#onUpdated}
                @uai-memory-deleted=${this.#onDeleted}
                @uai-memory-keep-failed=${this.#onKeepFailed}
            ></uai-memory-list>
        </uui-box>`;
    }

    render() {
        return html`${this.#renderBody()}`;
    }

    static styles = [
        UmbTextStyles,
        css`
            :host {
                display: block;
                padding: var(--uui-size-layout-1);
            }
            uui-box {
                --uui-box-default-padding: 0;
                /* Clip the table to the box's rounded corners. */
                overflow: hidden;
            }
            #empty {
                text-align: center;
                padding: var(--uui-size-layout-3) 0;
            }
            #empty h4 {
                margin: 0;
            }
            #empty p,
            .note {
                margin: var(--uui-size-space-2) 0 0;
                color: var(--uui-color-text-alt);
            }
        `,
    ];
}

export default UaiCopilotWorkspaceProjectMemoryViewElement;

declare global {
    interface HTMLElementTagNameMap {
        "uai-copilot-workspace-project-memory-view": UaiCopilotWorkspaceProjectMemoryViewElement;
    }
}
