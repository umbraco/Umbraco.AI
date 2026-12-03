import { KnowledgeSetsService } from "../api/sdk.gen.js";
import { coreClientReady } from "../client-ready.js";

let installed: Promise<boolean> | undefined;

/**
 * Resolves to whether any knowledge set is installed. Sets are discovered from code at startup, so the
 * answer can't change while the backoffice is open and is fetched once, then shared. A failed fetch
 * resolves to false and isn't cached, so the next call asks again.
 */
export function uaiHasInstalledKnowledgeSets(): Promise<boolean> {
    installed ??= coreClientReady
        .then(() => KnowledgeSetsService.getAllKnowledgeSets())
        .then(({ data, error }) => {
            if (error || !data) throw error ?? new Error("No knowledge sets returned.");
            return data.length > 0;
        })
        .catch(() => {
            installed = undefined;
            return false;
        });
    return installed;
}
