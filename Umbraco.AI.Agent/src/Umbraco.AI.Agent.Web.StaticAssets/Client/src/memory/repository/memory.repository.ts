import { UmbControllerBase } from "@umbraco-cms/backoffice/class-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UaiMemoryServerDataSource } from "./memory.server.data-source.js";
import type { UaiMemoryUpdateModel } from "../types.js";

/** Edits and deletes saved memories. Every call returns `{ data, error }` and never throws. */
export class UaiMemoryRepository extends UmbControllerBase {
    #dataSource: UaiMemoryServerDataSource;

    constructor(host: UmbControllerHost) {
        super(host);
        this.#dataSource = new UaiMemoryServerDataSource(host);
    }

    update(id: string, model: UaiMemoryUpdateModel) {
        return this.#dataSource.update(id, model);
    }

    delete(id: string) {
        return this.#dataSource.delete(id);
    }
}
