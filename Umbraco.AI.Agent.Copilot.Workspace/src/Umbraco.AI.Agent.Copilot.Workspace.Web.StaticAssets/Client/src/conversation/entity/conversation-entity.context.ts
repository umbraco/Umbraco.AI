import { UmbContextBase } from "@umbraco-cms/backoffice/class-api";
import { UmbContextToken } from "@umbraco-cms/backoffice/context-api";
import { UmbObjectState } from "@umbraco-cms/backoffice/observable-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import type { ConversationResponseModel } from "../types.js";

/** A "shared with me" row: it has no conversation model, only what the list says. */
export interface UaiSharedRow {
    id: string;
    title: string;
    ownerName: string;
}

/**
 * Per-node context carrying a conversation's current model. Provided by each conversation tree item
 * so the standard entity-action system can resolve the item, and so the pin/archive state conditions
 * can gate their action pairs (Pin↔Unpin, Archive↔Unarchive) from the live state — mirroring the CMS
 * `UmbIsTrashedEntityContext` pattern used for trash/restore.
 */
export class UaiConversationEntityContext extends UmbContextBase {
    #model = new UmbObjectState<ConversationResponseModel | undefined>(undefined);

    #sharedRow = new UmbObjectState<UaiSharedRow | undefined>(undefined);

    readonly model = this.#model.asObservable();
    readonly sharedRow = this.#sharedRow.asObservable();
    /** The starter, or the project's owner standing in. A shared row is neither. */
    readonly isOwner = this.#model.asObservablePart((c) => c?.access === "Owner");
    /** Standing in for the starter doesn't include moving the chat. */
    readonly canMove = this.#model.asObservablePart((c) => c?.access === "Owner" && !c.isStandingIn);
    readonly isPinned = this.#model.asObservablePart((c) => c?.isPinned ?? false);
    readonly isArchived = this.#model.asObservablePart((c) => c?.isArchived ?? false);

    constructor(host: UmbControllerHost) {
        super(host, UAI_CONVERSATION_ENTITY_CONTEXT);
    }

    setModel(model: ConversationResponseModel | undefined) {
        this.#model.setValue(model);
    }

    getModel(): ConversationResponseModel | undefined {
        return this.#model.getValue();
    }

    setSharedRow(row: UaiSharedRow | undefined) {
        this.#sharedRow.setValue(row);
    }

    getSharedRow(): UaiSharedRow | undefined {
        return this.#sharedRow.getValue();
    }
}

export const UAI_CONVERSATION_ENTITY_CONTEXT = new UmbContextToken<UaiConversationEntityContext>(
    "UaiConversationEntityContext",
);
