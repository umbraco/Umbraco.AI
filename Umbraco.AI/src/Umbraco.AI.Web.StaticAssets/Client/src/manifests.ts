/**
 * Bundle Entry Point
 *
 * This file is the entry point for Umbraco's bundle loader.
 * It ONLY exports the manifests array - nothing else.
 *
 * IMPORTANT: Umbraco's bundle loader iterates over ALL exports looking for
 * manifest-like structures (objects with a `type` property). Exporting anything
 * else (class instances, context tokens, singletons) will cause errors.
 *
 * For the public API (@umbraco-ai/core), see umbraco-ai.ts which exports
 * the full public API for consumers.
 */

import type { UmbExtensionManifestKind } from "@umbraco-cms/backoffice/extension-registry";
import { sectionManifests } from "./section/manifests.js";
import { analyticsManifests } from "./analytics/manifests.js";
import { connectionManifests } from "./connection/manifests.js";
import { contextManifests } from "./context/manifests.js";
import { contextResourceTypeManifests } from "./context-resource-type/manifests.js";
import { knowledgeSetManifests } from "./knowledge-set/manifests.js";
import { entityAdapterManifests } from "./entity-adapter/manifests.js";
import { valuePreparerManifests } from "./entity-adapter/value-preparers/manifests.js";
import { profileManifests } from "./profile/manifests.js";
import { providerManifests } from "./provider/manifests.js";
import { propertyEditorManifests } from "./property-editors/manifests.js";
import { auditLogManifests } from "./audit-log/manifests.js";
import { manifests as langManifests } from "./lang/manifests.js";
import { manifests as coreManifests } from "./core/manifests.js";
import { workspaceRegistryManifests } from "./workspace-registry/manifests.js";
import { disclosureManifests } from "./disclosure/manifests.js";
import { personalContextManifests } from "./personal-context/manifests.js";
import { userDataManifests } from "./user-data/manifests.js";
import { settingsManifests } from "./settings/manifests.js";
import { requestContextManifests } from "./request-context/manifests.js";
import { testManifests } from "./test/manifests.js";
import { guardrailManifests } from "./guardrail/manifests.js";
import { permissionManifests } from "./permissions/manifests.js";
import { permissionConditionManifests } from "./permissions/condition-manifests.js";

// Aggregate all manifests into a single bundle
// IMPORTANT: This should only include manifest arrays and nothing else
export const manifests: Array<UmbExtensionManifest | UmbExtensionManifestKind> = [
    ...sectionManifests,
    ...analyticsManifests,
    ...connectionManifests,
    ...contextResourceTypeManifests,
    ...contextManifests,
    ...knowledgeSetManifests,
    ...entityAdapterManifests,
    ...valuePreparerManifests,
    ...profileManifests,
    ...providerManifests,
    ...propertyEditorManifests,
    ...auditLogManifests,
    ...langManifests,
    ...coreManifests,
    ...workspaceRegistryManifests,
    ...disclosureManifests,
    ...settingsManifests,
    ...personalContextManifests,
    ...userDataManifests,
    ...requestContextManifests,
    ...testManifests,
    ...guardrailManifests,
    ...permissionManifests,
    ...permissionConditionManifests,
];
