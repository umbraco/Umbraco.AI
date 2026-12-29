import type { UmbExtensionManifestKind } from "@umbraco-cms/backoffice/extension-registry";
import { manifests as langManifests } from "./lang/manifests.js";
import { sectionManifests } from "./section/manifests.js";
import { sidebarManifests } from "./sidebar/manifests.js";
import { projectManifests } from "./project/manifests.js";
import { conversationManifests } from "./conversation/manifests.js";
import { hubManifests } from "./hub/manifests.js";
import { shareManifests } from "./share/manifests.js";
import { leaveManifests } from "./share/leave/manifests.js";

// Aggregate all manifests into the bundle loaded by umbraco-package.json.
export const manifests: Array<UmbExtensionManifest | UmbExtensionManifestKind> = [
    ...langManifests,
    ...sectionManifests,
    ...sidebarManifests,
    ...projectManifests,
    ...conversationManifests,
    ...hubManifests,
    ...shareManifests,
    ...leaveManifests,
];
