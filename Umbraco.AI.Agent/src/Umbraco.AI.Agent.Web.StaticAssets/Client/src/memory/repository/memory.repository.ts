import { UmbControllerBase } from "@umbraco-cms/backoffice/class-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UaiMemoryServerDataSource } from "./memory.server.data-source.js";
import type { UaiMemoryMoveTargetModel, UaiMemoryUpdateModel } from "../types.js";

/** Edits, moves and deletes saved memories. Every call returns `{ data, error }` and never throws. */
export class UaiMemoryRepository extends UmbControllerBase {
    #dataSource: UaiMemoryServerDataSource;

    constructor(host: UmbControllerHost) {
        super(host);
        this.#dataSource = new UaiMemoryServerDataSource(host);
    }

    /** The active and held memories of one space, e.g. a project's. */
    getBySpace(spaceType: string, spaceKey: string) {
        return this.#dataSource.getBySpace(spaceType, spaceKey);
    }

    update(id: string, model: UaiMemoryUpdateModel) {
        return this.#dataSource.update(id, model);
    }

    /** Pass `{ silent: true }` to skip the error notification when the caller shows the failure itself. */
    delete(id: string, options?: { silent?: boolean }) {
        return this.#dataSource.delete(id, options);
    }

    /** One memory in any state. A 404 (gone) is an `error`; test it with `isMemoryNotFound`. */
    getById(id: string) {
        return this.#dataSource.getById(id);
    }

    move(id: string, target: UaiMemoryMoveTargetModel) {
        return this.#dataSource.move(id, target);
    }

    /** Makes a held memory active. */
    keep(id: string) {
        return this.#dataSource.keep(id);
    }

    /** Brings back a forgotten memory. */
    restore(id: string) {
        return this.#dataSource.restore(id);
    }
}
