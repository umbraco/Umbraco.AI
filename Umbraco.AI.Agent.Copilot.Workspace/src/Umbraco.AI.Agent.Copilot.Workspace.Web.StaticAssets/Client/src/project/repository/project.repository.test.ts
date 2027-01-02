// T21: a change to who a project is shared with is announced, so menus and lists read it again.
import { beforeEach, describe, expect, it, vi } from "vitest";

const source = vi.hoisted(() => ({
    share: vi.fn(),
    revokeShare: vi.fn(),
    stopSharing: vi.fn(),
    transferOwner: vi.fn(),
}));
const dispatch = vi.hoisted(() => vi.fn());
vi.mock("./project.server.data-source.js", () => ({
    UaiProjectServerDataSource: class {
        constructor() {
            Object.assign(this, source);
        }
    },
}));
vi.mock("@umbraco-ai/core", () => ({
    UaiEntityActionEvent: { updated: (unique: string, entityType: string) => ({ unique, entityType }) },
    dispatchActionEvent: dispatch,
}));

import { UaiProjectRepository } from "./project.repository.js";

const repository = new UaiProjectRepository({ addUmbController: () => {}, removeUmbController: () => {} } as never);

beforeEach(() => vi.clearAllMocks());

describe("Feature: project sharing is announced", () => {
    const changes: Array<[string, keyof typeof source, () => Promise<unknown>]> = [
        ["sharing", "share", () => repository.share("p1", "jo", "Collaborative")],
        ["removing someone", "revokeShare", () => repository.revokeShare("p1", "jo")],
        ["stopping sharing", "stopSharing", () => repository.stopSharing("p1")],
        ["making someone owner", "transferOwner", () => repository.makeOwner("p1", "jo")],
    ];

    it.each(changes)("sends the project's updated event after %s", async (_, method, change) => {
        source[method].mockResolvedValue({});

        await change();

        expect(dispatch.mock.calls[0]?.[1]).toEqual({ unique: "p1", entityType: "uai:copilot-workspace-project" });
    });

    it.each(changes)("says nothing when %s fails", async (_, method, change) => {
        source[method].mockResolvedValue({ error: {} });

        await change();

        expect(dispatch).not.toHaveBeenCalled();
    });
});
