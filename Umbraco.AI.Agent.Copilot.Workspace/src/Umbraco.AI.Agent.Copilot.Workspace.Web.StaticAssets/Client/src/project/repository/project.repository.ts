import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbRepositoryBase } from "@umbraco-cms/backoffice/repository";
import { UaiEntityActionEvent, dispatchActionEvent } from "@umbraco-ai/core";
import { UaiProjectServerDataSource } from "./project.server.data-source.js";
import { UAI_PROJECT_ENTITY_TYPE } from "../../constants.js";
import type {
    ProjectAttachmentsRequestModel,
    ProjectRequestModel,
    ShareProjectRequestModel,
} from "../../api/types.gen.js";

/**
 * Stateless repository for project CRUD (mirrors {@link UaiConversationRepository}). Mutations dispatch
 * a `UaiEntityActionEvent` on the shared action-event bus so reactive observers — notably the sidebar
 * context — refresh without a manual reload. The reactive project list itself is owned by the sidebar
 * context (the only consumer that needs it), not by this repository, so consumers can freely `new` it.
 */
export class UaiProjectRepository extends UmbRepositoryBase {
    #source: UaiProjectServerDataSource;

    constructor(host: UmbControllerHost) {
        super(host);
        this.#source = new UaiProjectServerDataSource(host);
    }

    async requestCollection() {
        return this.#source.getCollection();
    }

    async requestById(id: string, options?: { disableNotifications?: boolean }) {
        return this.#source.getById(id, options);
    }

    getShares(id: string) {
        return this.#source.getShares(id);
    }

    requestSharedWithMe(skip?: number, take?: number) {
        return this.#source.getSharedWithMe(skip, take);
    }

    async share(id: string, recipientUserKey: string, scopeMode: ShareProjectRequestModel["scopeMode"]) {
        return this.#announce(id, await this.#source.share(id, { recipientUserKeys: [recipientUserKey], scopeMode }));
    }

    async revokeShare(id: string, userKey: string) {
        return this.#announce(id, await this.#source.revokeShare(id, userKey));
    }

    async stopSharing(id: string) {
        return this.#announce(id, await this.#source.stopSharing(id));
    }

    /** Hands the project over while staying on it. Leaving as well goes through {@link transferOwner}. */
    async makeOwner(id: string, userKey: string) {
        return this.#announce(id, await this.#source.transferOwner(id, userKey, false));
    }

    // Who a project is shared with decides its menus, its sign in the sidebar and what the editor allows.
    async #announce<T extends { error?: unknown }>(id: string, result: T): Promise<T> {
        if (!result.error) {
            await dispatchActionEvent(this, UaiEntityActionEvent.updated(id, UAI_PROJECT_ENTITY_TYPE));
        }
        return result;
    }

    leave(id: string) {
        return this.#source.leave(id);
    }

    transferOwner(id: string, userKey: string, leave: boolean) {
        return this.#source.transferOwner(id, userKey, leave);
    }

    async create(request: ProjectRequestModel, options?: { disableNotifications?: boolean }) {
        const result = await this.#source.create(request, options);
        if (!result.error && result.data?.id) {
            dispatchActionEvent(this, UaiEntityActionEvent.created(result.data.id, UAI_PROJECT_ENTITY_TYPE));
        }
        return result;
    }

    async updateAttachments(
        id: string,
        request: ProjectAttachmentsRequestModel,
        options?: { disableNotifications?: boolean },
    ) {
        const result = await this.#source.updateAttachments(id, request, options);
        if (!result.error) {
            dispatchActionEvent(this, UaiEntityActionEvent.updated(id, UAI_PROJECT_ENTITY_TYPE));
        }
        return result;
    }

    async update(id: string, request: ProjectRequestModel, options?: { disableNotifications?: boolean }) {
        const result = await this.#source.update(id, request, options);
        if (!result.error) {
            dispatchActionEvent(this, UaiEntityActionEvent.updated(id, UAI_PROJECT_ENTITY_TYPE));
        }
        return result;
    }

    async delete(id: string) {
        const result = await this.#source.delete(id);
        if (!result.error) {
            dispatchActionEvent(this, UaiEntityActionEvent.deleted(id, UAI_PROJECT_ENTITY_TYPE));
        }
        return result;
    }
}
