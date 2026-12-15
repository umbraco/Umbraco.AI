import { css, customElement, html, nothing, property, state } from "@umbraco-cms/backoffice/external/lit";
import type { PropertyValues } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { umbConfirmModal, umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import {
    UAI_MEMORY_DELETED_EVENT,
    UAI_MEMORY_KEEP_FAILED_EVENT,
    UAI_MEMORY_MOVED_EVENT,
    UAI_MEMORY_UPDATED_EVENT,
} from "./memory-list.events.js";
import {
    escapeForLocalizedHtml,
    formatMemoryDate,
    formatMemoryExpiry,
    isMemoryLayerFull,
    memoryHoldReasonKey,
} from "../format.js";
import { UaiMemoryRepository } from "../repository/memory.repository.js";
import { UAI_EDIT_MEMORY_MODAL } from "../modals/edit-memory/edit-memory-modal.token.js";
import type { UaiMemoryGroupModel, UaiMemoryModel, UaiMemoryMoveOption } from "../types.js";

/**
 * A table of memories in titled groups (a group with no headline is a plain list). Used for "Your AI"
 * (one group per space) and for a project's Memory tab (one group, read-only for people who can't edit).
 * With `stacked`, each memory takes two lines instead of a row of columns, for narrow places.
 * Edit opens the edit dialog and Delete asks first; the list updates itself and fires an event for
 * the owner, which keeps the source of the data.
 */
@customElement("uai-memory-list")
export class UaiMemoryListElement extends UmbLitElement {
    #repository = new UaiMemoryRepository(this);

    /** The groups to show. Replacing it resets any edits the list applied itself. */
    @property({ attribute: false })
    groups: UaiMemoryGroupModel[] = [];

    /** Hides the Edit and Delete buttons. Rows the user can't edit never show them either. */
    @property({ type: Boolean })
    readonly = false;

    @property({ type: Boolean, attribute: "hide-status" })
    hideStatus = false;

    @property({ type: Boolean, attribute: "hide-saved-by" })
    hideSavedBy = false;

    /** Shows each memory as its text with a line of details under it, for narrow places such as the profile dialog. */
    @property({ type: Boolean, reflect: true })
    stacked = false;

    /** Where the memories live, e.g. "the Spring rebrand project", shown in the edit dialog. */
    @property({ attribute: false })
    location?: string;

    /** The places a memory can move to from the edit dialog. Leave it out, or return none, for no "Used by" field. */
    @property({ attribute: false })
    moveOptions?: (memory: UaiMemoryModel) => UaiMemoryMoveOption[];

    /** Names who uses a memory now, for the first choice in the edit dialog's "Used by" field. Defaults to its group's headline. */
    @property({ attribute: false })
    currentPlace?: (memory: UaiMemoryModel) => string;

    #notificationContext?: typeof UMB_NOTIFICATION_CONTEXT.TYPE;

    constructor() {
        super();
        this.consumeContext(UMB_NOTIFICATION_CONTEXT, (context) => {
            this.#notificationContext = context;
        });
    }

    @state() private _groups: UaiMemoryGroupModel[] = [];

    /** The Status column shows when asked for, and always when a row is held, so Keep and Discard are explained. */
    get #showStatus() {
        return !this.hideStatus || this._groups.some((g) => g.memories.some((m) => m.status.toLowerCase() === "held"));
    }

    protected override willUpdate(changed: PropertyValues<this>) {
        if (changed.has("groups")) this._groups = this.groups;
    }

    async #edit(memory: UaiMemoryModel) {
        let result;
        try {
            const group = this._groups.find((g) => g.memories.some((m) => m.id === memory.id));
            result = await umbOpenModal(this, UAI_EDIT_MEMORY_MODAL, {
                data: {
                    memory,
                    location: this.location,
                    currentPlace: this.currentPlace?.(memory) ?? group?.headline,
                    moveOptions: this.moveOptions?.(memory),
                },
            });
        } catch {
            return; // Cancelled: the modal rejects, nothing changed.
        }
        if (result.moved) {
            // Which group it belongs in now is the owner's call, so drop the row and let the owner regroup it.
            this._groups = this._groups.map((group) => ({
                ...group,
                memories: group.memories.filter((m) => m.id !== result.memory.id),
            }));
            this.dispatchEvent(new CustomEvent(UAI_MEMORY_MOVED_EVENT, { detail: result.memory }));
            return;
        }
        this._groups = this._groups.map((group) => ({
            ...group,
            memories: group.memories.map((m) => (m.id === result.memory.id ? result.memory : m)),
        }));
        this.dispatchEvent(new CustomEvent(UAI_MEMORY_UPDATED_EVENT, { detail: result.memory }));
    }

    async #delete(memory: UaiMemoryModel) {
        try {
            await umbConfirmModal(this, {
                headline: this.localize.term("uaiMemory_deleteHeadline"),
                content: this.localize.term("uaiMemory_deleteConfirm", escapeForLocalizedHtml(memory.text)),
                color: "danger",
                confirmLabel: this.localize.term("general_delete"),
            });
        } catch {
            return; // Cancelled: the modal rejects, nothing is deleted.
        }
        const { error } = await this.#repository.delete(memory.id);
        if (error) return;
        this._groups = this._groups.map((group) => ({
            ...group,
            memories: group.memories.filter((m) => m.id !== memory.id),
        }));
        this.dispatchEvent(new CustomEvent(UAI_MEMORY_DELETED_EVENT, { detail: memory.id }));
    }

    /** Makes a held memory active. On failure the row stays held and the owner decides what to tell the user. */
    async #keep(memory: UaiMemoryModel) {
        const { data, error } = await this.#repository.keep(memory.id);
        if (error || !data) {
            // Cancelable: an owner that words the failure itself (a project) calls preventDefault.
            const handled = !this.dispatchEvent(
                new CustomEvent(UAI_MEMORY_KEEP_FAILED_EVENT, { detail: { memory, error }, cancelable: true }),
            );
            if (!handled) {
                const key = isMemoryLayerFull(error) ? "uaiMemory_layerFull" : "uaiMemory_keepFailed";
                this.#notificationContext?.peek("danger", { data: { message: this.localize.term(key) } });
            }
            return;
        }
        this._groups = this._groups.map((group) => ({
            ...group,
            memories: group.memories.map((m) => (m.id === data.id ? data : m)),
        }));
        this.dispatchEvent(new CustomEvent(UAI_MEMORY_UPDATED_EVENT, { detail: data }));
    }

    /** Discarding a held memory deletes it, without asking: it was never in use. */
    async #discard(memory: UaiMemoryModel) {
        const { error } = await this.#repository.delete(memory.id);
        if (error) return;
        this._groups = this._groups.map((group) => ({
            ...group,
            memories: group.memories.filter((m) => m.id !== memory.id),
        }));
        this.dispatchEvent(new CustomEvent(UAI_MEMORY_DELETED_EVENT, { detail: memory.id }));
    }

    #renderHeldActions(memory: UaiMemoryModel) {
        return html`<uui-button
                compact
                look="secondary"
                color="positive"
                label=${`${this.localize.term("uaiMemory_keep")}: ${memory.text}`}
                @click=${() => this.#keep(memory)}
                >${this.localize.term("uaiMemory_keep")}</uui-button
            >
            <uui-button
                compact
                look="secondary"
                label=${`${this.localize.term("general_discard")}: ${memory.text}`}
                @click=${() => this.#discard(memory)}
                >${this.localize.term("general_discard")}</uui-button
            >`;
    }

    #kind(memory: UaiMemoryModel) {
        // The server sends "fact" or "lesson"; the keys are kindFact and kindLesson.
        const key = `uaiMemory_kind${memory.kind.charAt(0).toUpperCase()}${memory.kind.slice(1)}`;
        const label = this.localize.term(key);
        return label === key ? memory.kind : label;
    }

    #holdReasonText(reason?: string | null): string {
        const key = memoryHoldReasonKey(reason);
        return key ? this.localize.term(key) : "";
    }

    #renderStatus(memory: UaiMemoryModel) {
        if (memory.status.toLowerCase() === "active") return nothing;
        const held = memory.status.toLowerCase() === "held";
        return html`<uui-tag
            look="secondary"
            color=${held ? "warning" : "default"}
            title=${this.#holdReasonText(memory.holdReason)}
        >
            ${held ? this.localize.term("uaiMemory_statusHeld") : memory.status}
        </uui-tag>`;
    }

    #renderActions(memory: UaiMemoryModel) {
        const actions = !this.readonly && memory.canEdit;
        if (!actions) return nothing;
        if (memory.status.toLowerCase() === "held") return this.#renderHeldActions(memory);
        return html`<uui-action-bar>
            <uui-button
                compact
                label=${`${this.localize.term("general_edit")}: ${memory.text}`}
                @click=${() => this.#edit(memory)}
            >
                <uui-icon name="icon-edit"></uui-icon>
            </uui-button>
            <uui-button
                compact
                label=${`${this.localize.term("general_delete")}: ${memory.text}`}
                @click=${() => this.#delete(memory)}
            >
                <uui-icon name="icon-trash"></uui-icon>
            </uui-button>
        </uui-action-bar>`;
    }

    #renderRow(memory: UaiMemoryModel) {
        return html`<tr>
            <td class="text">${memory.text}</td>
            <td><uui-tag look="secondary">${this.#kind(memory)}</uui-tag></td>
            ${this.#showStatus ? html`<td>${this.#renderStatus(memory)}</td>` : nothing}
            <td class="date">${formatMemoryExpiry(memory.expiresAt)}</td>
            ${this.hideSavedBy
                ? nothing
                : html`<td>${memory.savedBy?.name ?? this.localize.term("uaiMemory_deletedUser")}</td>`}
            <td class="date">${formatMemoryDate(memory.dateCreated)}</td>
            ${this.readonly ? nothing : html`<td class="actions">${this.#renderActions(memory)}</td>`}
        </tr>`;
    }

    #renderGroupHeadline(group: UaiMemoryGroupModel) {
        return html`<strong>${group.headline}</strong>${group.note ? html` · <span>${group.note}</span>` : nothing}`;
    }

    #renderStackedItem(memory: UaiMemoryModel) {
        const until = formatMemoryExpiry(memory.expiresAt);
        const details = [
            until ? `${this.localize.term("uaiMemory_until")} ${until}` : "",
            this.hideSavedBy ? "" : (memory.savedBy?.name ?? this.localize.term("uaiMemory_deletedUser")),
            `${this.localize.term("uaiMemory_saved")} ${formatMemoryDate(memory.dateCreated)}`,
        ].filter(Boolean);
        return html`<li class="item">
            <div class="text">${memory.text}</div>
            ${this.readonly ? nothing : html`<div class="actions">${this.#renderActions(memory)}</div>`}
            <div class="meta">
                <uui-tag look="secondary">${this.#kind(memory)}</uui-tag>
                ${this.#showStatus ? this.#renderStatus(memory) : nothing}
                <span>${details.join(" · ")}</span>
            </div>
        </li>`;
    }

    #renderStacked() {
        return html`<ul>
            ${this._groups.map(
                (group) => html`
                    ${group.headline ? html`<li class="group">${this.#renderGroupHeadline(group)}</li>` : nothing}
                    ${group.memories.map((memory) => this.#renderStackedItem(memory))}
                `,
            )}
        </ul>`;
    }

    override render() {
        if (this.stacked) return this.#renderStacked();
        const columns = 4 + (this.#showStatus ? 1 : 0) + (this.hideSavedBy ? 0 : 1) + (this.readonly ? 0 : 1);
        return html`<table>
            <thead>
                <tr>
                    <th>${this.localize.term("uaiMemory_memory")}</th>
                    <th>${this.localize.term("uaiMemory_kind")}</th>
                    ${this.#showStatus ? html`<th>${this.localize.term("general_status")}</th>` : nothing}
                    <th>${this.localize.term("uaiMemory_until")}</th>
                    ${this.hideSavedBy ? nothing : html`<th>${this.localize.term("uaiMemory_savedByColumn")}</th>`}
                    <th>${this.localize.term("uaiMemory_saved")}</th>
                    ${this.readonly ? nothing : html`<th></th>`}
                </tr>
            </thead>
            <tbody>
                ${this._groups.map(
                    (group) => html`
                        ${group.headline
                            ? html`<tr class="group">
                                  <th colspan=${columns}>${this.#renderGroupHeadline(group)}</th>
                              </tr>`
                            : nothing}
                        ${group.memories.map((memory) => this.#renderRow(memory))}
                    `,
                )}
            </tbody>
        </table>`;
    }

    static override styles = [
        css`
            :host {
                display: block;
            }
            table {
                width: 100%;
                border-collapse: collapse;
                background: var(--uui-color-surface);
            }
            th,
            td {
                padding: var(--uui-size-space-3) var(--uui-size-space-4);
                text-align: left;
                vertical-align: middle;
                border-bottom: 1px solid var(--uui-color-border);
            }
            thead th {
                font-weight: bold;
            }
            /* No line under the last row, so it doesn't cut across the rounded corner of a box around the list. */
            tbody tr:last-child > * {
                border-bottom: none;
            }
            tr.group th {
                background: var(--uui-color-surface-alt);
                font-weight: normal;
            }
            .date {
                white-space: nowrap;
            }
            .text {
                width: 100%;
            }
            .actions {
                white-space: nowrap;
                text-align: right;
            }
            /* uui-button's default look keeps a clear background on hover, so the icons gave no feedback. */
            uui-action-bar {
                --uui-button-background-color-hover: var(--uui-color-surface-emphasis);
                --uui-button-contrast-hover: var(--uui-color-interactive-emphasis);
            }

            ul {
                list-style: none;
                margin: 0;
                padding: 0;
            }
            li {
                padding: var(--uui-size-space-3) var(--uui-size-space-4);
                border-bottom: 1px solid var(--uui-color-border);
            }
            li:last-child {
                border-bottom: none;
            }
            li.group {
                background: var(--uui-color-surface-alt);
            }
            li.item {
                padding-block: var(--uui-size-space-3);
                display: grid;
                grid-template-columns: 1fr auto;
                column-gap: var(--uui-size-space-3);
                align-items: start;
            }
            li.item .text {
                overflow-wrap: anywhere;
            }
            li.item .actions {
                margin: calc(-1 * var(--uui-size-space-2)) 0;
            }
            li.item .meta {
                grid-column: 1 / -1;
                margin-top: var(--uui-size-space-1);
                display: flex;
                flex-wrap: wrap;
                align-items: center;
                gap: var(--uui-size-space-2);
                font-size: var(--uui-type-small-size);
                line-height: 1.2;
                color: var(--uui-color-text-alt);
            }
        `,
    ];
}

declare global {
    interface HTMLElementTagNameMap {
        "uai-memory-list": UaiMemoryListElement;
    }
}

export default UaiMemoryListElement;
