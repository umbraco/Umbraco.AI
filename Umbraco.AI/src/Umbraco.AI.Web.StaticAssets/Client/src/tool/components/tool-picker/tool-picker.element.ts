import { css, customElement, html, nothing, property, repeat, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { idsChanged } from "../../../core/utils/ids.utils.js";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { UmbFormControlMixin } from "@umbraco-cms/backoffice/validation";
import { UMB_MODAL_MANAGER_CONTEXT } from "@umbraco-cms/backoffice/modal";
import { UaiToolRepository } from "../../repository/tool.repository.js";
import { UAI_ITEM_PICKER_MODAL } from "../../../core/modals/item-picker/item-picker-modal.token.js";
import type { UaiPickableItemModel } from "../../../core/modals/item-picker/types.js";
import type { UaiFrontendToolData } from "../../frontend-tool-repository.js";
import { toCamelCase } from "../../utils.js";

const elementName = "uai-tool-picker";

interface UaiToolItemModel {
    id: string;
    name: string;
    description: string;
    scopeId: string;
    isDestructive: boolean;
    locked?: boolean;
}

/**
 * Tool picker component that allows selecting one or more AI tools. Tools in `lockedValues` are shown
 * locked: they can't be removed and aren't part of `value`.
 *
 * @fires change - Fires when the selection changes (UmbChangeEvent).
 *
 * @example
 * Multiple selection (default):
 * ```html
 * <uai-tool-picker
 *   .value=${["tool-id-1", "tool-id-2"]}
 *   @change=${(e) => console.log(e.target.value)}
 * ></uai-tool-picker>
 * ```
 * @public
 */
@customElement(elementName)
export class UaiToolPickerElement extends UmbFormControlMixin<string[] | undefined, typeof UmbLitElement, undefined>(
    UmbLitElement,
    undefined,
) {
    /**
     * Readonly mode - cannot add or remove.
     */
    @property({ type: Boolean, reflect: true })
    public readonly = false;

    /**
     * Optional frontend tools to include alongside server-fetched tools.
     * These tools will be combined with the backend tools when displaying the picker.
     */
    @property({ type: Array, attribute: false })
    public frontendTools?: UaiFrontendToolData[];

    /**
     * Tool IDs that are always included and can't be removed here, such as those an agent gets from its
     * template. They're shown first, with a lock, and aren't part of `value`.
     */
    // Compared by contents: callers often pass a new array with the same ids on every render.
    @property({ type: Array, attribute: false, hasChanged: idsChanged })
    public lockedValues?: string[];

    /**
     * Tooltip for the lock on locked tools, e.g. to say where they come from. Defaults to "Locked".
     */
    @property({ type: String })
    public lockedHint?: string;

    /**
     * The selected tool ID(s).
     */
    override set value(val: string[] | undefined) {
        this.#setValue(val);
    }
    override get value(): string[] | undefined {
        if (this._selection.length === 0) return undefined;
        return this._selection;
    }

    @state()
    private _selection: string[] = [];

    @state()
    private _items: UaiToolItemModel[] = [];

    @state()
    private _loading = false;

    #toolRepository = new UaiToolRepository(this);

    override updated(changedProperties: Map<PropertyKey, unknown>) {
        super.updated(changedProperties);

        // Reload items when the frontend tools or the locked tools change
        if (changedProperties.has("lockedValues") || (changedProperties.has("frontendTools") && this.#hasItems)) {
            this.#loadItems();
        }
    }

    #setValue(val: string[] | undefined) {
        const newSelection = val ?? [];

        // Check if selection actually changed
        const hasChanged =
            newSelection.length !== this._selection.length ||
            newSelection.some((id, index) => id !== this._selection[index]);

        if (!hasChanged) {
            return;
        }

        this._selection = newSelection;
        this.#loadItems();
    }

    get #locked(): string[] {
        return this.lockedValues ?? [];
    }

    get #hasItems(): boolean {
        return this._selection.length > 0 || this.#locked.length > 0;
    }

    #isLocked(id: string): boolean {
        return this.#locked.some((x) => x.toLowerCase() === id.toLowerCase());
    }

    async #loadItems() {
        if (!this.#hasItems) {
            this._items = [];
            return;
        }

        this._loading = true;

        const { data, error } = await this.#toolRepository.getTools();

        if (!error && data) {
            // Combine backend and frontend tools
            const allTools = [
                ...data,
                ...(this.frontendTools ?? []).map((ft) => ({
                    id: ft.id,
                    name: ft.name,
                    description: ft.description,
                    scopeId: ft.scopeId,
                    isDestructive: false,
                })),
            ];

            // Locked tools first, then the selection in order. A selected tool that's also locked shows once.
            const ids = [
                ...this.#locked.map((id) => ({ id, locked: true })),
                ...this._selection.filter((id) => !this.#isLocked(id)).map((id) => ({ id, locked: false })),
            ];
            this._items = ids
                .map(({ id, locked }): UaiToolItemModel | undefined => {
                    const tool = allTools.find((t) => t.id.toLowerCase() === id.toLowerCase());
                    if (!tool) return undefined;

                    const camelCaseId = toCamelCase(tool.id);
                    const localizedName = this.localize.termOrDefault(`uaiTool_${camelCaseId}Label`, tool.name);
                    const localizedDescription = this.localize.termOrDefault(
                        `uaiTool_${camelCaseId}Description`,
                        tool.description,
                    );

                    return {
                        id: tool.id,
                        name: localizedName,
                        description: localizedDescription,
                        scopeId: tool.scopeId,
                        isDestructive: tool.isDestructive,
                        locked,
                    };
                })
                .filter((item): item is UaiToolItemModel => item !== undefined);
        }

        this._loading = false;
    }

    async #openPicker() {
        const modalManager = await this.getContext(UMB_MODAL_MANAGER_CONTEXT);
        if (!modalManager) return;

        const modal = modalManager.open(this, UAI_ITEM_PICKER_MODAL, {
            data: {
                fetchItems: () => this.#fetchAvailableTools(),
                selectionMode: "multiple",
                title: this.localize.term("uaiTool_selectTool"),
                noResultsMessage: this.localize.term("uaiTool_noToolsAvailable"),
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

    async #fetchAvailableTools(): Promise<UaiPickableItemModel[]> {
        const { data } = await this.#toolRepository.getTools();

        if (!data) return [];

        // Combine backend and frontend tools
        const allTools = [
            ...data,
            ...(this.frontendTools ?? []).map((ft) => ({
                id: ft.id,
                name: ft.name,
                description: ft.description,
                scopeId: ft.scopeId,
                isDestructive: false,
            })),
        ];

        // Filter out already selected and locked items
        return allTools
            .filter((tool) => !this._selection.some((id) => id.toLowerCase() === tool.id.toLowerCase()))
            .filter((tool) => !this.#isLocked(tool.id))
            .map((tool) => {
                const camelCaseId = toCamelCase(tool.id);
                const localizedName = this.localize.termOrDefault(`uaiTool_${camelCaseId}Label`, tool.name);
                const localizedDescription = this.localize.termOrDefault(
                    `uaiTool_${camelCaseId}Description`,
                    tool.description,
                );

                return {
                    value: tool.id,
                    label: localizedName,
                    description: localizedDescription,
                    icon: tool.isDestructive ? "icon-alert" : "icon-wand",
                };
            });
    }

    #addSelections(items: UaiPickableItemModel[]) {
        // Filter out already selected and locked items
        const newValues = items
            .map((item) => item.value)
            .filter((value) => !this._selection.some((id) => id.toLowerCase() === value.toLowerCase()))
            .filter((value) => !this.#isLocked(value));

        if (newValues.length === 0) return;

        this._selection = [...this._selection, ...newValues];

        this.#loadItems();
        this.dispatchEvent(new UmbChangeEvent());
    }

    #onRemove(id: string) {
        this._selection = this._selection.filter((x) => x.toLowerCase() !== id.toLowerCase());
        this._items = this._items.filter((x) => x.id.toLowerCase() !== id.toLowerCase());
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
                    (item) => item.id,
                    (item) => this.#renderItem(item),
                )}
            </uui-ref-list>
        `;
    }

    #renderItem(item: UaiToolItemModel) {
        return html`
            <uui-ref-node name=${item.name} detail=${item.description} readonly>
                <umb-icon slot="icon" name=${item.isDestructive ? "icon-alert" : "icon-wand"}></umb-icon>
                <uui-tag slot="tag" look="secondary">${item.scopeId}</uui-tag>
                ${item.locked
                    ? this.#renderLock()
                    : !this.readonly
                      ? html`
                            <uui-action-bar slot="actions">
                                <uui-button
                                    label="Remove"
                                    @click=${(e: Event) => {
                                        e.stopPropagation();
                                        this.#onRemove(item.id);
                                    }}
                                >
                                    <uui-icon name="icon-trash"></uui-icon>
                                </uui-button>
                            </uui-action-bar>
                        `
                      : nothing}
            </uui-ref-node>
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

    #renderAddButton() {
        if (this.readonly) return nothing;

        return html`
            <uui-button
                id="btn-add"
                look="placeholder"
                @click=${this.#openPicker}
                label=${this.localize.term("uaiTool_addTool")}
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

export default UaiToolPickerElement;

declare global {
    interface HTMLElementTagNameMap {
        [elementName]: UaiToolPickerElement;
    }
}
