import type {
    UaiContextResourceMeasurementModel,
    UaiContextResourceTypeDetailModel,
    UaiContextResourceTypeItemModel,
} from "./types.js";
import { ContextResourceMeasurementResponseModel, ContextResourceTypeResponseModel } from "../api";
import { UaiCommonTypeMapper } from "../core/type-mapper.js";
import type { UaiContextResourceInjectionMode } from "../context/types.js";

function toInjectionMode(value: string): UaiContextResourceInjectionMode {
    return value === "OnDemand" ? "OnDemand" : "Always";
}

export const UaiContextResourceTypeTypeMapper = {
    toItemModel(response: ContextResourceTypeResponseModel): UaiContextResourceTypeItemModel {
        return {
            id: response.id,
            name: response.name,
            description: response.description,
            icon: response.icon,
            defaultInjectionMode: toInjectionMode(response.defaultInjectionMode),
            settingsSchema: response.settingsSchema
                ? UaiCommonTypeMapper.toEditableModelSchemaModel(response.settingsSchema)
                : null,
        };
    },

    toMeasurementModel(response: ContextResourceMeasurementResponseModel): UaiContextResourceMeasurementModel {
        return {
            status: response.status,
            characters: response.characters ?? null,
            words: response.words ?? null,
            detail: response.detail ?? null,
            alwaysLimitCharacters: response.alwaysLimitCharacters,
        };
    },

    toDetailModel(response: ContextResourceTypeResponseModel): UaiContextResourceTypeDetailModel {
        return {
            id: response.id,
            name: response.name,
            description: response.description,
            icon: response.icon,
            defaultInjectionMode: toInjectionMode(response.defaultInjectionMode),
            settingsSchema: response.settingsSchema
                ? UaiCommonTypeMapper.toEditableModelSchemaModel(response.settingsSchema)
                : null,
        };
    },
};
