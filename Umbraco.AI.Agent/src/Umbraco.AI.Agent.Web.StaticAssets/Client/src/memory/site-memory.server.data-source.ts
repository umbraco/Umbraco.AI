import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { tryExecute } from "@umbraco-cms/backoffice/resources";
import { MemoriesService } from "../api/index.js";

/**
 * Reads the site's Agent Memory switch. It comes from the signed-in user's own memory endpoint, the
 * one Management API call open to every backoffice user that carries the site state.
 */
export class UaiSiteMemoryServerDataSource {
    #host: UmbControllerHost;

    constructor(host: UmbControllerHost) {
        this.#host = host;
    }

    /** Whether the site-wide memory switch is on. */
    async getSiteMemoryEnabled(): Promise<{ data?: boolean; error?: unknown }> {
        const { data, error } = await tryExecute(this.#host, MemoriesService.getMineMemories(), {
            disableNotifications: true,
        });
        if (error || !data) return { error };
        return { data: data.siteMemoryEnabled };
    }
}
