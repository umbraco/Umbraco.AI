import { UmbDefaultCollectionContext } from "@umbraco-cms/backoffice/collection";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UMB_ACTION_EVENT_CONTEXT } from "@umbraco-cms/backoffice/action";
import { UaiEntityActionEvent } from "@umbraco-ai/core";
import { UAI_COPILOT_WORKSPACE_HUB_CONTEXT } from "../../hub/copilot-workspace-hub.context.js";
import { uaiSameKey, type UaiHubEvent } from "../../hub/hub.types.js";
import { UAI_STEADY_RESERVE, uaiSteadyOrder } from "../../conversation/steady-order.js";
import { UAI_CONVERSATION_ENTITY_TYPE } from "../../constants.js";
import { UAI_PROJECT_CHATS_TABLE_VIEW_ALIAS } from "./constants.js";
import type { UaiProjectChatItemModel, UaiProjectChatsFilterModel } from "./types.js";

/** What, when the user changes it, starts the list over at its first page. */
const RESTARTS: Array<keyof UaiProjectChatsFilterModel> = [
    "projectId",
    "filter",
    "startedByMe",
    "orderBy",
    "orderDirection",
];

/**
 * The core collection for a project's chats, which also follows what others change. It reads the page it is
 * on again, and keeps rows in their places while someone is using the list.
 */
export class UaiProjectChatsCollectionContext extends UmbDefaultCollectionContext<
    UaiProjectChatItemModel,
    UaiProjectChatsFilterModel
> {
    #latest: UaiProjectChatItemModel[] = [];
    /** Set when the next answer replaces the rows outright, as the user asked for a different list. */
    #restarted = true;
    #isHeld: () => boolean = () => false;
    /** The newest read wins. */
    #read = 0;
    #hubConnected?: boolean;
    #actions?: EventTarget;

    constructor(host: UmbControllerHost) {
        super(host, UAI_PROJECT_CHATS_TABLE_VIEW_ALIAS);

        this.consumeContext(UAI_COPILOT_WORKSPACE_HUB_CONTEXT, (hub) => {
            this.observe(hub?.connection.events$, (event) => this.#onHubEvent(event), "uaiChatsHubEvents");
            this.observe(
                hub?.connection.connected$,
                (connected) => {
                    // Changes made while the hub was away never arrived.
                    const reconnected = this.#hubConnected === false && connected === true;
                    this.#hubConnected = connected;
                    if (reconnected) this.loadCollection();
                },
                "uaiChatsHubConnected",
            );
        });
        this.consumeContext(UMB_ACTION_EVENT_CONTEXT, (actions) => {
            this.#listen("removeEventListener");
            this.#actions = actions;
            this.#listen("addEventListener");
        });
    }

    /** While `isHeld` says true, rows keep their places. */
    holdWhile(isHeld: () => boolean): void {
        this.#isHeld = isHeld;
    }

    /** Puts the rows in their latest order, unless the list is still in use. */
    applyOrder(): void {
        if (this.#isHeld()) return;
        this._items.setValue(this.#latest);
    }

    override setFilter(filter: Partial<UaiProjectChatsFilterModel>): void {
        const current = this._filter.getValue() as UaiProjectChatsFilterModel;
        const restarts = RESTARTS.some((key) => key in filter && filter[key] !== current[key]);
        if (restarts || (filter.skip !== undefined && filter.skip !== current.skip)) this.#restarted = true;
        // An answer still on its way is for the list the user just left.
        if (this.#restarted) this.#read++;
        super.setFilter(restarts ? { ...filter, skip: 0 } : filter);
        if (restarts) this.pagination.setCurrentPageNumber(1);
    }

    protected override async _requestCollection(): Promise<void> {
        await this._init;
        if (!this._configured) this._configure();

        const read = ++this.#read;
        this._loading.setValue(true);
        const filter = this._filter.getValue() as UaiProjectChatsFilterModel;
        const { skip = 0, take = 0 } = filter;
        // Reading the same page again also reads what is around it, to know which rows have only moved off it.
        const around = !this.#restarted;
        const { data } = await this._repository!.requestCollection(
            around ? { ...filter, skip: 0, take: skip + take + UAI_STEADY_RESERVE } : filter,
        );
        if (read !== this.#read) return;

        // A failed read says nothing about what there is, so what is listed stays.
        if (data) {
            const items = data.items as UaiProjectChatItemModel[];
            this.#latest = around ? items.slice(skip, skip + take) : items;
            const hold = around && this.#isHeld();
            this.#restarted = false;
            this._items.setValue(
                hold ? uaiSteadyOrder(this._items.getValue(), this.#latest, (c) => c.unique, items) : this.#latest,
            );
            this._totalItems.setValue(data.total);
            this.pagination.setTotalItems(data.total);
        }
        this._loading.setValue(false);
    }

    #onHubEvent(event?: UaiHubEvent): void {
        if (!event) return;
        const projectId = (this._filter.getValue() as UaiProjectChatsFilterModel).projectId;
        const affects =
            event.type === "accessRemoved" ||
            // A chat can move into the project, so it need not be listed yet.
            (event.type === "conversationChanged" && event.change !== "attachments") ||
            (event.type === "projectChanged" &&
                event.change !== "attachments" &&
                event.change !== "title" &&
                uaiSameKey(event.projectId, projectId));
        if (affects) this.loadCollection();
    }

    #listen(method: "addEventListener" | "removeEventListener"): void {
        for (const type of [UaiEntityActionEvent.CREATED, UaiEntityActionEvent.UPDATED, UaiEntityActionEvent.DELETED]) {
            this.#actions?.[method](type, this.#onEntityEvent as EventListener);
        }
    }

    #onEntityEvent = (event: UaiEntityActionEvent) => {
        if (event.getEntityType() === UAI_CONVERSATION_ENTITY_TYPE) this.loadCollection();
    };

    override destroy(): void {
        this.#listen("removeEventListener");
        super.destroy();
    }
}

export { UaiProjectChatsCollectionContext as api };
