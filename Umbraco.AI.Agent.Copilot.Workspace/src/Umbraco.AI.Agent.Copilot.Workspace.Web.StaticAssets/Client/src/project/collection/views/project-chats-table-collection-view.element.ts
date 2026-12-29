import { css, customElement, html, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_COLLECTION_CONTEXT } from "@umbraco-cms/backoffice/collection";
import type {
    UmbTableColumn,
    UmbTableConfig,
    UmbTableElement,
    UmbTableItem,
    UmbTableOrderedEvent,
} from "@umbraco-cms/backoffice/components";
import type { UaiProjectChatsCollectionContext } from "../chats-collection.context.js";
import type { UaiProjectChatItemModel, UaiProjectChatsFilterModel } from "../types.js";
import { UaiListHoldController } from "../../../conversation/list-hold.controller.js";
import { copilotWorkspaceConversationPath } from "../../../paths.js";
import "./project-chat-actions.element.js";

/** The Chats tab's table. A column header sorts it, on the server. */
@customElement("uai-copilot-workspace-project-chats-table")
export class UaiProjectChatsTableCollectionViewElement extends UmbLitElement {
    @state() private _items: UaiProjectChatItemModel[] = [];
    @state() private _filter: UaiProjectChatsFilterModel = {};

    #context?: UaiProjectChatsCollectionContext;
    #config: UmbTableConfig = { allowSelection: false };

    constructor() {
        super();
        const hold = new UaiListHoldController(this, () => this.#context?.applyOrder());
        this.consumeContext(UMB_COLLECTION_CONTEXT, (context) => {
            this.#context = context as unknown as UaiProjectChatsCollectionContext | undefined;
            this.#context?.holdWhile(() => hold.isHeld);
            this.observe(this.#context?.items, (items) => (this._items = items ?? []), "uaiChatsItems");
            this.observe(
                this.#context?.filter,
                (filter) => (this._filter = (filter ?? {}) as UaiProjectChatsFilterModel),
                "uaiChatsOrder",
            );
        });
    }

    #columns(): UmbTableColumn[] {
        return [
            { name: this.localize.term("general_name"), alias: "name", allowSorting: true },
            { name: this.localize.term("uaiCopilotWorkspace_chatsStartedBy"), alias: "startedBy" },
            {
                name: this.localize.term("uaiCopilotWorkspace_chatsLastActivity"),
                alias: "lastActivity",
                allowSorting: true,
            },
            { name: this.localize.term("content_createDate"), alias: "created", allowSorting: true },
            { name: "", alias: "entityActions", align: "right" },
        ];
    }

    #row(item: UaiProjectChatItemModel): UmbTableItem {
        const title = item.title?.trim() || this.localize.term("uaiCopilotWorkspace_untitledConversation");
        const date = (value: string) => this.localize.date(value, { dateStyle: "medium", timeStyle: "short" });
        return {
            id: item.unique,
            icon: "icon-chat",
            data: [
                {
                    columnAlias: "name",
                    value: html`<a href=${copilotWorkspaceConversationPath(item.unique)}>${title}</a>`,
                },
                { columnAlias: "startedBy", value: item.startedByName },
                { columnAlias: "lastActivity", value: date(item.lastMessageAt ?? item.dateCreated) },
                { columnAlias: "created", value: date(item.dateCreated) },
                {
                    columnAlias: "entityActions",
                    value: html`<uai-copilot-workspace-project-chat-actions
                        .item=${item}
                    ></uai-copilot-workspace-project-chat-actions>`,
                },
            ],
        };
    }

    #onOrdered(event: UmbTableOrderedEvent) {
        event.stopPropagation();
        const table = event.target as UmbTableElement;
        this.#context?.setFilter({
            orderBy: table.orderingColumn,
            orderDirection: table.orderingDesc ? "desc" : "asc",
        });
    }

    override render() {
        const orderBy = this._filter.orderBy ?? "lastActivity";
        const direction = this._filter.orderDirection ?? (orderBy === "name" ? "asc" : "desc");
        return html`<umb-table
            .config=${this.#config}
            .columns=${this.#columns()}
            .items=${this._items.map((item) => this.#row(item))}
            .orderingColumn=${orderBy}
            .orderingDesc=${direction === "desc"}
            @ordered=${this.#onOrdered}
        ></umb-table>`;
    }

    static override styles = [
        css`
            :host {
                display: block;
            }
        `,
    ];
}

export { UaiProjectChatsTableCollectionViewElement as element };

declare global {
    interface HTMLElementTagNameMap {
        "uai-copilot-workspace-project-chats-table": UaiProjectChatsTableCollectionViewElement;
    }
}
