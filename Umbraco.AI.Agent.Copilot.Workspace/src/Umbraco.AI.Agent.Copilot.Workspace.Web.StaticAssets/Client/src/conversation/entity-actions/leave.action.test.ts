import { beforeEach, describe, expect, it, vi } from "vitest";

const resolve = vi.fn();
let row: object | undefined;

vi.mock("@umbraco-cms/backoffice/entity-action", () => ({
    UmbEntityActionBase: class {
        constructor(
            _host: unknown,
            public args: { unique: string },
        ) {}
        consumeContext(_token: unknown, callback: (context: unknown) => void) {
            callback({ getModel: () => row, getSharedRow: () => undefined });
        }
        getContext = async () => undefined;
    },
}));
vi.mock("../../share/leave/leave.flows.js", () => ({
    uaiResolveConversationLeave: (...args: unknown[]) => resolve(...args),
    uaiStartLeave: (_host: unknown, read: () => Promise<unknown>) => read(),
}));
vi.mock("../../share/leave/owner-leave.context.js", () => ({ UAI_OWNER_LEAVE_CONTEXT: "owner-leave" }));

const { UaiConversationLeaveAction } = await import("./leave.action.js");
const run = () => new UaiConversationLeaveAction({} as never, { unique: "c1" } as never).execute();

describe("Feature: leaving from a chat row", () => {
    beforeEach(() => resolve.mockReset());

    // They can't read the chat by its id, so the row's copy is what says it is in a project.
    it("hands a Viewer's row chat to the flow", async () => {
        row = { id: "c1", access: "Viewer", projectId: "p1" };

        await run();

        expect(resolve.mock.calls[0][2].model).toBe(row);
    });

    it("has anyone else's chat read again", async () => {
        row = { id: "c1", access: "Collaborator" };

        await run();

        expect(resolve.mock.calls[0][2].model).toBeUndefined();
    });
});
