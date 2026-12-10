export { UAI_KNOWLEDGE_SET_ENTITY_TYPE, UAI_KNOWLEDGE_SET_ROOT_ENTITY_TYPE } from "./entity.js";
export type { UaiKnowledgeSetEntityType, UaiKnowledgeSetRootEntityType } from "./entity.js";

export * from "./repository/constants.js";
export * from "./workspace/constants.js";
export * from "./collection/constants.js";

export const UAI_KNOWLEDGE_SET_ICON = "icon-books";

/** Condition that is permitted only when at least one knowledge set is installed. */
export const UAI_KNOWLEDGE_SETS_INSTALLED_CONDITION_ALIAS = "Uai.Condition.KnowledgeSetsInstalled";
