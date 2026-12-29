// T21: the shared sign on a project's sidebar row.
import { describe, expect, it, vi } from "vitest";

vi.mock("../conversation/tree-item.element.js", () => ({}));

import { UAI_CONVERSATION_SHARED_FLAG, UAI_CONVERSATION_SHARED_WITH_ME_FLAG } from "../constants.js";
import "./tree-item.element.js";

async function flags(project: object) {
    const item = document.createElement("uai-copilot-workspace-project-tree-item") as HTMLElement & {
        project: unknown;
        updateComplete: Promise<boolean>;
    };
    item.project = { projectId: "p1", name: "Spring", conversations: [], ...project };
    document.body.appendChild(item);
    await item.updateComplete;
    const sign = item.shadowRoot!.querySelector("umb-entity-sign-bundle") as unknown as {
        entityFlags: Array<{ alias: string }>;
    };
    return sign.entityFlags.map((f) => f.alias);
}

describe("Feature: the shared sign on a project row", () => {
    it.each([
        ["a project nobody else is on", {}, []],
        ["the user's own shared project", { hasActiveShares: true }, [UAI_CONVERSATION_SHARED_FLAG]],
        ["a project shared with the user", { sharedByOwner: "Sam" }, [UAI_CONVERSATION_SHARED_WITH_ME_FLAG]],
    ])("marks %s", async (_, project, expected) => {
        expect(await flags(project)).toEqual(expected);
    });
});
