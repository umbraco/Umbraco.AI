// T21: a project viewer has nothing to save.
import { describe, expect, it, vi } from "vitest";

vi.mock("../../share/leave/leave.conditions.js", () => ({ UAI_PROJECT_ACCESS_CONDITION: "access" }));

const { projectWorkspaceManifests } = await import("./manifests.js");

describe("project workspace actions", () => {
    it("offers Save to those who may write", () => {
        const save = projectWorkspaceManifests.find((m) => m.type === "workspaceAction") as {
            conditions: Array<{ alias: string; match: string }>;
        };

        expect(save.conditions).toContainEqual({ alias: "access", match: "writer" });
    });
});
