import { projectWorkspaceManifests } from "./workspace/manifests.js";
import { projectEntityActionManifests } from "./entity-actions/manifests.js";
import { projectChatsCollectionManifests } from "./collection/manifests.js";

/** All project-feature extensions (workspace views/actions, entity actions and the Chats list), aggregated. */
export const projectManifests: UmbExtensionManifest[] = [
    ...projectWorkspaceManifests,
    ...projectEntityActionManifests,
    ...projectChatsCollectionManifests,
];
