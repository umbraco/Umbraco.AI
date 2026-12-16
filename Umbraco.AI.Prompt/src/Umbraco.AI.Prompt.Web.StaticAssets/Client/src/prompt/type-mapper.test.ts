// MEM-20 (AC5, AC7): the prompt's includePersonalContext survives the round trip through the editor
import { describe, expect, it } from "vitest";
import type { PromptResponseModel } from "../api/types.gen.js";
import { UaiPromptTypeMapper } from "./type-mapper.js";
import type { UaiPromptDetailModel } from "./types.js";

function response(includePersonalContext: boolean | null | undefined): PromptResponseModel {
    return {
        id: "p1",
        alias: "rewrite",
        name: "Rewrite",
        instructions: "Rewrite it",
        isActive: true,
        includeEntityContext: true,
        includePersonalContext,
        version: 1,
    } as unknown as PromptResponseModel;
}

function model(includePersonalContext: boolean): UaiPromptDetailModel {
    return { ...UaiPromptTypeMapper.toDetailModel(response(false)), includePersonalContext };
}

describe("Feature: prompt personal context mapping", () => {
    describe("Scenario: a response carries the setting", () => {
        it.each([true, false])("reads %s into the model", (value) => {
            expect(UaiPromptTypeMapper.toDetailModel(response(value)).includePersonalContext).toBe(value);
        });
    });

    describe("Scenario: a response has no value", () => {
        it.each([undefined, null])("reads %s as off", (value) => {
            expect(UaiPromptTypeMapper.toDetailModel(response(value)).includePersonalContext).toBe(false);
        });
    });

    describe("Scenario: the editor saves", () => {
        it("sends the setting on update", () => {
            expect(UaiPromptTypeMapper.toUpdateRequest(model(true)).includePersonalContext).toBe(true);
        });

        it("sends the setting on create", () => {
            expect(UaiPromptTypeMapper.toCreateRequest(model(true)).includePersonalContext).toBe(true);
        });
    });
});
