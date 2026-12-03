import { describe, expect, it, vi } from "vitest";

const getAgentTemplates = vi.hoisted(() => vi.fn());

vi.mock("../../../api/index.js", () => ({ AgentsService: { getAgentTemplates } }));
vi.mock("@umbraco-cms/backoffice/resources", () => ({
    tryExecute: async (_host: unknown, promise: Promise<unknown>) => ({ data: await promise }),
}));

import { UaiAgentTemplateServerDataSource } from "./agent-template.server.data-source.js";

describe("UaiAgentTemplateServerDataSource", () => {
    it("maps the installed templates", async () => {
        getAgentTemplates.mockResolvedValue([
            { id: "seo-reviewer", name: "SEO Reviewer", defaultSurfaceIds: ["copilot"], warnings: [] },
        ]);

        const { data } = await new UaiAgentTemplateServerDataSource({} as never).getAll();

        expect(data).toEqual([
            {
                id: "seo-reviewer",
                name: "SEO Reviewer",
                description: null,
                icon: null,
                defaultSurfaceIds: ["copilot"],
                warnings: [],
            },
        ]);
    });
});
