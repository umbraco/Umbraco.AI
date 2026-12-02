import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { tryExecute } from "@umbraco-cms/backoffice/resources";
import { MemoriesService } from "../../api/index.js";
import type { MemoryResponseModel } from "../../api/types.gen.js";
import type { UaiMemoryModel, UaiMemoryUpdateModel } from "../types.js";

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

    async delete(id: string) {
        const { error } = await tryExecute(this.#host, MemoriesService.deleteMemory({ path: { id } }));
        return { error };
    }
}
