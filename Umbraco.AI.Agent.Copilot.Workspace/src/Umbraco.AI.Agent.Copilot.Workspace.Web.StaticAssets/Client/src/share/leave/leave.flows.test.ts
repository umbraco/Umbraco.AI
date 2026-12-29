import { beforeEach, describe, expect, it, vi } from "vitest";

const confirm = vi.fn();
const peek = vi.fn();
const dispatched = vi.fn();
const chats = {
    requestById: vi.fn(),
    getShares: vi.fn(),
    leave: vi.fn(),
    transferOwner: vi.fn(),
    requestSharedView: vi.fn(),
};
const projects = { requestById: vi.fn(), getShares: vi.fn(), leave: vi.fn(), transferOwner: vi.fn() };
const navigate = vi.fn();

vi.mock("@umbraco-cms/backoffice/modal", async (importOriginal) => ({
    ...(await importOriginal<typeof import("@umbraco-cms/backoffice/modal")>()),
    umbConfirmModal: (...args: unknown[]) => confirm(...args),
}));
vi.mock("@umbraco-cms/backoffice/localization-api", () => ({
    UmbLocalizationController: class {
        term = (key: string, ...args: unknown[]) => [key, ...args].join("|");
    },
}));
vi.mock("@umbraco-ai/agent", () => ({ escapeForLocalizedHtml: (text: string) => `escaped:${text}` }));
vi.mock("@umbraco-ai/core", () => ({
    UaiEntityActionEvent: {
        deleted: (unique: string, entityType: string) => ({ type: "deleted", unique, entityType }),
        updated: (unique: string, entityType: string) => ({ type: "updated", unique, entityType }),
    },
}));
vi.mock("../../conversation/repository/conversation.repository.js", () => ({
    UaiConversationRepository: class {
        constructor() {
            return chats;
        }
    },
}));
vi.mock("../../project/repository/project.repository.js", () => ({
    UaiProjectRepository: class {
        constructor() {
            return projects;
        }
    },
}));
vi.mock("../../paths.js", async (importOriginal) => ({
    ...(await importOriginal<typeof import("../../paths.js")>()),
    navigateToWorkspacePath: (path: string) => navigate(path),
}));

const { uaiHandOverAndLeave, uaiLeaveAsMember, uaiResolveConversationLeave, uaiResolveProjectLeave, uaiStartLeave } =
    await import("./leave.flows.js");
const { uaiIsLeaving } = await import("./leaving.js");
const { copilotWorkspaceConversationPath, UAI_COPILOT_WORKSPACE_SECTION_PATH } = await import("../../paths.js");

const host = { getContext: async () => ({ peek, dispatchEvent: dispatched }) } as never;
const jo = { userKey: "jo", userName: "Jo", scopeMode: "Collaborative" };
const viewer = { userKey: "al", userName: "Al", scopeMode: "Live" };
const owned = {
    id: "c1",
    title: "Checkout",
    access: "Owner",
    isStandingIn: false,
    projectId: null,
    hasActiveShares: true,
    startedByName: "Sam",
};
const open = (id: string) => window.history.pushState({}, "", copilotWorkspaceConversationPath(id));
const notFound = { error: { problemDetails: { status: 404 } } };

beforeEach(() => {
    vi.clearAllMocks();
    window.history.pushState({}, "", "/");
    confirm.mockResolvedValue(undefined);
    for (const repository of [chats, projects]) {
        repository.leave.mockResolvedValue({});
        repository.transferOwner.mockResolvedValue({});
    }
});

describe("uaiResolveConversationLeave", () => {
    it("offers the owner a hand over to the collaborators only", async () => {
        chats.getShares.mockResolvedValue({ data: [jo, viewer] });

        const target = await uaiResolveConversationLeave(host, "c1", { model: owned as never });

        expect(target).toMatchObject({ mode: "handOver", name: "Checkout", collaborators: [jo] });
    });

    it("offers nothing to an owner who has only viewers", async () => {
        chats.getShares.mockResolvedValue({ data: [viewer] });

        expect(await uaiResolveConversationLeave(host, "c1", { model: owned as never })).toBeUndefined();
    });

    it("does not read the shares of a chat shared with nobody", async () => {
        await uaiResolveConversationLeave(host, "c1", { model: { ...owned, hasActiveShares: false } as never });

        expect(chats.getShares).not.toHaveBeenCalled();
    });

    it("names the owner for a shared row", async () => {
        chats.requestById.mockResolvedValue(notFound);

        const target = await uaiResolveConversationLeave(host, "c1", {
            sharedRow: { title: "Checkout", ownerName: "Sam" },
        });

        expect(target).toMatchObject({ mode: "member", ownerName: "Sam" });
    });

    it("offers nothing on a shared row the person also reaches through its project", async () => {
        chats.requestById.mockResolvedValue({ data: { ...owned, access: "Collaborator", projectId: "p1" } });

        const target = await uaiResolveConversationLeave(host, "c1", {
            sharedRow: { title: "Checkout", ownerName: "Sam" },
        });

        expect(target).toBeUndefined();
    });
});

describe("uaiResolveProjectLeave", () => {
    it("offers a member a plain leave", async () => {
        projects.requestById.mockResolvedValue({ data: { name: "Site", access: "Viewer", ownerName: "Sam" } });

        expect(await uaiResolveProjectLeave(host, "p1")).toMatchObject({ mode: "member", name: "Site" });
    });

    it("offers the owner a hand over to the collaborators", async () => {
        projects.requestById.mockResolvedValue({
            data: { name: "Site", access: "Owner", hasActiveShares: true },
        });
        projects.getShares.mockResolvedValue({ data: [jo, viewer] });

        expect(await uaiResolveProjectLeave(host, "p1")).toMatchObject({ mode: "handOver", collaborators: [jo] });
    });
});

const member = { kind: "conversation" as const, id: "c1", mode: "member" as const, name: "Checkout", ownerName: "Sam" };

describe("uaiLeaveAsMember", () => {
    it("escapes both names in the confirmation", async () => {
        await uaiLeaveAsMember(host, member);

        expect(confirm.mock.calls[0][1].content).toBe(
            "uaiCopilotWorkspace_leaveChatConfirm|escaped:Checkout|escaped:Sam",
        );
    });

    it("does nothing when cancelled", async () => {
        confirm.mockRejectedValue(undefined);

        await uaiLeaveAsMember(host, member);

        expect(chats.leave).not.toHaveBeenCalled();
    });

    it("says they left and takes the chat from the sidebar", async () => {
        await uaiLeaveAsMember(host, member);

        expect(peek.mock.calls[0][1].data.message).toBe("uaiCopilotWorkspace_leftNotice|Checkout");
        expect(dispatched).toHaveBeenCalledWith(expect.objectContaining({ type: "deleted", unique: "c1" }));
    });

    it("opens the section root when the chat was open", async () => {
        open("c1");

        await uaiLeaveAsMember(host, member);

        expect(navigate).toHaveBeenCalledWith(UAI_COPILOT_WORKSPACE_SECTION_PATH);
    });

    it("stays put when another chat is open", async () => {
        open("c2");

        await uaiLeaveAsMember(host, member);

        expect(navigate).not.toHaveBeenCalled();
    });

    it("marks the loss as expected before asking the server", async () => {
        let expected = false;
        chats.leave.mockImplementation(async () => {
            expected = uaiIsLeaving("c1");
            return {};
        });

        await uaiLeaveAsMember(host, member);

        expect(expected).toBe(true);
    });

    it("says so, and expects no loss, when the server refuses", async () => {
        chats.leave.mockResolvedValue(notFound);

        await uaiLeaveAsMember(host, { ...member, id: "refused" });

        expect(peek.mock.calls[0][1].data.message).toBe("uaiCopilotWorkspace_leaveFailed|Checkout");
        expect(uaiIsLeaving("refused")).toBe(false);
    });

    it("leaves a project, and opens the root from a chat that went with it", async () => {
        open("c9");
        chats.requestById.mockResolvedValue(notFound);
        chats.requestSharedView.mockResolvedValue(notFound);

        await uaiLeaveAsMember(host, { ...member, kind: "project", id: "p1" });

        expect(projects.leave).toHaveBeenCalledWith("p1");
        expect(navigate).toHaveBeenCalledWith(UAI_COPILOT_WORKSPACE_SECTION_PATH);
    });
});

describe("uaiHandOverAndLeave", () => {
    const target = { kind: "conversation" as const, id: "c1", name: "Checkout", collaborators: [jo] };

    it("leaves unless they asked to stay", async () => {
        await uaiHandOverAndLeave(host, target, { userKey: "jo", stay: false });

        expect(chats.transferOwner).toHaveBeenCalledWith("c1", "jo", true);
        expect(peek.mock.calls[0][1].data.message).toBe("uaiCopilotWorkspace_leftNotice|Checkout");
    });

    it("keeps them on as a collaborator when they asked to", async () => {
        open("c1");

        await uaiHandOverAndLeave(host, target, { userKey: "jo", stay: true });

        expect(chats.transferOwner).toHaveBeenCalledWith("c1", "jo", false);
        expect(peek.mock.calls[0][1].data.message).toBe("uaiCopilotWorkspace_handedOverNotice|Jo|Checkout");
        expect(dispatched).toHaveBeenCalledWith(expect.objectContaining({ type: "updated" }));
        expect(navigate).not.toHaveBeenCalled();
    });

    it("explains a refused new owner", async () => {
        projects.transferOwner.mockResolvedValue({ error: { problemDetails: { status: 400 } } });

        await uaiHandOverAndLeave(host, { ...target, kind: "project", id: "p2" }, { userKey: "jo", stay: false });

        expect(peek.mock.calls[0][1].data.message).toBe("uaiCopilotWorkspace_shareMakeOwnerNotCollaborator");
        expect(dispatched).not.toHaveBeenCalled();
    });
});

describe("uaiStartLeave", () => {
    const unavailable = ["warning", { data: { message: "uaiCopilotWorkspace_leaveUnavailable" } }];
    const handOver = { kind: "project" as const, id: "p1", name: "Site", mode: "handOver" as const, collaborators: [] };

    it("says so when there is no leave to take any more", async () => {
        await uaiStartLeave(host, async () => undefined);

        expect(peek).toHaveBeenCalledWith(...unavailable);
    });

    it("says so when no view can show the owner's dialog", async () => {
        await uaiStartLeave(host, async () => handOver, { open: () => false });

        expect(peek).toHaveBeenCalledWith(...unavailable);
    });

    it("opens the owner's dialog and says nothing", async () => {
        const open = vi.fn(() => true);

        await uaiStartLeave(host, async () => handOver, { open });

        expect([open.mock.calls, peek.mock.calls]).toEqual([[["project", "p1"]], []]);
    });
});
