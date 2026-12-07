import { css, customElement, html, nothing, property, repeat, state, when } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { UmbFormControlMixin } from "@umbraco-cms/backoffice/validation";
import { UMB_MODAL_MANAGER_CONTEXT } from "@umbraco-cms/backoffice/modal";
import { UAI_ITEM_PICKER_MODAL } from "../../../core/modals/item-picker/item-picker-modal.token.js";
import type { UaiPickableItemModel } from "../../../core/modals/item-picker/types.js";
import { UAI_KNOWLEDGE_SET_ICON } from "../../constants.js";
import { uaiGetInstalledKnowledgeSets } from "../../knowledge-sets-installed.js";
import type { UaiKnowledgeSetItemModel } from "../../types.js";

const elementName = "uai-knowledge-set-picker";
const defaultIcon = UAI_KNOWLEDGE_SET_ICON;

/** A selected id, with the installed set it resolves to (undefined when the set is no longer installed). */
interface UaiKnowledgeSetSelection {
    id: string;
    set?: UaiKnowledgeSetItemModel;
}

/**
 * Picks installed knowledge sets by id. Mirrors `uai-context-picker`, except that ids which no longer
 * resolve (the package providing the set was removed) stay listed as "missing" so they can be removed.
 */
@customElement(elementName)
export class UaiKnowledgeSetPickerElement extends UmbFormControlMixin<
    string[] | undefined,
    typeof UmbLitElement,
    undefined
>(UmbLitElement, undefined) {
    /**
     * Readonly mode - cannot add or remove.
     */
    @property({ type: Boolean, reflect: true })
    public readonly = false;

    /**
     * Optional hint for readonly items, shown as the tooltip of a disabled marker where the remove
     * button would be (e.g. to explain the items are inherited).
     */
    @property({ type: String })
    public readonlyHint?: string;

    /**
     * The selected knowledge set ids, in order.
     */
    override set value(val: string[] | undefined) {
        this.#setValue(val);
    }
    override get value(): string[] | undefined {
        return this._selection.length === 0 ? undefined : this._selection;
    }

    @state()
    private _selection: string[] = [];

    @state()
    private _installed?: UaiKnowledgeSetItemModel[];

    @state()
    private _loading = false;

    /** Set when the installed sets couldn't be loaded, so selections aren't shown as missing. */
    @state()
    private _loadFailed = false;

    #setValue(val: string[] | undefined) {
        const next = val ?? [];
        const changed = next.length !== this._selection.length || next.some((id, i) => id !== this._selection[i]);
        if (!changed) return;

        this._selection = [...next];
        if (next.length > 0 && !this._installed) {
            this.#loadInstalled();
        }
    }

    async #loadInstalled(): Promise<UaiKnowledgeSetItemModel[]> {
        if (this._installed) return this._installed;

        this._loading = true;
        try {
            this._installed = await uaiGetInstalledKnowledgeSets();
            this._loadFailed = false;
            return this._installed;
        } catch {
            this._loadFailed = true;
            return [];
        } finally {
            this._loading = false;
        }
    }

    get #selections(): UaiKnowledgeSetSelection[] {
        return this._selection.map((id) => ({
            id,
            set: this._installed?.find((s) => s.unique.toLowerCase() === id.toLowerCase()),
        }));
    }

    async #openPicker() {
        const modalManager = await this.getContext(UMB_MODAL_MANAGER_CONTEXT);
        if (!modalManager) return;

        const modal = modalManager.open(this, UAI_ITEM_PICKER_MODAL, {
            data: {
                fetchItems: () => this.#fetchAvailable(),
                selectionMode: "multiple",
                title: this.localize.term("uaiKnowledgeSet_selectKnowledgeSet"),
                noResultsMessage: this.localize.term("uaiKnowledgeSet_noKnowledgeSetsAvailable"),
            },
        });

        try {
            const result = await modal.onSubmit();
            if (result?.selection?.length) {
                this.#add(result.selection.map((item) => item.value));
            }
        } catch {
            // Modal was cancelled
        }
    }

    async #fetchAvailable(): Promise<UaiPickableItemModel[]> {
        const installed = await this.#loadInstalled();
        const selected = new Set(this._selection.map((id) => id.toLowerCase()));

        return installed
            .filter((set) => !selected.has(set.unique.toLowerCase()))
            .map((set) => ({
                value: set.unique,
                label: set.name,
                description: set.description ?? undefined,
                icon: set.icon ?? defaultIcon,
            }));
    }

    #add(ids: string[]) {
        const selected = new Set(this._selection.map((id) => id.toLowerCase()));
        const added = ids.filter((id) => !selected.has(id.toLowerCase()));
        if (added.length === 0) return;

        this._selection = [...this._selection, ...added];
        this.dispatchEvent(new UmbChangeEvent());
    }

    #remove(id: string) {
        this._selection = this._selection.filter((x) => x !== id);
        this.dispatchEvent(new UmbChangeEvent());
    }

    override render() {
        return html`<div class="container">${this.#renderItems()} ${this.#renderAddButton()}</div>`;
    }

    #renderItems() {
        if (this._loading) return html`<uui-loader-bar></uui-loader-bar>`;
        if (this._selection.length === 0) return nothing;

        return html`
            <uui-ref-list>
                ${repeat(
                    this.#selections,
                    (selection) => selection.id,
                    (selection) => this.#renderItem(selection),
                )}
            </uui-ref-list>
        `;
    }

    #renderItem({ id, set }: UaiKnowledgeSetSelection) {
        // When the list couldn't be loaded, an unresolved id is unknown, not missing.
        const unknown = !set && this._loadFailed;
        const name = set?.name ?? (unknown ? id : this.localize.term("uaiKnowledgeSet_missingKnowledgeSet", id));
        const detail = set
            ? (set.description ?? id)
            : this.localize.term(
                  unknown ? "uaiKnowledgeSet_loadFailedDetail" : "uaiKnowledgeSet_missingKnowledgeSetDetail",
              );

        return html`
            <uui-ref-node name=${name} detail=${detail} readonly>
                <umb-icon
                    slot="icon"
                    name=${set ? (set.icon ?? defaultIcon) : unknown ? defaultIcon : "icon-alert"}
                ></umb-icon>
                ${when(
                    set,
                    (s) =>
                        html`<uui-tag slot="tag" look="secondary"
                            >${this.localize.term("uaiKnowledgeSet_itemCount", s.itemCount)}</uui-tag
                        >`,
                )}
                ${this.readonly ? this.#renderReadonlyHint() : this.#renderRemove(id)}
            </uui-ref-node>
        `;
    }

    #renderRemove(id: string) {
        return html`
            <uui-action-bar slot="actions">
                <uui-button
                    label=${this.localize.term("general_remove")}
                    @click=${(e: Event) => {
                        e.stopPropagation();
                        this.#remove(id);
                    }}
                >
                    <uui-icon name="icon-trash"></uui-icon>
                </uui-button>
            </uui-action-bar>
        `;
    }

    #renderReadonlyHint() {
        if (!this.readonlyHint) return nothing;
        return html`
            <uui-action-bar slot="actions">
                <uui-button disabled compact label=${this.readonlyHint} title=${this.readonlyHint}>
                    <uui-icon name="icon-block"></uui-icon>
                </uui-button>
            </uui-action-bar>
        `;
    }

    #renderAddButton() {
        if (this.readonly) return nothing;

        return html`
            <uui-button
                id="btn-add"
                look="placeholder"
                @click=${this.#openPicker}
                label=${this.localize.term("uaiKnowledgeSet_addKnowledgeSet")}
            >
                <uui-icon name="icon-add"></uui-icon>
                ${this.localize.term("general_add")}
            </uui-button>
        `;
    }

    static override styles = [
        css`
            :host {
                display: block;
            }

            .container {
                display: flex;
                flex-direction: column;
                gap: var(--uui-size-space-3);
            }

            #btn-add {
                width: 100%;
            }

            uui-tag {
                white-space: nowrap;
            }
        `,
    ];
}

export default UaiKnowledgeSetPickerElement;

declare global {
    interface HTMLElementTagNameMap {
        [elementName]: UaiKnowledgeSetPickerElement;
    }
}
