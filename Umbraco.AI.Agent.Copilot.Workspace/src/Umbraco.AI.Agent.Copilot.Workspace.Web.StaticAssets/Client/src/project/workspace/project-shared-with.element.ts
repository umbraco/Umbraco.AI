import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { UmbModalRouteRegistrationController } from "@umbraco-cms/backoffice/router";
import { umbConfirmModal } from "@umbraco-cms/backoffice/modal";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import { UMB_CURRENT_USER_CONTEXT } from "@umbraco-cms/backoffice/current-user";
import { UaiProjectRepository } from "../repository/project.repository.js";
import { UAI_PROJECT_WORKSPACE_CONTEXT } from "./project-workspace.context-token.js";
import type { UaiProjectDetailModel, ProjectShareResponseModel } from "../types.js";
import {
    UAI_SHARE_PICKER_MODAL,
    type UaiSharePickerModalValue,
} from "../../conversation/modal/share-picker-modal.token.js";
import {
    UAI_DEFAULT_SHARE_SCOPE_MODE,
    uaiShareHasAttachments,
} from "../../conversation/modal/share-picker-modal.helpers.js";
import {
    uaiMakeOwnerErrorKey,
    uaiShareHasMemory,
    uaiSortShares,
} from "../../conversation/workspace/conversation-context-panel.helpers.js";
import { UAI_PROJECT_ENTITY_TYPE } from "../../constants.js";
import { UAI_COPILOT_WORKSPACE_HUB_CONTEXT } from "../../hub/copilot-workspace-hub.context.js";
import { uaiSameKey, type UaiHubEvent } from "../../hub/hub.types.js";
import type { UaiShareTarget } from "../../share/share.entity.js";
import "../../share/share-list.element.js";

/**
 * The project editor's "Shared with" box. Collaborators see who is on the project; only the owner changes
 * that, and the server enforces it. A viewer can't read the list, so they see only the owner.
 */
@customElement("uai-copilot-workspace-project-shared-with")
export class UaiCopilotWorkspaceProjectSharedWithElement extends UmbLitElement {
    #repository = new UaiProjectRepository(this);
    #notificationContext?: typeof UMB_NOTIFICATION_CONTEXT.TYPE;
    /** The project and role the list was read for. */
    #sharesKey?: string;
    #sharesId?: string;
    /** The newest read wins. */
    #readToken = 0;
    #hubConnected?: boolean;
    /** Whether the project holds memories, for the share picker's warning. */
    #hasMemory = false;
    /** The project the open share picker was set up for, so a submit always shares that one. */
    #pickerProjectId?: string;

    @state() private _model?: UaiProjectDetailModel;
    @state() private _shares: ProjectShareResponseModel[] = [];
    @state() private _pickerPath?: string;
    @state() private _currentUserKey?: string;

    constructor() {
        super();
        // Routed, as the user picker inside it needs a router to stay open (Umbraco-CMS#23220).
        new UmbModalRouteRegistrationController(this, UAI_SHARE_PICKER_MODAL)
            .addAdditionalPath("share")
            .onSetup(() => {
                const model = this._model;
                if (model?.access !== "Owner") return false;
                this.#pickerProjectId = model.unique;
                return {
                    data: {
                        kind: "project" as const,
                        title: model.name,
                        viewerUpdates: false,
                        hasAttachments: uaiShareHasAttachments(model.contextIds, model.resources),
                        hasMemory: this.#hasMemory,
                        currentShares: this._shares,
                        excludedUserKeys: this._currentUserKey ? [this._currentUserKey] : [],
                    },
                    // Nobody picked yet; the modal only submits once a person is chosen.
                    value: { recipientUserKey: "", scopeMode: UAI_DEFAULT_SHARE_SCOPE_MODE },
                };
            })
            .onSubmit((value) => this.#onShareSubmitted(value))
            .observeRouteBuilder((routeBuilder) => (this._pickerPath = routeBuilder({})));

        this.consumeContext(UMB_NOTIFICATION_CONTEXT, (context) => (this.#notificationContext = context));
        this.consumeContext(UMB_CURRENT_USER_CONTEXT, (context) => {
            this.observe(context?.unique, (unique) => (this._currentUserKey = unique), "uaiProjectShareUser");
        });
        this.consumeContext(UAI_PROJECT_WORKSPACE_CONTEXT, (context) => {
            this.observe(context?.model, (model) => this.#onModel(model), "uaiProjectShareModel");
            this.observe(
                context?.memory.memories,
                (memories) => (this.#hasMemory = uaiShareHasMemory(memories, false)),
                "uaiProjectShareMemory",
            );
        });
        this.consumeContext(UAI_COPILOT_WORKSPACE_HUB_CONTEXT, (hub) => {
            this.observe(hub?.connection.events$, (event) => this.#onHubEvent(event), "uaiProjectShareEvents");
            this.observe(
                hub?.connection.connected$,
                (connected) => {
                    // Changes made while the hub was away never arrived.
                    const reconnected = this.#hubConnected === false && connected === true;
                    this.#hubConnected = connected;
                    if (reconnected) void this.#readShares();
                },
                "uaiProjectShareConnected",
            );
        });
    }

    #onModel(model?: UaiProjectDetailModel) {
        this._model = model;
        const canList = model?.access === "Owner" || model?.access === "Collaborator";
        const key = canList ? `${model.unique}|${model.access}` : undefined;
        if (key === this.#sharesKey) return;
        if (!canList || model.unique !== this.#sharesId) this._shares = [];
        this.#sharesKey = key;
        this.#sharesId = canList ? model.unique : undefined;
        void this.#readShares();
    }

    #onHubEvent(event?: UaiHubEvent) {
        if (event?.type !== "projectChanged" || event.change !== "members") return;
        if (uaiSameKey(event.projectId, this.#sharesId)) void this.#readShares();
    }

    async #readShares() {
        const id = this.#sharesId;
        const token = ++this.#readToken;
        if (!id) return;
        const { data } = await this.#repository.getShares(id);
        // A failed read says nothing about who is on it.
        if (token === this.#readToken && data) this._shares = uaiSortShares(data);
    }

    async #onShareSubmitted(result: UaiSharePickerModalValue | undefined) {
        const id = this.#pickerProjectId;
        this.#pickerProjectId = undefined;
        if (!id || !result?.recipientUserKey) return;
        await this.#repository.share(id, result.recipientUserKey, result.scopeMode);
        await this.#readShares();
    }

    async #remove(id: string, userKey: string) {
        await this.#repository.revokeShare(id, userKey);
        await this.#readShares();
    }

    async #makeOwner(id: string, userKey: string) {
        const { error } = await this.#repository.makeOwner(id, userKey);
        if (!error) return; // The editor reads the project again, and the list with it.
        const message = this.localize.term(uaiMakeOwnerErrorKey(error, false));
        this.#notificationContext?.peek("danger", { data: { message } });
    }

    async #stopSharing(id: string) {
        try {
            await umbConfirmModal(this, {
                headline: this.localize.term("uaiCopilotWorkspace_shareStop"),
                content: this.localize.term("uaiCopilotWorkspace_projectShareStopConfirm"),
                color: "danger",
                confirmLabel: this.localize.term("uaiCopilotWorkspace_shareStop"),
            });
        } catch {
            return; // Cancelled: nothing changes.
        }
        await this.#repository.stopSharing(id);
        await this.#readShares();
    }

    override render() {
        const model = this._model;
        if (!model?.access) return nothing;
        const id = model.unique;
        const isOwner = model.access === "Owner";
        const target: UaiShareTarget = {
            parent: { entityType: UAI_PROJECT_ENTITY_TYPE, unique: id },
            isOwner,
            canHandOver: isOwner,
            remove: (userKey) => this.#remove(id, userKey),
            makeOwner: (userKey) => this.#makeOwner(id, userKey),
        };

        return html`
            <uui-box headline=${this.localize.term("uaiCopilotWorkspace_contextSharedHeading")}>
                <p class="description">${this.localize.term("uaiCopilotWorkspace_projectShareDescription")}</p>
                ${isOwner && this._shares.length === 0
                    ? html`<p class="description">${this.localize.term("uaiCopilotWorkspace_contextNoShares")}</p>`
                    : nothing}
                <uai-share-list
                    .shares=${this._shares}
                    .ownerName=${isOwner ? undefined : model.ownerName}
                    .currentUserKey=${this._currentUserKey}
                    .target=${target}
                ></uai-share-list>
                ${isOwner
                    ? html`<uui-button id="share-choose" look="placeholder" href=${this._pickerPath ?? nothing}>
                          ${this.localize.term("uaiCopilotWorkspace_contextShareChoose")}
                      </uui-button>`
                    : nothing}
                ${isOwner && this._shares.length > 0
                    ? html`<div class="footer">
                          <uui-button
                              id="stop-sharing"
                              look="secondary"
                              color="danger"
                              label=${this.localize.term("uaiCopilotWorkspace_shareStop")}
                              @click=${() => void this.#stopSharing(id)}
                          ></uui-button>
                      </div>`
                    : nothing}
            </uui-box>
        `;
    }

    static override styles = [
        UmbTextStyles,
        css`
            :host {
                display: block;
            }
            .description {
                margin-top: 0;
                color: var(--uui-color-text-alt);
            }
            uai-share-list {
                margin-bottom: var(--uui-size-space-3);
            }
            /* flex, not block: as a link (href) the button's inner <a> would overflow the box. */
            #share-choose {
                display: flex;
            }
            .footer {
                margin-top: var(--uui-size-space-5);
                padding-top: var(--uui-size-space-5);
                border-top: 1px solid var(--uui-color-divider);
            }
        `,
    ];
}

declare global {
    interface HTMLElementTagNameMap {
        "uai-copilot-workspace-project-shared-with": UaiCopilotWorkspaceProjectSharedWithElement;
    }
}
