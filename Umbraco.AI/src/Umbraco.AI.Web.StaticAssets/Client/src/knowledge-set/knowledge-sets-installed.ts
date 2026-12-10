import { KnowledgeSetsService } from "../api/sdk.gen.js";
import { coreClientReady } from "../client-ready.js";
import { UaiKnowledgeSetTypeMapper } from "./type-mapper.js";
import type { UaiKnowledgeSetItemModel } from "./types.js";

let installed: Promise<UaiKnowledgeSetItemModel[]> | undefined;

/**
 * Resolves to the installed knowledge sets. Sets are discovered from code at startup, so the list
 * can't change while the backoffice is open: it is fetched once and shared by every caller. A failed
 * fetch rejects and isn't cached, so the next call asks again.
 */
export function uaiGetInstalledKnowledgeSets(): Promise<UaiKnowledgeSetItemModel[]> {
    installed ??= coreClientReady
        .then(() => KnowledgeSetsService.getAllKnowledgeSets())
        .then(({ data, error }) => {
            if (error || !data) throw error ?? new Error("No knowledge sets returned.");
            return data.map(UaiKnowledgeSetTypeMapper.toItemModel);
        })
        .catch((error: unknown) => {
            installed = undefined;
            throw error;
        });
    return installed;
}

/**
 * Resolves to whether any knowledge set is installed; false when the list can't be loaded.
 */
export async function uaiHasInstalledKnowledgeSets(): Promise<boolean> {
    try {
        return (await uaiGetInstalledKnowledgeSets()).length > 0;
    } catch {
        return false;
    }
}
