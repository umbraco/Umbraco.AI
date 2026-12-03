import { css, customElement, html, nothing, property, repeat, state, when } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { idsChanged } from "../../../core/utils/ids.utils.js";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { UmbFormControlMixin } from "@umbraco-cms/backoffice/validation";
import { UMB_MODAL_MANAGER_CONTEXT } from "@umbraco-cms/backoffice/modal";
import { tryExecute } from "@umbraco-cms/backoffice/resources";
import { KnowledgeSetsService } from "../../../api/sdk.gen.js";
import { UAI_ITEM_PICKER_MODAL } from "../../../core/modals/item-picker/item-picker-modal.token.js";
import type { UaiPickableItemModel } from "../../../core/modals/item-picker/types.js";
import { UAI_KNOWLEDGE_SET_ICON } from "../../constants.js";
import { UaiKnowledgeSetTypeMapper } from "../../type-mapper.js";
import type { UaiKnowledgeSetItemModel } from "../../types.js";

const elementName = "uai-knowledge-set-picker";
const defaultIcon = UAI_KNOWLEDGE_SET_ICON;

/** A selected id, with the installed set it resolves to (undefined when the set is no longer installed). */
interface UaiKnowledgeSetSelection {
    id: string;
    set?: UaiKnowledgeSetItemModel;
    locked?: boolean;
}

/**
 * Picks installed knowledge sets by id. Mirrors `uai-context-picker`, except that ids which no longer
 * resolve (the package providing the set was removed) stay listed as "missing" so they can be removed.
 * Sets in `lockedValues` are shown first, locked: they can't be removed and aren't part of `value`.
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
     * Knowledge set ids that are always included and can't be removed here, such as those an agent gets
     * from its template. They're shown first, with a lock, and aren't part of `value`.
     */
    // Compared by contents: callers often pass a new array with the same ids on every render.
    @property({ type: Array, attribute: false, hasChanged: idsChanged })
    public lockedValues?: string[];

    /**
     * Tooltip for the lock on locked sets, e.g. to say where they come from. Defaults to "Locked".
     */
    @property({ type: String })
    public lockedHint?: string;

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

    #setValue(val: string[] | undefined) {
        const next = val ?? [];
        const changed = next.length !== this._selection.length || next.some((id, i) => id !== this._selection[i]);
        if (!changed) return;

        this._selection = [...next];
        this.#ensureInstalledLoaded();
    }

    override updated(changedProperties: Map<PropertyKey, unknown>) {
        super.updated(changedProperties);
        if (changedProperties.has("lockedValues")) {
            this.#ensureInstalledLoaded();
        }
    }

    #ensureInstalledLoaded() {
        if (!this._installed && (this._selection.length > 0 || (this.lockedValues?.length ?? 0) > 0)) {
            this.#loadInstalled();
        }
    }

    #isLocked(id: string): boolean {
        return (this.lockedValues ?? []).some((x) => x.toLowerCase() === id.toLowerCase());
    }

    async #loadInstalled(): Promise<UaiKnowledgeSetItemModel[]> {
        if (this._installed) return this._installed;

        this._loading = true;
        const { data, error } = await tryExecute(this, KnowledgeSetsService.getAllKnowledgeSets());
        this._loading = false;

        if (error || !data) return [];
        this._installed = data.map(UaiKnowledgeSetTypeMapper.toItemModel);
        return this._installed;
    }

    get #selections(): UaiKnowledgeSetSelection[] {
        const find = (id: string) => this._installed?.find((s) => s.unique.toLowerCase() === id.toLowerCase());
        return [
            ...(this.lockedValues ?? []).map((id) => ({ id, set: find(id), locked: true })),
            ...this._selection.filter((id) => !this.#isLocked(id)).map((id) => ({ id, set: find(id) })),
        ];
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
        const selected = new Set([...this._selection, ...(this.lockedValues ?? [])].map((id) => id.toLowerCase()));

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
        const selected = new Set([...this._selection, ...(this.lockedValues ?? [])].map((id) => id.toLowerCase()));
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
        const selections = this.#selections;
        if (selections.length === 0) return nothing;

        return html`
            <uui-ref-list>
                ${repeat(
                    selections,
                    (selection) => selection.id,
                    (selection) => this.#renderItem(selection),
                )}
            </uui-ref-list>
        `;
    }

    #renderItem({ id, set, locked }: UaiKnowledgeSetSelection) {
        const name = set?.name ?? this.localize.term("uaiKnowledgeSet_missingKnowledgeSet", id);
        const detail = set ? (set.description ?? id) : this.localize.term("uaiKnowledgeSet_missingKnowledgeSetDetail");

        return html`
            <uui-ref-node name=${name} detail=${detail} readonly>
                <umb-icon slot="icon" name=${set ? (set.icon ?? defaultIcon) : "icon-alert"}></umb-icon>
                ${when(
                    set,
                    (s) =>
                        html`<uui-tag slot="tag" look="secondary"
                            >${this.localize.term("uaiKnowledgeSet_itemCount", s.itemCount)}</uui-tag
                        >`,
                )}
                ${locked ? this.#renderLock() : this.readonly ? this.#renderReadonlyHint() : this.#renderRemove(id)}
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

    #renderLock() {
        const hint = this.lockedHint ?? this.localize.term("uaiGeneral_locked");
        return html`
            <uui-action-bar slot="actions">
                <uui-button disabled compact label=${hint} title=${hint}>
                    <uui-icon name="icon-lock"></uui-icon>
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
