import { UmbContextBase } from "@umbraco-cms/backoffice/class-api";
import { UmbContextToken } from "@umbraco-cms/backoffice/context-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import type { UmbEntityModel } from "@umbraco-cms/backoffice/entity";
import { UmbObjectState } from "@umbraco-cms/backoffice/observable-api";

/** One person something is shared with. */
export interface UaiShare {
    userKey: string;
    userName: string;
    scopeMode: string;
}

/**
 * The shared thing a list belongs to (a chat, later a project): what the current user may do with its
 * shares, and how. The server checks each change itself.
 */
export interface UaiShareTarget {
    parent: UmbEntityModel;
    isOwner: boolean;
    /** False for someone standing in for the owner: they manage shares but can't hand over. */
    canHandOver: boolean;
    remove(userKey: string): Promise<void>;
    makeOwner(userKey: string): Promise<void>;
}

/** Provided by each row of a "Shared with" list, for its entity actions and their conditions. */
export class UaiShareEntityContext extends UmbContextBase {
    #state = new UmbObjectState<{ share: UaiShare; isOwner: boolean; canHandOver: boolean } | undefined>(undefined);
    #target?: UaiShareTarget;

    readonly isOwner = this.#state.asObservablePart((s) => s?.isOwner ?? false);
    readonly canHandOver = this.#state.asObservablePart((s) => s?.canHandOver ?? false);
    readonly isCollaborative = this.#state.asObservablePart((s) => s?.share.scopeMode === "Collaborative");

    constructor(host: UmbControllerHost) {
        super(host, UAI_SHARE_ENTITY_CONTEXT);
    }

    setShare(share: UaiShare, target: UaiShareTarget | undefined) {
        this.#target = target;
        this.#state.setValue({
            share,
            isOwner: target?.isOwner ?? false,
            canHandOver: target?.canHandOver ?? false,
        });
    }

    getShare(): UaiShare | undefined {
        return this.#state.getValue()?.share;
    }

    getTarget(): UaiShareTarget | undefined {
        return this.#target;
    }
}

export const UAI_SHARE_ENTITY_CONTEXT = new UmbContextToken<UaiShareEntityContext>("UaiShareEntityContext");
