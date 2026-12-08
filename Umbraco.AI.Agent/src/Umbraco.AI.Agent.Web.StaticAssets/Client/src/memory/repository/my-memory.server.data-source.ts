import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { tryExecute } from "@umbraco-cms/backoffice/resources";
import { MemoriesService } from "../../api/index.js";
import type { UaiMyMemoryModel } from "../types.js";
import { toMemoryModel } from "./memory.server.data-source.js";

/** Talks to the signed-in user's own memory endpoints. The only place that touches the generated client for them. */
export class UaiMyMemoryServerDataSource {
    #host: UmbControllerHost;

    constructor(host: UmbControllerHost) {
        this.#host = host;
    }

    async get(): Promise<{ data?: UaiMyMemoryModel; error?: unknown }> {
        const { data, error } = await tryExecute(this.#host, MemoriesService.getMineMemories(), {
            disableNotifications: true,
        });
        if (error || !data) return { error };
        return {
            data: {
                aboutYou: data.aboutYou.map(toMemoryModel),
                agents: data.agents.map((agent) => ({
                    agentId: agent.agentId,
                    agentName: agent.agentName,
                    memoryOff: agent.memoryOff,
                    memories: agent.memories.map(toMemoryModel),
                })),
                aboutYouEnabled: data.aboutYouEnabled,
                siteMemoryEnabled: data.siteMemoryEnabled,
                personalMemoryPolicy: data.personalMemoryPolicy,
            },
        };
    }

    async setAboutYouEnabled(aboutYouEnabled: boolean) {
        const { error } = await tryExecute(
            this.#host,
            MemoriesService.updateMinePreferences({ body: { aboutYouEnabled } }),
            { disableNotifications: true },
        );
        return { error };
    }
}
