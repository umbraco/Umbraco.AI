import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { tryExecute } from "@umbraco-cms/backoffice/resources";
import { ContextResourceTypesService } from "../../../api/sdk.gen.js";
import { UaiContextResourceTypeTypeMapper } from "../../type-mapper.js";
import type { UaiContextResourceMeasurementModel, UaiContextResourceTypeDetailModel } from "../../types.js";

/**
 * Server data source for fetching contextResourceType details.
 */
export class UaiContextResourceTypeDetailServerDataSource {
    #host: UmbControllerHost;

    constructor(host: UmbControllerHost) {
        this.#host = host;
    }

    /**
     * Fetches a contextResourceType by ID with full details including setting definitions.
     */
    async get(id: string): Promise<{ data?: UaiContextResourceTypeDetailModel; error?: unknown }> {
        const { data, error } = await tryExecute(
            this.#host,
            ContextResourceTypesService.getContextResourceTypeById({ path: { id } }),
        );

        if (error || !data) {
            return { error };
        }

        return { data: UaiContextResourceTypeTypeMapper.toDetailModel(data) };
    }

    /**
     * Measures how much text a resource of this type gives the AI with the given settings.
     */
    async measure(
        id: string,
        settings: Record<string, unknown>,
    ): Promise<{ data?: UaiContextResourceMeasurementModel; error?: unknown }> {
        const { data, error } = await tryExecute(
            this.#host,
            ContextResourceTypesService.measureContextResource({ path: { id }, body: { settings } }),
            // A background check: a failure shows "Size unknown" in the row, not a toast.
            { disableNotifications: true },
        );

        if (error || !data) {
            return { error };
        }

        return { data: UaiContextResourceTypeTypeMapper.toMeasurementModel(data) };
    }
}
