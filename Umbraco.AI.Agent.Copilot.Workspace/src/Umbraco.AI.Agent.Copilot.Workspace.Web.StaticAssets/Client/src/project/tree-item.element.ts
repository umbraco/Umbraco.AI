import { css, customElement, html, nothing, property, repeat } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbEntityContext } from "@umbraco-cms/backoffice/entity";
import type { UaiSidebarProject } from "../conversation/grouping.js";
import {
    UAI_CONVERSATION_SHARED_FLAG,
    UAI_CONVERSATION_SHARED_WITH_ME_FLAG,
    UAI_PROJECT_ENTITY_TYPE,
} from "../constants.js";
import { UaiSharedConversationRowContext } from "../conversation/shared-with-me-row.context.js";
import { copilotWorkspaceProjectPath } from "../paths.js";
import "../conversation/tree-item.element.js";

/**
 * A collapsible project node in the sidebar tree. Uses `uui-menu-item` (the same chrome as
 * conversation nodes) so the ⋯ actions reveal on hover and align consistently, and the caret /
 * children come from the component itself. Provides the project's `UMB_ENTITY_CONTEXT` so the shared
 * project entity actions (New chat / Delete) render in its ⋯ menu. Clicking the name opens the project
 * workspace; the caret toggles the child conversations (expansion state is owned + persisted by the
 * list).
 */
@customElement("uai-copilot-workspace-project-tree-item")
export class UaiCopilotWorkspaceProjectTreeItemElement extends UmbLitElement {
    #entityContext = new UmbEntityContext(this);
    /** Says who shared it, for the sign's label. */
    #sharedContext = new UaiSharedConversationRowContext(this);

    @property({ attribute: false })
    project?: UaiSidebarProject;

    @property({ type: Boolean })
    open = false;

    /** Current router path, for active highlighting (self + children). */
    @property({ type: String })
    activePath?: string;

    override willUpdate(changed: Map<PropertyKey, unknown>) {
        super.willUpdate(changed);
        if (changed.has("project") && this.project) {
            this.#entityContext.setEntityType(UAI_PROJECT_ENTITY_TYPE);
            this.#entityContext.setUnique(this.project.projectId);
            this.#sharedContext.setOwnerDisplayName(this.project.sharedByOwner);
        }
    }

    // The caret fires show-children/hide-children; we own the (persisted) state, so preventDefault and
    // let the list flip it via the `toggle` event.
    #onToggle = (event: Event) => {
        event.preventDefault();
        event.stopPropagation();
        this.dispatchEvent(new CustomEvent("toggle", { bubbles: true, composed: true }));
    };

    override render() {
        const project = this.project;
        if (!project) return nothing;
        const path = copilotWorkspaceProjectPath(project.projectId);
        const active = this.activePath?.includes(path) ?? false;

        return html`
            <uui-menu-item
                label=${project.name}
                href=${path}
                ?active=${active}
                .hasChildren=${true}
                .showChildren=${this.open}
                @show-children=${this.#onToggle}
                @hide-children=${this.#onToggle}
            >
                <div id="icon-container" slot="icon">
                    <umb-entity-sign-bundle
                        .entityType=${UAI_PROJECT_ENTITY_TYPE}
                        .entityFlags=${this.#signFlags(project)}
                    >
                        <uui-icon name="icon-folder"></uui-icon>
                    </umb-entity-sign-bundle>
                </div>
                <umb-entity-actions-dropdown slot="actions" compact .label=${project.name}>
                    <uui-symbol-more slot="label"></uui-symbol-more>
                </umb-entity-actions-dropdown>
                ${this.open ? this.#renderChildren(project) : nothing}
            </uui-menu-item>
        `;
    }

    #signFlags(project: UaiSidebarProject) {
        if (project.sharedByOwner !== undefined) return [{ alias: UAI_CONVERSATION_SHARED_WITH_ME_FLAG }];
        return project.hasActiveShares ? [{ alias: UAI_CONVERSATION_SHARED_FLAG }] : [];
    }

    #onLoadMore = (event: Event) => {
        event.stopPropagation();
        this.dispatchEvent(new CustomEvent("load-more", { bubbles: true, composed: true }));
    };

    #onRetry = (event: Event) => {
        event.stopPropagation();
        this.dispatchEvent(new CustomEvent("retry", { bubbles: true, composed: true }));
    };

    #renderFailed() {
        return html`<uui-menu-item
                class="empty"
                disabled
                label=${this.localize.term("uaiCopilotWorkspace_projectChatsLoadFailed")}
            ></uui-menu-item>
            <uui-button
                id="retry"
                look="secondary"
                label=${this.localize.term("general_retry")}
                @click=${this.#onRetry}
            ></uui-button>`;
    }

    #renderChildren(project: UaiSidebarProject) {
        return html`${this.#renderConversations(project)} ${project.hasFailed ? this.#renderFailed() : nothing}
        ${project.hasMore
            ? html`<uui-button
                  id="load-more"
                  look="secondary"
                  state=${project.isLoading ? "waiting" : nothing}
                  label=${this.localize.term("actions_loadMore")}
                  @click=${this.#onLoadMore}
              ></uui-button>`
            : nothing}`;
    }

    #renderConversations(project: UaiSidebarProject) {
        if (project.conversations.length === 0 && project.isLoading) {
            return html`<uui-loader-bar></uui-loader-bar>`;
        }
        if (project.conversations.length === 0 && !project.hasFailed) {
            // Rendered as a (disabled) nested menu item so it inherits the same child indentation as
            // real conversation items, rather than sitting at the project's own indent level.
            return html`
                <uui-menu-item
                    class="empty"
                    disabled
                    label=${this.localize.term("uaiCopilotWorkspace_projectNoConversations")}
                ></uui-menu-item>
            `;
        }
        return repeat(
            project.conversations,
            (c) => c.id,
            (c) => html`
                <uai-copilot-workspace-conversation-tree-item
                    .conversation=${c}
                    .activePath=${this.activePath}
                ></uai-copilot-workspace-conversation-tree-item>
            `,
        );
    }

    static override styles = [
        css`
            :host {
                display: block;
            }
            /* The same sign placement and cut-out ring as a chat's row. */
            #icon-container {
                position: relative;
                font-size: 15px;
            }
            uui-menu-item {
                --umb-sign-bundle-bg: var(--uui-color-surface);
            }
            uui-menu-item:hover {
                --umb-sign-bundle-bg: var(--uui-color-surface-emphasis);
            }
            uui-menu-item[active] {
                --umb-sign-bundle-bg: var(--uui-color-current);
            }
            uui-menu-item[active]:hover {
                --umb-sign-bundle-bg: var(--uui-color-current-emphasis);
            }
            #load-more,
            #retry {
                display: flex;
                margin: var(--uui-size-space-2) var(--uui-size-space-4);
            }
            .empty {
                font-style: italic;
            }
        `,
    ];
}

export default UaiCopilotWorkspaceProjectTreeItemElement;

declare global {
    interface HTMLElementTagNameMap {
        "uai-copilot-workspace-project-tree-item": UaiCopilotWorkspaceProjectTreeItemElement;
    }
}
