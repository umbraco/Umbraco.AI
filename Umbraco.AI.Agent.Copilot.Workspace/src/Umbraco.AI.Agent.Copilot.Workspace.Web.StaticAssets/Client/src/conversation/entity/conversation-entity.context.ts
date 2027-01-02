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
    isPinned?: boolean;
    isArchived?: boolean;
    isArchivedForEveryone?: boolean;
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
    /** The user's own pin and archive, which a shared row has too. */
    #flags = new UmbObjectState({ isPinned: false, isArchived: false, canRestore: false });
    readonly isPinned = this.#flags.asObservablePart((f) => f.isPinned);
    readonly isArchived = this.#flags.asObservablePart((f) => f.isArchived);
    /** Archived, and the user may undo it: only the owner can undo an archive for everyone. */
    readonly canRestore = this.#flags.asObservablePart((f) => f.canRestore);

    constructor(host: UmbControllerHost) {
        super(host, UAI_CONVERSATION_ENTITY_CONTEXT);
    }

    setModel(model: ConversationResponseModel | undefined) {
        this.#model.setValue(model);
        this.#setFlags(model, model?.access === "Owner");
    }

    getModel(): ConversationResponseModel | undefined {
        return this.#model.getValue();
    }

    setSharedRow(row: UaiSharedRow | undefined) {
        this.#sharedRow.setValue(row);
        this.#setFlags(row, false);
    }

    getSharedRow(): UaiSharedRow | undefined {
        return this.#sharedRow.getValue();
    }

    #setFlags(chat: Omit<Partial<UaiSharedRow>, "id" | "title" | "ownerName"> | undefined, isOwner: boolean) {
        const isArchived = chat?.isArchived ?? false;
        this.#flags.setValue({
            isPinned: chat?.isPinned ?? false,
            isArchived,
            canRestore: isArchived && (isOwner || !chat?.isArchivedForEveryone),
        });
    }
}

export const UAI_CONVERSATION_ENTITY_CONTEXT = new UmbContextToken<UaiConversationEntityContext>(
    "UaiConversationEntityContext",
);
