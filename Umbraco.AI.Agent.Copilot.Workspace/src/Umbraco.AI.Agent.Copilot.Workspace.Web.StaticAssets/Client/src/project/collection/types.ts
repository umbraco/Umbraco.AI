import type { UmbCollectionFilterModel } from "@umbraco-cms/backoffice/collection";
import type { ConversationResponseModel } from "../../conversation/types.js";

export interface UaiProjectChatsFilterModel extends UmbCollectionFilterModel {
    projectId?: string;
    startedByMe?: boolean;
    /** A table column: `name`, `lastActivity` or `created`. */
    orderBy?: string;
    orderDirection?: "asc" | "desc";
}

/** A row of the Chats tab. */
export type UaiProjectChatItemModel = ConversationResponseModel & { unique: string; entityType: string };
