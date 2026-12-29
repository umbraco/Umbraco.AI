import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import type { PropertyValues } from "@umbraco-cms/backoffice/external/lit";
import { UMB_COLLECTION_CONTEXT, UmbCollectionDefaultElement } from "@umbraco-cms/backoffice/collection";
import type { UmbRoute } from "@umbraco-cms/backoffice/router";
import { UAI_PROJECT_WORKSPACE_CONTEXT } from "../workspace/project-workspace.context-token.js";
import { uaiCanAddAttachments } from "../../attachments/attachments.helpers.js";
import { copilotWorkspaceConversationCreatePath } from "../../paths.js";
import type { UaiProjectChatsFilterModel } from "./types.js";

/**
 * The core collection, with a "Started by me" filter and an empty state that says whether there are no
 * chats or none that match.
 */
@customElement("uai-copilot-workspace-project-chats-collection")
export class UaiProjectChatsCollectionElement extends UmbCollectionDefaultElement {
    @state() private _viewRoutes: UmbRoute[] = [];
    @state() private _total = 0;
    @state() private _loaded = false;
    @state() private _filter: UaiProjectChatsFilterModel = {};
    @state() private _access?: string;

    #setFilter?: (filter: Partial<UaiProjectChatsFilterModel>) => void;

    constructor() {
        super();
        this.consumeContext(UMB_COLLECTION_CONTEXT, (context) => {
            if (!context) return;
            this.#setFilter = (filter) => context.setFilter(filter);
            this.observe(context.view.routes, (routes) => (this._viewRoutes = routes), "uaiChatsRoutes");
            this.observe(context.totalItems, (total) => (this._total = total), "uaiChatsTotal");
            this.observe(
                context.filter,
                (filter) => (this._filter = filter as UaiProjectChatsFilterModel),
                "uaiChatsFilter",
            );
            let hasLoaded = false;
            this.observe(
                context.loading,
                (loading) => {
                    if (loading) hasLoaded = true;
                    else if (hasLoaded) this._loaded = true;
                },
                "uaiChatsLoading",
            );
        });
        this.consumeContext(UAI_PROJECT_WORKSPACE_CONTEXT, (context) => {
            this.observe(context?.model, (model) => (this._access = model?.access), "uaiChatsProject");
        });
    }

    protected override updated(changed: PropertyValues) {
        super.updated(changed);
        this.toggleAttribute("has-items", this._total > 0);
    }

    // The base element keeps its empty state to itself, so the layout is repeated here.
    override render() {
        return html`
            <umb-body-layout header-transparent>
                <umb-router-slot id="router" .routes=${this._viewRoutes}></umb-router-slot>
                ${this.renderToolbar()} ${this._total > 0 ? this.renderPagination() : this.#renderEmpty()}
            </umb-body-layout>
        `;
    }

    protected override renderToolbar() {
        const mine = !!this._filter.startedByMe;
        const everyone = this.localize.term("uaiCopilotWorkspace_chatsFilterEveryone");
        const byMe = this.localize.term("uaiCopilotWorkspace_chatsFilterMine");
        const show = this.localize.term("uaiCopilotWorkspace_chatsFilterLabel");
        return html`
            <umb-collection-toolbar slot="header">
                <div id="toolbar">
                    <umb-collection-filter-field></umb-collection-filter-field>
                    <uui-button popovertarget="uai-chats-started-by" label=${show} compact>
                        ${show}: <b>${mine ? byMe : everyone}</b>
                    </uui-button>
                    <uui-popover-container id="uai-chats-started-by" placement="bottom">
                        <umb-popover-layout>
                            <uui-menu-item
                                id="filter-everyone"
                                label=${everyone}
                                ?active=${!mine}
                                @click-label=${() => this.#setFilter?.({ startedByMe: false })}
                            ></uui-menu-item>
                            <uui-menu-item
                                id="filter-mine"
                                label=${byMe}
                                ?active=${mine}
                                @click-label=${() => this.#setFilter?.({ startedByMe: true })}
                            ></uui-menu-item>
                        </umb-popover-layout>
                    </uui-popover-container>
                </div>
            </umb-collection-toolbar>
        `;
    }

    #renderEmpty() {
        if (!this._loaded) return nothing;
        if (this._filter.filter || this._filter.startedByMe) {
            return html`<div id="empty-state" class="uui-text">
                <h4>${this.localize.term("general_searchNoResult")}</h4>
            </div>`;
        }
        const projectId = this._filter.projectId;
        return html`<div id="empty-state" class="uui-text">
            <h4>${this.localize.term("uaiCopilotWorkspace_chatsEmpty")}</h4>
            ${projectId && this._access && uaiCanAddAttachments(this._access)
                ? html`<uui-button
                      id="new-chat"
                      look="primary"
                      href=${copilotWorkspaceConversationCreatePath(projectId)}
                      label=${this.localize.term("uaiCopilotWorkspace_newChat")}
                  ></uui-button>`
                : nothing}
        </div>`;
    }

    static override styles = [
        ...UmbCollectionDefaultElement.styles,
        css`
            #router {
                visibility: hidden;
            }
            :host([has-items]) #router {
                visibility: visible;
            }
            #toolbar {
                flex: 1;
                display: flex;
                gap: var(--uui-size-space-4);
                align-items: center;
                white-space: nowrap;
            }
            umb-collection-filter-field {
                flex: 1;
            }
        `,
    ];
}

export { UaiProjectChatsCollectionElement as element };

declare global {
    interface HTMLElementTagNameMap {
        "uai-copilot-workspace-project-chats-collection": UaiProjectChatsCollectionElement;
    }
}
