import { UMB_COLLECTION_ALIAS_CONDITION } from "@umbraco-cms/backoffice/collection";
import {
    UAI_PROJECT_CHATS_COLLECTION_ALIAS,
    UAI_PROJECT_CHATS_REPOSITORY_ALIAS,
    UAI_PROJECT_CHATS_TABLE_VIEW_ALIAS,
} from "./constants.js";

export const projectChatsCollectionManifests: UmbExtensionManifest[] = [
    {
        type: "repository",
        alias: UAI_PROJECT_CHATS_REPOSITORY_ALIAS,
        name: "Project Chats Collection Repository",
        api: () => import("./chats-collection.repository.js"),
    },
    {
        type: "collection",
        kind: "default",
        alias: UAI_PROJECT_CHATS_COLLECTION_ALIAS,
        name: "Project Chats Collection",
        element: () => import("./chats-collection.element.js"),
        api: () => import("./chats-collection.context.js"),
        meta: { repositoryAlias: UAI_PROJECT_CHATS_REPOSITORY_ALIAS },
    },
    {
        type: "collectionView",
        alias: UAI_PROJECT_CHATS_TABLE_VIEW_ALIAS,
        name: "Project Chats Table View",
        element: () => import("./views/project-chats-table-collection-view.element.js"),
        meta: { label: "Table", icon: "icon-list", pathName: "table" },
        conditions: [{ alias: UMB_COLLECTION_ALIAS_CONDITION, match: UAI_PROJECT_CHATS_COLLECTION_ALIAS }],
    },
];
