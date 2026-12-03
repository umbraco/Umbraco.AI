import { describe, expect, it } from "vitest";
import type { AgentResponseModel } from "../api/types.gen.js";
import { UaiAgentTypeMapper } from "./type-mapper.js";

const response: AgentResponseModel = {
    id: "00000000-0000-0000-0000-000000000001",
    alias: "seo",
    name: "SEO",
    agentType: "standard",
    guardrailIds: [],
    surfaceIds: [],
    allowedUserGroupIds: [],
    starterPrompts: [],
    templateId: "seo-reviewer",
    templateStatus: "linked",
    isActive: true,
    dateCreated: "2026-12-03T00:00:00Z",
    dateModified: "2026-12-03T00:00:00Z",
    version: 1,
};

describe("UaiAgentTypeMapper templates", () => {
    it("reads the template link and status", () => {
        const model = UaiAgentTypeMapper.toDetailModel(response);

        expect(model.templateId).toBe("seo-reviewer");
        expect(model.templateStatus).toBe("linked");
    });

    it("reads an agent that isn't linked", () => {
        const model = UaiAgentTypeMapper.toDetailModel({ ...response, templateId: null, templateStatus: "none" });

        expect(model.templateId).toBeNull();
        expect(model.templateStatus).toBe("none");
    });

    it("sends the template link on create", () => {
        const model = UaiAgentTypeMapper.toDetailModel(response);

        expect(UaiAgentTypeMapper.toCreateRequest(model).templateId).toBe("seo-reviewer");
    });

    it("maps a template list item", () => {
        const item = UaiAgentTypeMapper.toTemplateItem({
            id: "seo-reviewer",
            name: "SEO Reviewer",
            defaultSurfaceIds: ["copilot"],
            warnings: ["Tool 'x' isn't installed."],
        });

        expect(item).toEqual({
            id: "seo-reviewer",
            name: "SEO Reviewer",
            description: null,
            icon: null,
            defaultSurfaceIds: ["copilot"],
            warnings: ["Tool 'x' isn't installed."],
        });
    });

    it("reads the template's own values for locked display", () => {
        const model = UaiAgentTypeMapper.toDetailModel({
            ...response,
            template: {
                id: "seo-reviewer",
                name: "SEO Reviewer",
                instructions: "Review for SEO.",
                toolIds: ["search-content"],
                toolScopeIds: ["content-read"],
                knowledgeSetIds: ["seo-guide"],
                starterPrompts: [{ prompt: "Review this page" }],
                outputSchema: { type: "object" },
            },
        });

        expect(model.template).toEqual({
            id: "seo-reviewer",
            name: "SEO Reviewer",
            description: null,
            icon: null,
            instructions: "Review for SEO.",
            toolIds: ["search-content"],
            toolScopeIds: ["content-read"],
            knowledgeSetIds: ["seo-guide"],
            starterPrompts: [{ prompt: "Review this page" }],
            outputSchema: { type: "object" },
        });
    });

    it("has no template values when the template is missing", () => {
        const model = UaiAgentTypeMapper.toDetailModel({ ...response, templateStatus: "missing", template: null });

        expect(model.templateStatus).toBe("missing");
        expect(model.template).toBeNull();
    });

    it("reads an unknown template status as not linked", () => {
        expect(UaiAgentTypeMapper.toDetailModel({ ...response, templateStatus: "other" }).templateStatus).toBe("none");
    });

    it("reads the template status on collection items", () => {
        const item = UaiAgentTypeMapper.toItemModel({ ...response, templateStatus: "missing" } as never);

        expect(item.templateStatus).toBe("missing");
    });
});
