import { css, customElement, html, nothing, property, repeat, state, when } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { UmbFormControlMixin } from "@umbraco-cms/backoffice/validation";
import { UMB_MODAL_MANAGER_CONTEXT } from "@umbraco-cms/backoffice/modal";
import { tryExecute } from "@umbraco-cms/backoffice/resources";
import { ContextsService } from "../../../api/sdk.gen.js";
import { UAI_ITEM_PICKER_MODAL } from "../../../core/modals/item-picker/item-picker-modal.token.js";
import type { UaiPickableItemModel } from "../../../core/modals/item-picker/types.js";
import { UaiContextTypeMapper } from "../../type-mapper.js";
import type { UaiContextItemModel } from "../../types.js";

const elementName = "uai-context-picker";

@customElement(elementName)
export class UaiContextPickerElement extends UmbFormControlMixin<
    string | string[] | undefined,
    typeof UmbLitElement,
    undefined
>(UmbLitElement, undefined) {
    /**
     * Allow selecting multiple contexts.
     */
    @property({ type: Boolean })
    public multiple = false;

    /**
     * Readonly mode - cannot add or remove.
     */
    @property({ type: Boolean, reflect: true })
    public readonly = false;

    /**
     * Optional hint for readonly items. When set, each readonly row shows a disabled "no-entry" icon
     * where the remove button would be (keeping tags aligned with editable rows) using this text as
     * its tooltip — e.g. to explain the items are inherited and can't be removed here.
     */
    @property({ type: String })
    public readonlyHint?: string;

    /** Second line for a selected item, in place of its alias. Return undefined to keep the alias. */
    @property({ attribute: false })
    public itemDetail?: (id: string) => string | undefined;

    /** Whether a selected item can be removed. Items that can't have no remove button. All can by default. */
    @property({ attribute: false })
    public canRemove?: (id: string) => boolean;

    /**
     * Compact mode renders thin single-divider rows and a slim full-width Add button, matching
     * `uai-resource-list`'s compact mode. Use where horizontal space is limited, e.g. a user profile box.
     */
    @property({ type: Boolean, reflect: true })
    public compact = false;

    /**
     * Minimum number of required contexts.
     */
    @property({ type: Number })
    public min?: number;

    /**
     * Maximum number of allowed contexts.
     */
    @property({ type: Number })
    public max?: number;

    /**
     * The selected context ID(s).
     * - Single mode: string | undefined
     * - Multiple mode: string[] | undefined
     */
    override set value(val: string | string[] | undefined) {
        this.#setValue(val);
    }
    override get value(): string | string[] | undefined {
        if (this._selection.length === 0) return undefined;
        return this.multiple ? this._selection : this._selection[0];
    }

    @state()
    private _selection: string[] = [];

    @state()
    private _items: UaiContextItemModel[] = [];

    @state()
    private _loading = false;

    #setValue(val: string | string[] | undefined) {
        // Normalize to array for comparison
        const newSelection = !val ? [] : Array.isArray(val) ? val : [val];

        // Check if selection actually changed to avoid unnecessary API calls
        const hasChanged =
            newSelection.length !== this._selection.length ||
            newSelection.some((id, index) => id !== this._selection[index]);

        if (!hasChanged) {
            return;
        }

        this._selection = newSelection;

        if (newSelection.length === 0) {
            this._items = [];
            return;
        }

        this.#loadItems();
    }

    async #loadItems() {
        if (this._selection.length === 0) {
            this._items = [];
            return;
        }

        this._loading = true;

        // Fetch all contexts and filter to selected ones
        const { data, error } = await tryExecute(this, ContextsService.getAllContexts({ query: { take: 1000 } }));

        if (!error && data) {
            const allItems = data.items.map(UaiContextTypeMapper.toItemModel);
            // Preserve selection order
            this._items = this._selection
                .map((id) => allItems.find((item) => item.unique === id))
                .filter((item): item is UaiContextItemModel => item !== undefined);
        }

        this._loading = false;
    }

    async #openPicker() {
        const modalManager = await this.getContext(UMB_MODAL_MANAGER_CONTEXT);
        if (!modalManager) return;

        const modal = modalManager.open(this, UAI_ITEM_PICKER_MODAL, {
            data: {
                fetchItems: () => this.#fetchAvailableContexts(),
                selectionMode: this.multiple ? "multiple" : "single",
                title: this.localize.term("uaiContext_selectContext"),
                noResultsMessage: this.localize.term("uaiContext_noContextsAvailable"),
            },
        });

        try {
            const result = await modal.onSubmit();
            if (result?.selection?.length) {
                this.#addSelections(result.selection);
            }
        } catch {
            // Modal was cancelled
        }
    }

    async #fetchAvailableContexts(): Promise<UaiPickableItemModel[]> {
        const { data } = await tryExecute(this, ContextsService.getAllContexts({ query: { take: 1000 } }));

        if (!data) return [];

        // Filter out already selected items
        return data.items
            .filter((ctx) => !this._selection.includes(ctx.id))
            .map((ctx) => ({
                value: ctx.id,
                label: ctx.name,
                description: ctx.alias,
                icon: "icon-wand",
            }));
    }

    #addSelections(items: UaiPickableItemModel[]) {
        // Filter out already selected items
        const newValues = items.map((item) => item.value).filter((value) => !this._selection.includes(value));

        if (newValues.length === 0) return;

        if (this.multiple) {
            this._selection = [...this._selection, ...newValues];
        } else {
            // Single mode: only take the first item
            this._selection = [newValues[0]];
        }

        this.#loadItems();
        this.dispatchEvent(new UmbChangeEvent());
    }

    #onRemove(id: string) {
        this._selection = this._selection.filter((x) => x !== id);
        this._items = this._items.filter((x) => x.unique !== id);
        this.dispatchEvent(new UmbChangeEvent());
    }

    override render() {
        return html` <div class="container">${this.#renderItems()} ${this.#renderAddButton()}</div> `;
    }

    #renderItems() {
        if (this._loading) {
            return html`<uui-loader-bar></uui-loader-bar>`;
        }

        if (!this._items.length) return nothing;

        return html`
            <uui-ref-list>
                ${repeat(
                    this._items,
                    (item) => item.unique,
                    (item) => this.#renderItem(item),
                )}
            </uui-ref-list>
        `;
    }

    #renderItem(item: UaiContextItemModel) {
        return html`
            <uui-ref-node name=${item.name} detail=${this.itemDetail?.(item.unique) ?? item.alias} readonly>
                <umb-icon slot="icon" name="icon-wand"></umb-icon>
                ${when(
                    item.resourceCount > 0,
                    () => html` <uui-tag slot="tag" look="secondary">${item.resourceCount} resources</uui-tag> `,
                )}
                ${this.readonly
                    ? this.#renderReadonlyHint()
                    : this.canRemove?.(item.unique) === false
                      ? nothing
                      : html`
                            <uui-action-bar slot="actions">
                                <uui-button
                                    label="Remove"
                                    @click=${(e: Event) => {
                                        e.stopPropagation();
                                        this.#onRemove(item.unique);
                                    }}
                                >
                                    <uui-icon name="icon-trash"></uui-icon>
                                </uui-button>
                            </uui-action-bar>
                        `}
            </uui-ref-node>
        `;
    }

    /** A disabled "no-entry" marker shown for readonly items when a {@link readonlyHint} is set —
     * keeps tags aligned with editable rows and explains (via tooltip) why there's no remove button. */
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
        if (this.max && this._selection.length >= this.max) return nothing;
        // For single-select, hide add button if already have a selection
        if (!this.multiple && this._selection.length > 0) return nothing;

        return html`
            <uui-button
                id="btn-add"
                look="placeholder"
                @click=${this.#openPicker}
                label=${this.localize.term("uaiContext_addContext")}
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

            :host([compact]) uui-ref-list {
                display: flex;
                flex-direction: column;
                gap: 0;
            }

            uui-tag {
                white-space: nowrap;
            }
        `,
    ];
}

export default UaiContextPickerElement;

declare global {
    interface HTMLElementTagNameMap {
        [elementName]: UaiContextPickerElement;
    }
}
