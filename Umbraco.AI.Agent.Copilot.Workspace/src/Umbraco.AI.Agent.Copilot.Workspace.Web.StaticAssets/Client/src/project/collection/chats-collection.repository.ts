import type { UmbCollectionRepository } from "@umbraco-cms/backoffice/collection";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbRepositoryBase } from "@umbraco-cms/backoffice/repository";
import { UaiConversationRepository } from "../../conversation/repository/conversation.repository.js";
import { UAI_CONVERSATION_ENTITY_TYPE } from "../../constants.js";
import type { UaiProjectChatItemModel, UaiProjectChatsFilterModel } from "./types.js";

const ORDER_BY = { name: "Name", created: "Created", lastActivity: "LastActivity" } as const;

/** One page of a project's chats for the collection. */
export class UaiProjectChatsCollectionRepository extends UmbRepositoryBase implements UmbCollectionRepository {
    #conversations: UaiConversationRepository;

    constructor(host: UmbControllerHost) {
        super(host);
        this.#conversations = new UaiConversationRepository(host);
    }

    async requestCollection(filter: UaiProjectChatsFilterModel) {
        // Without a project the endpoint lists every chat, so list nothing until there is one.
        if (!filter.projectId) return { data: { items: [] as UaiProjectChatItemModel[], total: 0 } };

        const orderBy = ORDER_BY[filter.orderBy as keyof typeof ORDER_BY] ?? "LastActivity";
        const direction = filter.orderDirection ?? (orderBy === "Name" ? "asc" : "desc");
        const { data, error } = await this.#conversations.requestCollection({
            projectId: filter.projectId,
            filter: filter.filter || undefined,
            startedByMe: filter.startedByMe || undefined,
            orderBy,
            orderDirection: direction === "asc" ? "Ascending" : "Descending",
            skip: filter.skip,
            take: filter.take,
        });
        if (!data) return { error };

        const items: UaiProjectChatItemModel[] = data.items.map((conversation) => ({
            ...conversation,
            unique: conversation.id,
            entityType: UAI_CONVERSATION_ENTITY_TYPE,
        }));
        return { data: { items, total: data.total } };
    }
}

export { UaiProjectChatsCollectionRepository as api };
