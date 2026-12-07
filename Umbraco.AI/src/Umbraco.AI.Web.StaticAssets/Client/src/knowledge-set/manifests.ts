import { knowledgeSetCollectionManifests } from "./collection/manifests.js";
import { knowledgeSetComponentManifests } from "./components/manifests.js";
import { knowledgeSetConditionManifests } from "./conditions/manifests.js";
import { knowledgeSetMenuManifests } from "./menu/manifests.js";
import { knowledgeSetRepositoryManifests } from "./repository/manifests.js";
import { knowledgeSetWorkspaceManifests } from "./workspace/manifests.js";
import { UAI_KNOWLEDGE_SETS_INSTALLED_CONDITION_ALIAS } from "./constants.js";
import { UAI_AREA_GATED_MANIFEST_TYPES, withAreaPermission } from "../permissions/area-conditions.js";
import { UAI_PERMISSION_VERB_MANAGE_KNOWLEDGE_SETS } from "../permissions/constants.js";

/**
 * Adds the "a knowledge set is installed" condition to every gated-type manifest, so the area stays
 * hidden on sites where no package ships a set.
 */
function whenKnowledgeSetsInstalled<T extends { type: string }>(manifests: ReadonlyArray<T>): Array<T> {
    return manifests.map((manifest) => {
        if (!UAI_AREA_GATED_MANIFEST_TYPES.has(manifest.type)) return manifest;
        const existing = (manifest as { conditions?: Array<unknown> }).conditions ?? [];
        return { ...manifest, conditions: [...existing, { alias: UAI_KNOWLEDGE_SETS_INSTALLED_CONDITION_ALIAS }] };
    });
}

/**
 * Manifests for the Knowledge Set feature.
 *
 * Read-only, unlike Context: a listing (collection + table view), a read-only per-set audit workspace
 * (Details + Info views), the read-only item content modal, and a menu item. No create/edit/delete
 * entity actions or bulk actions. The area only shows when at least one knowledge set is installed.
 */
export const knowledgeSetManifests: Array<UmbExtensionManifest> = [
    ...whenKnowledgeSetsInstalled(
        withAreaPermission(UAI_PERMISSION_VERB_MANAGE_KNOWLEDGE_SETS, [
            ...knowledgeSetCollectionManifests,
            ...knowledgeSetMenuManifests,
            ...knowledgeSetWorkspaceManifests,
        ]),
    ),
    ...knowledgeSetComponentManifests,
    ...knowledgeSetConditionManifests,
    ...knowledgeSetRepositoryManifests,
];
