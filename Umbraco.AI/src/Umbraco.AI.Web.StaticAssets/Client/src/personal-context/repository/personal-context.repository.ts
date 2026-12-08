import { PersonalContextService } from "../../api/sdk.gen.js";
import { UaiContextTypeMapper } from "../../context/type-mapper.js";
import type { UaiPersonalContextModel, UaiPersonalContextSetModel } from "../types.js";

/**
 * Repository for the signed-in user's personal context. The API client throws on failure
 * (see configureClient), so callers handle errors with try/catch.
 */
export class UaiPersonalContextRepository {
    async get(): Promise<UaiPersonalContextModel> {
        const { data } = await PersonalContextService.getPersonalContext();
        return {
            contextIds: data?.contextIds ?? [],
            resources: (data?.resources ?? []).map(UaiContextTypeMapper.toResourceModel),
            personalContextEnabled: data?.personalContextEnabled ?? true,
        };
    }

    /** Saves the whole set in one PUT. */
    async save(model: UaiPersonalContextSetModel): Promise<void> {
        await PersonalContextService.updatePersonalContext({
            body: {
                contextIds: model.contextIds,
                resources: model.resources.map(UaiContextTypeMapper.toResourceRequest),
            },
        });
    }
}

export const personalContextRepository = new UaiPersonalContextRepository();
