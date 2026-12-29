import { css, customElement, html, nothing, property, repeat, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { UMB_MODAL_MANAGER_CONTEXT } from "@umbraco-cms/backoffice/modal";
import type { UaiContextResourceModel } from "../../types.js";
import type { UaiContextResourceTypeItemModel } from "../../../context-resource-type/types.js";
import { UaiContextResourceTypeItemRepository } from "../../../context-resource-type/repository/item/context-resource-type-item.repository.js";
import { UAI_CONTEXT_RESOURCE_TYPE_PICKER_MODAL } from "./context-resource-type-picker-modal.token.js";
import { UAI_RESOURCE_OPTIONS_MODAL } from "./resource-options-modal.token.js";

const elementName = "uai-resource-list";

export interface UaiResourceCardModel extends UaiContextResourceModel {
    resourceType?: UaiContextResourceTypeItemModel;
}

@customElement(elementName)
export class UaiResourceListElement extends UmbLitElement {
    #contextResourceTypeItemRepository = new UaiContextResourceTypeItemRepository(this);
    #contextResourceTypes: UaiContextResourceTypeItemModel[] = [];

    @property({ type: Array })
    public get items(): UaiContextResourceModel[] {
        return this._items;
    }
    public set items(value: UaiContextResourceModel[]) {
        this._items = value ?? [];
        this.#updateCards();
    }

    @state()
    private _items: UaiContextResourceModel[] = [];

    @state()
    private _cards: UaiResourceCardModel[] = [];

    @property({ type: Boolean, reflect: true })
    public readonly = false;

    /**
     * Optional hint for readonly items. When set, each readonly row shows a disabled "no-entry" icon
     * where the remove button would be (keeping tags aligned with editable rows) using this text as
     * its tooltip — e.g. to explain the items are inherited and can't be removed here.
     */
    @property({ type: String })
    public readonlyHint?: string;

    /** Second line for a resource in compact mode. Return undefined to keep the description or type name. */
    @property({ attribute: false })
    public itemDetail?: (item: UaiContextResourceModel) => string | undefined;

    /** Whether a resource can be edited and removed. All can by default. */
    @property({ attribute: false })
    public canChange?: (item: UaiContextResourceModel) => boolean;

    /**
     * Compact mode renders the resources as a thin {@link https://uui.umbraco.com | uui-ref-list}
     * (one row per resource) with a slim full-width "Add" button, instead of the default thumbnail
     * card grid. Use where horizontal space is limited (e.g. the Copilot Workspace context panel).
     */
    @property({ type: Boolean, reflect: true })
    public compact = false;

    constructor() {
        super();
        this.#loadContextResourceTypes();
    }

    async #loadContextResourceTypes() {
        const { data } = await this.#contextResourceTypeItemRepository.requestItems();
        if (data) {
            this.#contextResourceTypes = data;
            this.#updateCards();
        }
    }

    #updateCards() {
        this._cards = this._items.map((item) => ({
            ...item,
            resourceType: this.#contextResourceTypes.find((rt) => rt.id === item.resourceTypeId),
        }));
    }

    async #openPicker() {
        const modalManager = await this.getContext(UMB_MODAL_MANAGER_CONTEXT);
        if (!modalManager) return;

        const pickerModal = modalManager.open(this, UAI_CONTEXT_RESOURCE_TYPE_PICKER_MODAL, {
            data: {
                contextResourceTypes: this.#contextResourceTypes,
            },
        });

        const result = await pickerModal.onSubmit();
        if (!result?.contextResourceType || !result?.resource) return;

        // Create the new resource
        const newResource: UaiContextResourceModel = {
            id: crypto.randomUUID(),
            resourceTypeId: result.contextResourceType.id,
            name: result.resource.name,
            description: result.resource.description ?? null,
            sortOrder: this._items.length,
            settings: result.resource.settings,
            injectionMode: result.resource.injectionMode,
        };

        this._items = [...this._items, newResource];
        this.#updateCards();
        this.dispatchEvent(new UmbChangeEvent());
    }

    async #onEdit(card: UaiResourceCardModel) {
        if (this.#isLocked(card)) return;

        const modalManager = await this.getContext(UMB_MODAL_MANAGER_CONTEXT);
        if (!modalManager) return;

        const optionsModal = modalManager.open(this, UAI_RESOURCE_OPTIONS_MODAL, {
            data: {
                resourceType: card.resourceType,
                resource: {
                    name: card.name,
                    description: card.description,
                    settings: card.settings ?? {},
                    injectionMode: card.injectionMode,
                },
            },
        });

        try {
            const optionsResult = await optionsModal.onSubmit();
            if (!optionsResult?.resource) return;

            // Update the existing resource
            this._items = this._items.map((item) =>
                item.id === card.id
                    ? {
                          ...item,
                          name: optionsResult.resource.name,
                          description: optionsResult.resource.description ?? null,
                          settings: optionsResult.resource.settings,
                          injectionMode: optionsResult.resource.injectionMode,
                      }
                    : item,
            );
            this.#updateCards();
            this.dispatchEvent(new UmbChangeEvent());
        } catch {
            // Modal was cancelled - do nothing
        }
    }

    #isLocked(card: UaiResourceCardModel): boolean {
        return this.readonly || this.canChange?.(card) === false;
    }

    #onRemove(card: UaiResourceCardModel) {
        this._items = this._items.filter((x) => x.id !== card.id);
        this.#updateCards();
        this.dispatchEvent(new UmbChangeEvent());
    }

    override render() {
        if (this.compact) {
            return html`<div class="compact">${this.#renderCompactItems()} ${this.#renderCompactAddButton()}</div>`;
        }
        return html`<div class="container">${this.#renderItems()} ${this.#renderAddButton()}</div>`;
    }

    #renderCompactItems() {
        if (!this._cards?.length) return nothing;
        return html`
            <uui-ref-list>
                ${repeat(
                    this._cards,
                    (item) => item.id,
                    (item) => this.#renderCompactItem(item),
                )}
            </uui-ref-list>
        `;
    }

    #renderCompactItem(card: UaiResourceCardModel) {
        const injectionLabel = card.injectionMode === "Always" ? "Always" : "On-Demand";
        const tagColor = card.injectionMode === "Always" ? "positive" : "default";
        return html`
            <uui-ref-node
                name=${card.name}
                detail=${this.itemDetail?.(card) ??
                (card.description || card.resourceType?.name || card.resourceTypeId)}
                ?readonly=${this.#isLocked(card)}
                @open=${() => this.#onEdit(card)}
            >
                <umb-icon slot="icon" name=${card.resourceType?.icon ?? "icon-document"}></umb-icon>
                <uui-tag slot="tag" color=${tagColor}>${injectionLabel}</uui-tag>
                ${this.readonly
                    ? this.#renderReadonlyHint()
                    : this.#isLocked(card)
                      ? nothing
                      : html`<uui-action-bar slot="actions">${this.#renderRemoveAction(card)}</uui-action-bar>`}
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

    #renderCompactAddButton() {
        if (this.readonly) return nothing;
        return html`
            <uui-button id="btn-add-compact" look="placeholder" @click=${this.#openPicker} label="Add resource">
                <uui-icon name="icon-add"></uui-icon>
                Add
            </uui-button>
        `;
    }

    #renderItems() {
        if (!this._cards?.length) return nothing;
        return html`
            ${repeat(
                this._cards,
                (item) => item.id,
                (item) => this.#renderItem(item),
            )}
        `;
    }

    #renderAddButton() {
        if (this.readonly) return nothing;
        return html`
            <uui-button id="btn-add" look="placeholder" @click=${this.#openPicker} label="Add resource">
                <uui-icon name="icon-add"></uui-icon>
                Add
            </uui-button>
        `;
    }

    #renderItem(card: UaiResourceCardModel) {
        const injectionLabel = card.injectionMode === "Always" ? "Always" : "On-Demand";
        const tagColor = card.injectionMode === "Always" ? "positive" : "default";
        return html`
            <uui-card-block-type name=${card.name} @open=${() => this.#onEdit(card)} ?readonly=${this.#isLocked(card)}>
                <umb-icon name=${card.resourceType?.icon ?? "icon-document"}></umb-icon>
                <uui-tag slot="tag" color=${tagColor}>${injectionLabel}</uui-tag>
                <uui-action-bar slot="actions"> ${this.#renderRemoveAction(card)} </uui-action-bar>
            </uui-card-block-type>
        `;
    }

    #renderRemoveAction(card: UaiResourceCardModel) {
        if (this.#isLocked(card)) return nothing;
        return html`
            <uui-button
                label="Remove"
                look="secondary"
                @click=${(e: Event) => {
                    e.stopPropagation();
                    this.#onRemove(card);
                }}
            >
                <uui-icon name="icon-trash"></uui-icon>
            </uui-button>
        `;
    }

    static override styles = [
        css`
            :host {
                position: relative;
            }
            .container {
                display: grid;
                gap: var(--uui-size-space-3);
                grid-template-columns: repeat(auto-fill, minmax(var(--umb-card-medium-min-width), 1fr));
                grid-auto-rows: var(--umb-card-medium-min-width);
            }

            #btn-add {
                text-align: center;
                height: 100%;
            }

            .compact {
                display: flex;
                flex-direction: column;
                gap: var(--uui-size-space-3);
            }
            /* Thin single-divider rows: uui-ref-list's native row divider provides single lines
               between rows; gap:0 so they touch. The boundary to a stacked list is drawn by the
               consumer. */
            .compact uui-ref-list {
                display: flex;
                flex-direction: column;
                gap: 0;
            }

            #btn-add-compact {
                display: block;
                width: 100%;
            }

            uui-tag {
                white-space: nowrap;
            }

            uui-card-block-type {
                cursor: pointer;
                min-width: auto;
            }

            uui-card-block-type[readonly] {
                cursor: default;
            }

            uui-card-block-type:hover:not([readonly]) {
                background-color: var(--uui-color-surface-emphasis);
            }
        `,
    ];
}

export default UaiResourceListElement;

declare global {
    interface HTMLElementTagNameMap {
        [elementName]: UaiResourceListElement;
    }
}
