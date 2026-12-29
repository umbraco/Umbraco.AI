import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { tryExecute } from "@umbraco-cms/backoffice/resources";
import { ProjectsService } from "../../api/sdk.gen.js";
import { copilotWorkspaceClientReady } from "../../app.js";
import type {
    ProjectAttachmentsRequestModel,
    ProjectRequestModel,
    ShareProjectRequestModel,
} from "../../api/types.gen.js";

/**
 * Server data source for projects, wrapping the generated `ProjectsService`. Each call awaits
 * {@link copilotWorkspaceClientReady} so the client carries auth, and routes through `tryExecute`.
 */
export class UaiProjectServerDataSource {
    #host: UmbControllerHost;

    constructor(host: UmbControllerHost) {
        this.#host = host;
    }

    async getCollection() {
        await copilotWorkspaceClientReady;
        return tryExecute(this.#host, ProjectsService.getAll());
    }

    async getById(id: string, options?: { disableNotifications?: boolean }) {
        await copilotWorkspaceClientReady;
        return tryExecute(this.#host, ProjectsService.getById({ path: { id } }), options);
    }

    async getShares(id: string) {
        await copilotWorkspaceClientReady;
        return tryExecute(this.#host, ProjectsService.getShares({ path: { id } }));
    }

    async share(id: string, request: ShareProjectRequestModel) {
        await copilotWorkspaceClientReady;
        return tryExecute(this.#host, ProjectsService.share({ path: { id }, body: request }));
    }

    async revokeShare(id: string, userKey: string) {
        await copilotWorkspaceClientReady;
        return tryExecute(this.#host, ProjectsService.revoke({ path: { id, userKey } }));
    }

    async stopSharing(id: string) {
        await copilotWorkspaceClientReady;
        return tryExecute(this.#host, ProjectsService.stopSharing({ path: { id } }));
    }

    async getSharedWithMe(skip?: number, take?: number) {
        await copilotWorkspaceClientReady;
        return tryExecute(this.#host, ProjectsService.getSharedWithMe({ query: { skip, take } }));
    }

    async leave(id: string) {
        await copilotWorkspaceClientReady;
        // The caller says what failed.
        return tryExecute(this.#host, ProjectsService.leave({ path: { id } }), { disableNotifications: true });
    }

    async transferOwner(id: string, userKey: string, leave: boolean) {
        await copilotWorkspaceClientReady;
        // The server's refusal names ids, so the caller words it instead.
        return tryExecute(this.#host, ProjectsService.transferOwner({ path: { id }, body: { userKey, leave } }), {
            disableNotifications: true,
        });
    }

    async create(request: ProjectRequestModel, options?: { disableNotifications?: boolean }) {
        await copilotWorkspaceClientReady;
        return tryExecute(this.#host, ProjectsService.create({ body: request }), options);
    }

    async update(id: string, request: ProjectRequestModel, options?: { disableNotifications?: boolean }) {
        await copilotWorkspaceClientReady;
        return tryExecute(this.#host, ProjectsService.update({ path: { id }, body: request }), options);
    }

    /** Contexts and resources only; open to collaborators, unlike {@link update}. */
    async updateAttachments(
        id: string,
        request: ProjectAttachmentsRequestModel,
        options?: { disableNotifications?: boolean },
    ) {
        await copilotWorkspaceClientReady;
        return tryExecute(this.#host, ProjectsService.updateAttachments({ path: { id }, body: request }), options);
    }

    async delete(id: string) {
        await copilotWorkspaceClientReady;
        return tryExecute(this.#host, ProjectsService.delete({ path: { id } }));
    }
}
