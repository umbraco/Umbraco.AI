// T21: deleting a project is not reported back to the person who did it as losing access.
import { beforeEach, describe, expect, it, vi } from "vitest";

const remove = vi.hoisted(() => vi.fn());
vi.mock("@umbraco-cms/backoffice/modal", async (original) => ({
    ...(await original<object>()),
    umbConfirmModal: vi.fn(),
}));
vi.mock("../repository/project.repository.js", () => ({
    UaiProjectRepository: class {
        delete = remove;
    },
}));

import { UaiCopilotWorkspaceProjectDeleteAction } from "./project-delete.action.js";
import { uaiCancelExpectedLoss, uaiIsLeaving } from "../../share/leave/leaving.js";

const action = () =>
    new UaiCopilotWorkspaceProjectDeleteAction({ addUmbController: () => {}, removeUmbController: () => {} } as never, {
        unique: "p1",
        entityType: "uai:copilot-workspace-project",
        meta: {} as never,
    });

beforeEach(() => uaiCancelExpectedLoss("p1"));

describe("Feature: deleting a project", () => {
    it("expects the loss of access before the server can report it", async () => {
        let expected = false;
        remove.mockImplementation(async () => {
            expected = uaiIsLeaving("p1");
            return {};
        });

        await action().execute();

        expect(expected).toBe(true);
    });

    it("stops expecting it when the delete fails", async () => {
        remove.mockResolvedValue({ error: {} });

        await action().execute();

        expect(uaiIsLeaving("p1")).toBe(false);
    });
});
