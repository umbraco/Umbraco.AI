// T31: who is asked when they archive a chat, and what each answer sends.
import { beforeEach, describe, expect, it, vi } from "vitest";

const chats = { requestById: vi.fn(), setArchived: vi.fn(), setPinned: vi.fn() };
const getProject = vi.fn();
const openModal = vi.fn();
let row: object | undefined;

vi.mock("@umbraco-cms/backoffice/entity-action", () => ({
    UmbEntityActionBase: class {
        constructor(
            _host: unknown,
            public args: { unique: string },
        ) {}
        consumeContext(_token: unknown, callback: (context: unknown) => void) {
            callback({ getModel: () => row });
        }
    },
}));
vi.mock("@umbraco-cms/backoffice/modal", async (importOriginal) => ({
    ...(await importOriginal<typeof import("@umbraco-cms/backoffice/modal")>()),
    umbOpenModal: (...args: unknown[]) => openModal(...args),
}));
vi.mock("../repository/conversation.repository.js", () => ({
    UaiConversationRepository: class {
        constructor() {
            return chats;
        }
    },
}));
vi.mock("../../project/repository/project.repository.js", () => ({
    UaiProjectRepository: class {
        requestById = getProject;
    },
}));

const { UaiConversationArchiveAction, UaiConversationUnarchiveAction, UaiConversationPinAction } =
    await import("./conversation.actions.js");
const { UAI_ARCHIVE_CONVERSATION_MODAL } = await import("../modal/archive-conversation-modal.token.js");

const owned = { id: "c1", access: "Owner", projectId: null, hasActiveShares: false, isStandingIn: false };
const run = (Action: typeof UaiConversationArchiveAction) =>
    new Action({} as never, { unique: "c1" } as never).execute();
/** The row and the server agree. */
const chat = (more: object = {}) => {
    row = { ...owned, ...more };
    chats.requestById.mockResolvedValue({ data: row });
};

beforeEach(() => {
    vi.clearAllMocks();
    chat();
    openModal.mockResolvedValue({ forEveryone: false });
    getProject.mockResolvedValue({ data: { access: "Owner", hasActiveShares: false } });
});

describe("Feature: archiving a chat", () => {
    it.each([
        ["is shared", { hasActiveShares: true }],
        ["someone stands in for", { isStandingIn: true }],
    ])("asks the owner of a chat that %s", async (_, more) => {
        chat(more);
        await run(UaiConversationArchiveAction);

        expect(openModal.mock.calls[0]?.[1]).toBe(UAI_ARCHIVE_CONVERSATION_MODAL);
    });

    it.each([
        ["that has others in it", { access: "Owner", hasActiveShares: true }],
        ["shared with them", { access: "Collaborator", hasActiveShares: false }],
    ])("asks the owner of a chat in a project %s", async (_, project) => {
        chat({ projectId: "p1" });
        getProject.mockResolvedValue({ data: project });

        await run(UaiConversationArchiveAction);

        expect(openModal).toHaveBeenCalledTimes(1);
    });

    it("asks when the chat's project can't be read", async () => {
        chat({ projectId: "p1" });
        getProject.mockResolvedValue({ error: {} });

        await run(UaiConversationArchiveAction);

        expect(openModal).toHaveBeenCalledTimes(1);
    });

    it("preselects just the user", async () => {
        chat({ hasActiveShares: true });
        await run(UaiConversationArchiveAction);

        expect(openModal.mock.calls[0][2]).toEqual({ value: { forEveryone: false } });
    });

    it.each([false, true])("sends the choice (for everyone: %s)", async (forEveryone) => {
        chat({ hasActiveShares: true });
        openModal.mockResolvedValue({ forEveryone });

        await run(UaiConversationArchiveAction);

        expect(chats.setArchived.mock.calls).toEqual([["c1", true, forEveryone]]);
    });

    it("sends nothing when cancelled", async () => {
        chat({ hasActiveShares: true });
        openModal.mockRejectedValue(new Error("cancelled"));

        await run(UaiConversationArchiveAction);

        expect(chats.setArchived).not.toHaveBeenCalled();
    });

    it.each([
        ["with no project", {}],
        ["in a project of nobody else's", { projectId: "p1" }],
    ])("archives a chat nobody else can see %s outright, as before", async (_, more) => {
        chat(more);
        await run(UaiConversationArchiveAction);

        expect([openModal.mock.calls.length, chats.setArchived.mock.calls]).toEqual([0, [["c1", true, true]]]);
    });

    it("goes by who has access now, not by the row", async () => {
        chats.requestById.mockResolvedValue({ data: { ...owned, hasActiveShares: true } });

        await run(UaiConversationArchiveAction);

        expect(openModal).toHaveBeenCalledTimes(1);
    });

    it.each([
        ["Collaborator", { ...owned, access: "Collaborator", hasActiveShares: true }, undefined],
        ["Viewer", { ...owned, access: "Viewer" }, undefined],
        ["Viewer's shared row", undefined, { error: {} }],
        ["Collaborator's shared row", undefined, { data: { ...owned, access: "Collaborator" } }],
    ])("archives for a %s alone, with no question", async (_, model, read) => {
        row = model;
        chats.requestById.mockResolvedValue(read);

        await run(UaiConversationArchiveAction);

        expect([openModal.mock.calls.length, chats.setArchived.mock.calls]).toEqual([0, [["c1", true, false]]]);
    });
});

// The row of a chat also shared with its project's stand-in owner says nothing about their access.
describe("Feature: archiving from a shared row while standing in for the owner", () => {
    beforeEach(() => {
        row = undefined;
        chats.requestById.mockResolvedValue({ data: { ...owned, projectId: "p1", isStandingIn: true } });
    });

    it.each([false, true])("asks, and sends the choice (for everyone: %s)", async (forEveryone) => {
        openModal.mockResolvedValue({ forEveryone });

        await run(UaiConversationArchiveAction);

        expect([openModal.mock.calls.length, chats.setArchived.mock.calls]).toEqual([1, [["c1", true, forEveryone]]]);
    });
});

describe("Feature: restoring and pinning", () => {
    it("restores for everyone for the owner", async () => {
        await run(UaiConversationUnarchiveAction);

        expect(chats.setArchived.mock.calls).toEqual([["c1", false, true]]);
    });

    it.each([
        ["member", { ...owned, access: "Collaborator" }],
        ["shared row", undefined],
    ])("restores a %s's own archive only", async (_, model) => {
        row = model;

        await run(UaiConversationUnarchiveAction);

        expect(chats.setArchived.mock.calls).toEqual([["c1", false, false]]);
    });

    it("pins a shared row, which has no chat to read", async () => {
        row = undefined;

        await run(UaiConversationPinAction);

        expect(chats.setPinned.mock.calls).toEqual([["c1", true]]);
    });
});
