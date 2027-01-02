import { css, customElement, html, nothing, property, repeat, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbEntityContext, UmbParentEntityContext } from "@umbraco-cms/backoffice/entity";
import type { ManifestEntityAction, UmbEntityAction } from "@umbraco-cms/backoffice/entity-action";
import { UmbExtensionsApiInitializer } from "@umbraco-cms/backoffice/extension-api";
import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import { UAI_SHARE_ENTITY_TYPE } from "../constants.js";
import { uaiShareRoleKey } from "./share-labels.js";
import { UaiShareEntityContext, type UaiShare, type UaiShareTarget } from "./share.entity.js";

interface RowAction {
    alias: string;
    manifest: ManifestEntityAction;
    api?: UmbEntityAction<unknown>;
}

/**
 * One person in a "Shared with" list, as a `uai:share` entity. Its buttons are whichever entity actions are
 * registered and permitted for that type; the row knows nothing about what they do.
 */
@customElement("uai-share-row")
export class UaiShareRowElement extends UmbLitElement {
    #entity = new UmbEntityContext(this);
    #parent = new UmbParentEntityContext(this);
    #shareContext = new UaiShareEntityContext(this);

    @property({ attribute: false })
    share?: UaiShare;

    @property({ attribute: false })
    target?: UaiShareTarget;

    @property({ type: Boolean })
    isSelf = false;

    @state()
    private _actions: RowAction[] = [];

    override willUpdate() {
        if (!this.share) return;
        this.#entity.setEntityType(UAI_SHARE_ENTITY_TYPE);
        this.#entity.setUnique(this.share.userKey);
        this.#parent.setParent(this.target?.parent);
        this.#shareContext.setShare(this.share, this.target);
    }

    // After the first update, so an action with no conditions is still created with the row's person.
    override firstUpdated() {
        const args = (manifest: ManifestEntityAction) => [
            { entityType: UAI_SHARE_ENTITY_TYPE, unique: this.share!.userKey, meta: manifest.meta },
        ];
        new UmbExtensionsApiInitializer(
            this,
            umbExtensionsRegistry,
            "entityAction",
            args as never,
            (manifest) => (manifest as ManifestEntityAction).forEntityTypes.includes(UAI_SHARE_ENTITY_TYPE),
            (actions) => (this._actions = actions as unknown as RowAction[]),
        );
    }

    // Another package's action can be behind a button, so its failure stops here.
    async #run(action: RowAction) {
        try {
            const href = await action.api?.getHref?.();
            if (href) window.history.pushState(null, "", href);
            else await action.api?.execute?.();
        } catch (error) {
            console.error(`[CopilotWorkspace] The "${action.alias}" action failed.`, error);
        }
    }

    #renderAction(action: RowAction) {
        const meta = action.manifest.meta as { icon?: string; label?: string } | undefined;
        const label = meta?.label ? this.localize.string(meta.label) : action.manifest.name;
        return html`
            <uui-button
                compact
                look="secondary"
                label=${`${label}: ${this.share!.userName}`}
                title=${label}
                @click=${() => this.#run(action)}
            >
                <uui-icon name=${meta?.icon ?? "icon-settings"}></uui-icon>
            </uui-button>
        `;
    }

    override render() {
        const share = this.share;
        if (!share) return nothing;
        const name = this.isSelf ? this.localize.term("uaiCopilotWorkspace_shareYou", share.userName) : share.userName;
        return html`
            <uui-ref-node name=${name} detail=${this.localize.term(uaiShareRoleKey(share.scopeMode))} readonly>
                <uui-icon slot="icon" name="icon-user"></uui-icon>
                ${this._actions.length
                    ? html`<uui-action-bar slot="actions">
                          ${repeat(
                              this._actions,
                              (action) => action.alias,
                              (action) => this.#renderAction(action),
                          )}
                      </uui-action-bar>`
                    : nothing}
            </uui-ref-node>
        `;
    }

    static override styles = [
        css`
            /* uui-ref-list places each row's separator absolutely, against the row. */
            :host {
                display: block;
                position: relative;
            }
        `,
    ];
}

declare global {
    interface HTMLElementTagNameMap {
        "uai-share-row": UaiShareRowElement;
    }
}
