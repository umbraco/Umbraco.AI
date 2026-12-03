// MEM-03 (AC2): the agent's memory mode survives the round trip through the editor
import { describe, expect, it } from "vitest";
import type { AgentResponseModel } from "../api/types.gen.js";
import { UaiAgentTypeMapper } from "./type-mapper.js";
import type { UaiStandardAgentConfig } from "./types.js";

function response(memoryMode: string | undefined): AgentResponseModel {
    return {
        id: "a1",
        alias: "writer",
        name: "Writer",
        agentType: "standard",
        isActive: true,
        version: 1,
        config: { $type: "standard", memoryMode },
    } as unknown as AgentResponseModel;
}

describe("Feature: agent memory mode mapping", () => {
    describe("Scenario: a response carries a memory mode", () => {
        it.each(["off", "work", "workAndPerson"])("reads '%s' into the model", (mode) => {
            const model = UaiAgentTypeMapper.toDetailModel(response(mode));
            expect((model.config as UaiStandardAgentConfig).memoryMode).toBe(mode);
        });
    });

    describe("Scenario: a response has no, or an unknown, memory mode", () => {
        it("reads a missing value as off", () => {
            const model = UaiAgentTypeMapper.toDetailModel(response(undefined));
            expect((model.config as UaiStandardAgentConfig).memoryMode).toBe("off");
        });

        it("reads an unknown value as off", () => {
            const model = UaiAgentTypeMapper.toDetailModel(response("everything"));
            expect((model.config as UaiStandardAgentConfig).memoryMode).toBe("off");
        });
    });

    describe("Scenario: the editor saves the agent", () => {
        it.each(["off", "work", "workAndPerson"] as const)("sends '%s' in the update request", (mode) => {
            const model = UaiAgentTypeMapper.toDetailModel(response(mode));
            const request = UaiAgentTypeMapper.toUpdateRequest(model);
            expect((request.config as { memoryMode: string }).memoryMode).toBe(mode);
        });

        it("sends the chosen mode in the create request", () => {
            const model = UaiAgentTypeMapper.toDetailModel(response("off"));
            (model.config as UaiStandardAgentConfig).memoryMode = "work";
            const request = UaiAgentTypeMapper.toCreateRequest(model);
            expect((request.config as { memoryMode: string }).memoryMode).toBe("work");
        });
    });

    describe("Scenario: includePersonalContext round trips", () => {
        const withFlag = (value: boolean | undefined) =>
            ({
                ...response("off"),
                config: { $type: "standard", memoryMode: "off", includePersonalContext: value },
            }) as unknown as AgentResponseModel;

        it("reads a missing value as on", () => {
            const model = UaiAgentTypeMapper.toDetailModel(withFlag(undefined));
            expect((model.config as UaiStandardAgentConfig).includePersonalContext).toBe(true);
        });

        it("reads false into the model", () => {
            const model = UaiAgentTypeMapper.toDetailModel(withFlag(false));
            expect((model.config as UaiStandardAgentConfig).includePersonalContext).toBe(false);
        });

        it("sends false in the update request", () => {
            const model = UaiAgentTypeMapper.toDetailModel(withFlag(false));
            const request = UaiAgentTypeMapper.toUpdateRequest(model);
            expect((request.config as { includePersonalContext: boolean }).includePersonalContext).toBe(false);
        });

        it("sends false in the create request", () => {
            const model = UaiAgentTypeMapper.toDetailModel(withFlag(false));
            const request = UaiAgentTypeMapper.toCreateRequest(model);
            expect((request.config as { includePersonalContext: boolean }).includePersonalContext).toBe(false);
        });
    });
});
