import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbRepositoryBase } from "@umbraco-cms/backoffice/repository";
import { UaiEntityActionEvent, dispatchActionEvent } from "@umbraco-ai/core";
import { UaiConversationServerDataSource } from "./conversation.server.data-source.js";
import { UAI_CONVERSATION_ENTITY_TYPE } from "../../constants.js";
import { toConversationDetailModel, toUpdateConversationRequestModel } from "../types.js";
import type { ConversationAttachmentsRequestModel } from "../../api/types.gen.js";
import type {
    ConversationResponseModel,
    CreateConversationRequestModel,
    ShareConversationRequestModel,
    UaiConversationCollectionFilter,
    UpdateConversationRequestModel,
} from "../types.js";

/**
 * Repository for conversation collection + mutation operations used by the
 * Copilot Workspace section sidebar. The management API's update endpoint takes
 * the full conversation state, so the single-field helpers (`rename`, etc.)
 * read the chat first and rebuild the whole {@link UpdateConversationRequestModel}
 * from it to avoid clobbering unrelated fields.
 */
export class UaiConversationRepository extends UmbRepositoryBase {
    #source: UaiConversationServerDataSource;

    constructor(host: UmbControllerHost) {
        super(host);
        this.#source = new UaiConversationServerDataSource(host);
    }

    async requestCollection(filter: UaiConversationCollectionFilter = {}) {
        return this.#source.getCollection(filter);
    }

    async create(request: CreateConversationRequestModel, options?: { disableNotifications?: boolean }) {
        const result = await this.#source.create(request, options);
        if (!result.error && result.data?.id) {
            dispatchActionEvent(this, UaiEntityActionEvent.created(result.data.id, UAI_CONVERSATION_ENTITY_TYPE));
        }
        return result;
    }

    async delete(id: string) {
        const result = await this.#source.delete(id);
        if (!result.error) {
            dispatchActionEvent(this, UaiEntityActionEvent.deleted(id, UAI_CONVERSATION_ENTITY_TYPE));
        }
        return result;
    }

    async updateAttachments(
        id: string,
        request: ConversationAttachmentsRequestModel,
        options?: { disableNotifications?: boolean },
    ) {
        const result = await this.#source.updateAttachments(id, request, options);
        if (!result.error) {
            // Awaited for the same reason as in `update`.
            await dispatchActionEvent(this, UaiEntityActionEvent.updated(id, UAI_CONVERSATION_ENTITY_TYPE));
        }
        return result;
    }

    async update(id: string, request: UpdateConversationRequestModel, options?: { disableNotifications?: boolean }) {
        const result = await this.#source.update(id, request, options);
        if (!result.error) {
            // Awaited, unlike the create/delete dispatches: the workspace store releases its self-write
            // guard when this method settles, and the dispatch resolves a context first, so leaving it
            // unawaited lands the event after the guard is gone and the store refetches its own write.
            await dispatchActionEvent(this, UaiEntityActionEvent.updated(id, UAI_CONVERSATION_ENTITY_TYPE));
        }
        return result;
    }

    async requestMessages(id: string) {
        return this.#source.getMessages(id);
    }

    /**
     * Drops the stored answer to the conversation's last user message so it can be regenerated. No entity
     * action event: only the message thread changes, and the chat that asked for this already reflects it.
     */
    async truncateAfterLastUserMessage(id: string) {
        return this.#source.truncateAfterLastUserMessage(id);
    }

    async requestById(id: string, options?: { disableNotifications?: boolean }) {
        return this.#source.getById(id, options);
    }

    async setPinned(id: string, isPinned: boolean) {
        const result = await this.#source.setPinned(id, isPinned);
        if (!result.error) {
            await dispatchActionEvent(this, UaiEntityActionEvent.updated(id, UAI_CONVERSATION_ENTITY_TYPE));
        }
        return result;
    }

    async setArchived(id: string, isArchived: boolean, forEveryone: boolean) {
        const result = await this.#source.setArchived(id, isArchived, forEveryone);
        if (!result.error) {
            await dispatchActionEvent(this, UaiEntityActionEvent.updated(id, UAI_CONVERSATION_ENTITY_TYPE));
        }
        return result;
    }

    rename(conversation: ConversationResponseModel, title: string) {
        return this.#updateSaved(conversation.id, { title });
    }

    moveToProject(conversation: ConversationResponseModel, projectId: string | null) {
        return this.#updateSaved(conversation.id, { projectId });
    }

    /**
     * Changes fields on the chat as the server has it now. A list row has no resources and can be out of
     * date, so writing one back would remove resources or restore an archived chat.
     */
    async #updateSaved(id: string, patch: Partial<UpdateConversationRequestModel>) {
        const { data, error } = await this.#source.getById(id);
        if (!data) return { error };
        return this.update(id, { ...toUpdateModel(data), ...patch });
    }

    /**
     * Shares (or re-shares) the conversation with one recipient. The wire request still carries
     * `recipientUserKeys` as an array — kept for a future bulk entry point, see SPEC.md — but this
     * method only ever sends the one recipient passed in.
     *
     * Takes the conversation id directly (not the full {@link ConversationResponseModel}) — this and
     * {@link getShares}/{@link revokeShare} never needed more than the id, and taking the id lets a
     * caller holding only a `UaiConversationDetailModel` (e.g. the context panel's "Shared with"
     * section, SC-14) call these without first fetching the full response model.
     */
    async share(id: string, recipientUserKey: string, scopeMode: ShareConversationRequestModel["scopeMode"]) {
        const result = await this.#source.share(id, {
            recipientUserKeys: [recipientUserKey],
            scopeMode,
        });
        if (!result.error) {
            // Dispatched (and awaited, same timing reason as `update`) because sharing flips the
            // owner's `hasActiveShares` badge on the sidebar's conversation list, which otherwise
            // has no way to know this conversation's share state just changed.
            await dispatchActionEvent(this, UaiEntityActionEvent.updated(id, UAI_CONVERSATION_ENTITY_TYPE));
        }
        return result;
    }

    getShares(id: string) {
        return this.#source.getShares(id);
    }

    async revokeShare(id: string, userKey: string) {
        const result = await this.#source.revokeShare(id, userKey);
        if (!result.error) {
            // Dispatched (and awaited, same timing reason as `update`) because revoking the last share
            // flips the owner's `hasActiveShares` badge back off, which otherwise has no way to know
            // this conversation's share state just changed.
            await dispatchActionEvent(this, UaiEntityActionEvent.updated(id, UAI_CONVERSATION_ENTITY_TYPE));
        }
        return result;
    }

    async stopSharing(id: string) {
        const result = await this.#source.stopSharing(id);
        if (!result.error) {
            await dispatchActionEvent(this, UaiEntityActionEvent.updated(id, UAI_CONVERSATION_ENTITY_TYPE));
        }
        return result;
    }

    async makeOwner(id: string, userKey: string) {
        const result = await this.#source.transferOwner(id, userKey);
        if (!result.error) {
            // The open chat and the sidebar read it again, as the acting user now only collaborates.
            await dispatchActionEvent(this, UaiEntityActionEvent.updated(id, UAI_CONVERSATION_ENTITY_TYPE));
        }
        return result;
    }

    /** No entity action event: the caller says whether the chat left their lists or only changed hands. */
    leave(id: string) {
        return this.#source.leave(id);
    }

    /** Like {@link makeOwner}, but the old owner may leave. No entity action event, for the same reason. */
    transferOwner(id: string, userKey: string, leave: boolean) {
        return this.#source.transferOwner(id, userKey, leave);
    }

    requestSharedWithMe(skip?: number, take?: number, search?: string) {
        return this.#source.getSharedWithMe(skip, take, search);
    }

    requestSharedView(id: string, options?: { disableNotifications?: boolean }) {
        return this.#source.getSharedView(id, options);
    }
}

/**
 * Projects the full mutable surface of a conversation into an update request. Agent, context and resource
 * edits don't go through here — the workspace store owns those and writes the whole detail model, so it
 * can buffer them while the conversation is still an unsaved draft.
 */
function toUpdateModel(conversation: ConversationResponseModel): UpdateConversationRequestModel {
    return toUpdateConversationRequestModel(toConversationDetailModel(conversation));
}
