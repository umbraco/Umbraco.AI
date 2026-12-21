import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { tryExecute } from "@umbraco-cms/backoffice/resources";
import { UserDataService } from "../../api/sdk.gen.js";

/**
 * Repository for a user's AI data. Returns `{ error }` instead of throwing, so the caller decides
 * how to tell the editor.
 */
export class UaiUserDataRepository {
    #host: UmbControllerHost;

    constructor(host: UmbControllerHost) {
        this.#host = host;
    }

    /** Erases everything every installed package keeps for the user. Safe to repeat. */
    async erase(userKey: string): Promise<{ error?: unknown }> {
        const { error } = await tryExecute(this.#host, UserDataService.eraseUserAiData({ path: { userKey } }), {
            disableNotifications: true,
        });
        return { error };
    }
}
