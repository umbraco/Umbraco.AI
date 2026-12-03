import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { tryExecute } from "@umbraco-cms/backoffice/resources";
import { MemoriesService } from "../../api/index.js";
import type { MemoryResponseModel } from "../../api/types.gen.js";
import type { UaiMemoryModel, UaiMemoryMoveTargetModel, UaiMemoryUpdateModel } from "../types.js";

export function toMemoryModel(response: MemoryResponseModel): UaiMemoryModel {
    return {
        id: response.id,
        text: response.text,
        spaceType: response.spaceType,
        spaceKey: response.spaceKey,
        agentId: response.agentId ?? null,
        kind: response.kind,
        status: response.status,
        expiresAt: response.expiresAt ?? null,
        holdReason: response.holdReason ?? null,
        savedBy: response.createdBy ?? null,
        dateCreated: response.dateCreated,
        dateModified: response.dateModified,
        canEdit: response.canEdit,
    };
}

/** Talks to the memory endpoints. The only place that touches the generated client. */
export class UaiMemoryServerDataSource {
    #host: UmbControllerHost;

    constructor(host: UmbControllerHost) {
        this.#host = host;
    }

    /** The active and held memories of one space. A 404 (not there, or not the user's to see) comes back as `error`. */
    async getBySpace(spaceType: string, spaceKey: string) {
        const { data, error } = await tryExecute(
            this.#host,
            MemoriesService.getMemoriesBySpace({ query: { spaceType, spaceKey } }),
            { disableNotifications: true },
        );
        if (error || !data) return { error };
        return { data: data.map(toMemoryModel) };
    }

    /** No notification on failure: the edit dialog shows the server's reason under the field. */
    async update(id: string, model: UaiMemoryUpdateModel) {
        const { data, error } = await tryExecute(
            this.#host,
            MemoriesService.updateMemory({ path: { id }, body: model }),
            { disableNotifications: true },
        );
        if (error || !data) return { error };
        return { data: toMemoryModel(data) };
    }

    /** `options.silent` suppresses the error notification, for a caller that shows the failure in place. */
    async delete(id: string, options?: { silent?: boolean }) {
        const { error } = await tryExecute(this.#host, MemoriesService.deleteMemory({ path: { id } }), {
            disableNotifications: options?.silent ?? false,
        });
        return { error };
    }

    /** One memory in whatever state it is in, for a chat note. A 404 comes back as `error` (see `isMemoryNotFound`). */
    async getById(id: string) {
        const { data, error } = await tryExecute(this.#host, MemoriesService.getMemoryById({ path: { id } }), {
            disableNotifications: true,
        });
        if (error || !data) return { error };
        return { data: toMemoryModel(data) };
    }

    async move(id: string, target: UaiMemoryMoveTargetModel) {
        const { data, error } = await tryExecute(
            this.#host,
            MemoriesService.moveMemory({ path: { id }, body: target }),
            { disableNotifications: true },
        );
        if (error || !data) return { error };
        return { data: toMemoryModel(data) };
    }

    async keep(id: string) {
        const { data, error } = await tryExecute(this.#host, MemoriesService.keepMemory({ path: { id } }), {
            disableNotifications: true,
        });
        if (error || !data) return { error };
        return { data: toMemoryModel(data) };
    }

    async restore(id: string) {
        const { data, error } = await tryExecute(this.#host, MemoriesService.restoreMemory({ path: { id } }), {
            disableNotifications: true,
        });
        if (error || !data) return { error };
        return { data: toMemoryModel(data) };
    }
}
