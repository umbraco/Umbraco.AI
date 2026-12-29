import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { tryExecute } from "@umbraco-cms/backoffice/resources";
import { ConversationsService } from "../../api/sdk.gen.js";
import { copilotWorkspaceClientReady } from "../../app.js";
import type {
    CreateConversationRequestModel,
    ShareConversationRequestModel,
    UaiConversationCollectionFilter,
    UpdateConversationRequestModel,
} from "../types.js";
import type { ConversationAttachmentsRequestModel } from "../../api/types.gen.js";

/**
 * Server data source for conversation CRUD, wrapping the generated
 * `ConversationsService`. Each call awaits {@link copilotWorkspaceClientReady}
 * so the client already carries auth, and routes through `tryExecute` for
 * consistent error normalization + server-notification surfacing.
 */
export class UaiConversationServerDataSource {
    #host: UmbControllerHost;

    constructor(host: UmbControllerHost) {
        this.#host = host;
    }

    async getCollection(filter: UaiConversationCollectionFilter) {
        await copilotWorkspaceClientReady;
        return tryExecute(
            this.#host,
            ConversationsService.getAll({
                query: {
                    projectId: filter.projectId,
                    search: filter.search,
                    includeArchived: filter.includeArchived,
                    filter: filter.filter,
                    startedByMe: filter.startedByMe,
                    orderBy: filter.orderBy,
                    orderDirection: filter.orderDirection,
                    skip: filter.skip ?? 0,
                    take: filter.take ?? 200,
                },
            }),
        );
    }

    async create(request: CreateConversationRequestModel, options?: { disableNotifications?: boolean }) {
        await copilotWorkspaceClientReady;
        return tryExecute(this.#host, ConversationsService.create({ body: request }), options);
    }

    async update(id: string, request: UpdateConversationRequestModel, options?: { disableNotifications?: boolean }) {
        await copilotWorkspaceClientReady;
        return tryExecute(this.#host, ConversationsService.update({ path: { id }, body: request }), options);
    }

    /** Contexts and resources only; open to collaborators, unlike {@link update}. */
    async updateAttachments(
        id: string,
        request: ConversationAttachmentsRequestModel,
        options?: { disableNotifications?: boolean },
    ) {
        await copilotWorkspaceClientReady;
        return tryExecute(this.#host, ConversationsService.updateAttachments({ path: { id }, body: request }), options);
    }

    async getById(id: string, options?: { disableNotifications?: boolean }) {
        await copilotWorkspaceClientReady;
        return tryExecute(this.#host, ConversationsService.getById({ path: { id } }), options);
    }

    /** The user's own pin, which anyone who can read the chat may set. */
    async setPinned(id: string, isPinned: boolean) {
        await copilotWorkspaceClientReady;
        const options = { path: { id } };
        return tryExecute(
            this.#host,
            isPinned ? ConversationsService.pin(options) : ConversationsService.unpin(options),
        );
    }

    /**
     * Archives or restores. For everyone is the owner's alone; restoring it also ends the owner's own archive.
     */
    async setArchived(id: string, isArchived: boolean, forEveryone: boolean) {
        await copilotWorkspaceClientReady;
        const options = { path: { id } };
        const forAll = isArchived ? ConversationsService.archiveForEveryone : ConversationsService.restoreForEveryone;
        const forMe = isArchived ? ConversationsService.archiveForMe : ConversationsService.restoreForMe;
        return tryExecute(this.#host, forEveryone ? forAll(options) : forMe(options));
    }

    async delete(id: string) {
        await copilotWorkspaceClientReady;
        return tryExecute(this.#host, ConversationsService.delete({ path: { id } }));
    }

    async truncateAfterLastUserMessage(id: string) {
        await copilotWorkspaceClientReady;
        return tryExecute(this.#host, ConversationsService.truncateAfterLastUserMessage({ path: { id } }));
    }

    async getMessages(id: string, skip = 0, take = 500) {
        await copilotWorkspaceClientReady;
        return tryExecute(this.#host, ConversationsService.getMessages({ path: { id }, query: { skip, take } }));
    }

    async share(id: string, request: ShareConversationRequestModel) {
        await copilotWorkspaceClientReady;
        return tryExecute(this.#host, ConversationsService.share({ path: { id }, body: request }));
    }

    async getShares(id: string) {
        await copilotWorkspaceClientReady;
        return tryExecute(this.#host, ConversationsService.getShares({ path: { id } }));
    }

    async revokeShare(id: string, userKey: string) {
        await copilotWorkspaceClientReady;
        return tryExecute(this.#host, ConversationsService.revoke({ path: { id, userKey } }));
    }

    async stopSharing(id: string) {
        await copilotWorkspaceClientReady;
        return tryExecute(this.#host, ConversationsService.stopSharing({ path: { id } }));
    }

    async leave(id: string) {
        await copilotWorkspaceClientReady;
        // The caller says what failed.
        return tryExecute(this.#host, ConversationsService.leave({ path: { id } }), { disableNotifications: true });
    }

    async transferOwner(id: string, userKey: string, leave = false) {
        await copilotWorkspaceClientReady;
        // The server's refusal names ids, so the caller words it instead.
        return tryExecute(this.#host, ConversationsService.transferOwner({ path: { id }, body: { userKey, leave } }), {
            disableNotifications: true,
        });
    }

    async getSharedWithMe(skip = 0, take = 200, search?: string) {
        await copilotWorkspaceClientReady;
        // The server leaves archived chats out by default, and the sidebar lists them under Archived.
        return tryExecute(
            this.#host,
            ConversationsService.getSharedWithMe({ query: { skip, take, search, includeArchived: true } }),
        );
    }

    async getSharedView(id: string, options?: { disableNotifications?: boolean }) {
        await copilotWorkspaceClientReady;
        return tryExecute(this.#host, ConversationsService.getSharedView({ path: { id } }), options);
    }
}
