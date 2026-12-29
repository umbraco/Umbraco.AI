// T31: where a chat shared with the user is listed, by whether they pinned or archived it.
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { firstValueFrom } from "@umbraco-cms/backoffice/external/rxjs";
import type { Observable } from "@umbraco-cms/backoffice/external/rxjs";
import { UmbElementControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbContextProviderController } from "@umbraco-cms/backoffice/context-api";
import { UMB_ACTION_EVENT_CONTEXT } from "@umbraco-cms/backoffice/action";

const api = vi.hoisted(() => ({ conversations: vi.fn(), shared: vi.fn(), projects: vi.fn(), sharedProjects: vi.fn() }));

vi.mock("@umbraco-ai/core", () => ({
    UaiEntityActionEvent: { CREATED: "created", UPDATED: "updated", DELETED: "deleted" },
}));
vi.mock("../conversation/repository/conversation.repository.js", () => ({
    UaiConversationRepository: class {
        requestCollection = api.conversations;
        requestById = async () => ({ error: {} });
        requestSharedWithMe = api.shared;
    },
}));
vi.mock("../project/repository/project.repository.js", () => ({
    UaiProjectRepository: class {
        requestCollection = api.projects;
        requestSharedWithMe = api.sharedProjects;
    },
}));

import { UaiCopilotWorkspaceSidebarContext } from "./sidebar.context.js";

const chat = (id: string, more: object = {}) => ({
    id,
    projectId: null,
    title: id,
    access: "Owner",
    isStandingIn: false,
    hasActiveShares: false,
    isPinned: false,
    isArchived: false,
    isArchivedForEveryone: false,
    dateCreated: "2025-01-01T00:00:00Z",
    ...more,
});
const share = (conversationId: string, more: object = {}) => ({
    conversationId,
    title: conversationId,
    ownerDisplayName: "Sam",
    isPinned: false,
    isArchived: false,
    isArchivedForEveryone: false,
    ...more,
});

describe("Feature: chats shared with the user", () => {
    let sidebar: UaiCopilotWorkspaceSidebarContext;
    let host: UmbElementControllerHost;
    let chats: ReturnType<typeof chat>[];
    let shares: ReturnType<typeof share>[];
    let actions: EventTarget & { getHostElement: () => undefined };

    const settle = () => vi.advanceTimersByTimeAsync(10);
    const ids = async (list: Observable<unknown[]>) =>
        (await firstValueFrom(list)).map((c) => {
            const row = c as { conversationId?: string; id?: string; conversation?: { id: string } };
            return row.conversationId ?? row.conversation?.id ?? row.id;
        });

    const create = async () => {
        const element = document.createElement("div");
        document.body.appendChild(element);
        host = new UmbElementControllerHost(element);
        new UmbContextProviderController(host, UMB_ACTION_EVENT_CONTEXT, actions as never);
        sidebar = new UaiCopilotWorkspaceSidebarContext(host);
        host.hostConnected();
        await settle();
    };

    beforeEach(() => {
        vi.useFakeTimers();
        vi.stubGlobal("localStorage", { getItem: () => null, setItem: () => {} });
        chats = [];
        shares = [];
        actions = Object.assign(new EventTarget(), { getHostElement: () => undefined });
        api.conversations.mockReset().mockImplementation(async ({ includeArchived }: { includeArchived?: boolean }) => {
            const rows = includeArchived ? chats : chats.filter((c) => !c.isArchived);
            return { data: { items: rows, total: rows.length } };
        });
        api.shared.mockReset().mockImplementation(async () => ({ data: { items: shares, total: shares.length } }));
        api.projects.mockReset().mockResolvedValue({ data: { items: [] } });
        api.sharedProjects.mockReset().mockResolvedValue({ data: { items: [] } });
    });

    afterEach(() => {
        host?.getHostElement().remove();
        host?.destroy();
        vi.unstubAllGlobals();
        vi.useRealTimers();
    });

    const mixed = () => [
        share("plain"),
        share("pinned", { isPinned: true }),
        share("mine", { isArchived: true }),
        share("theirs", { isArchived: true, isArchivedForEveryone: true, isPinned: true }),
    ];

    it("lists only the live, unpinned ones under Shared with me", async () => {
        shares = mixed();
        await create();

        expect(await ids(sidebar.sharedWithMe)).toEqual(["plain"]);
    });

    it("lists a pinned one with the pinned chats", async () => {
        shares = mixed();
        await create();

        expect(await ids(sidebar.pinnedShared)).toEqual(["pinned"]);
    });

    it("lists those archived either way under Archived", async () => {
        shares = mixed();
        await create();

        expect(await ids(sidebar.archivedShared)).toEqual(["mine", "theirs"]);
    });

    it("lists a chat once when the chat list has it too", async () => {
        chats = [chat("p", { isPinned: true }), chat("a", { isArchived: true })];
        shares = [share("p", { isPinned: true }), share("a", { isArchived: true })];
        await create();

        expect([await ids(sidebar.pinnedShared), await ids(sidebar.archivedShared)]).toEqual([[], []]);
    });

    it("keeps only the pinned ones whose title matches a search", async () => {
        shares = [share("Checkout", { isPinned: true }), share("Other", { isPinned: true })];
        await create();

        sidebar.setSearch("check");
        await settle();

        expect(await ids(sidebar.pinnedShared)).toEqual(["Checkout"]);
    });

    it.each([
        ["shared on its own", { isArchivedForEveryone: true, hasActiveShares: true }, true],
        ["nobody else sees", { isArchivedForEveryone: true }, false],
        ["someone else's", { isArchivedForEveryone: true, access: "Collaborator" }, true],
        ["archived for the user alone", { hasActiveShares: true }, false],
    ])("marks an archived chat %s as for everyone: %s", async (_, more, expected) => {
        chats = [chat("a", { isArchived: true, ...more })];
        await create();

        expect((await firstValueFrom(sidebar.archived))[0].isForEveryone).toBe(expected);
    });

    it.each([
        ["Viewer", true],
        ["Collaborator", false],
    ])("says a %s's archived project row has a share of its own: %s", async (access, expected) => {
        chats = [chat("a", { isArchived: true, projectId: "p1", access })];
        shares = [share("a", { isArchived: true })];
        await create();

        expect((await firstValueFrom(sidebar.archived))[0].hasOwnShare).toBe(expected);
    });

    describe("Scenario: someone is using a list", () => {
        let held: boolean;

        beforeEach(() => {
            held = false;
        });

        it.each([
            ["Shared with me", () => sidebar.sharedWithMe, {}],
            ["Pinned", () => sidebar.pinnedShared, { isPinned: true }],
            ["Archived", () => sidebar.archivedShared, { isArchived: true }],
        ])("keeps the %s rows where they are, then orders them", async (_, list, more) => {
            shares = [share("a", more), share("b", more)];
            await create();
            sidebar.addHolder(() => held);
            held = true;

            shares = [share("b", more), share("a", more)];
            await readAgain();
            const during = await ids(list() as never);
            held = false;
            sidebar.applyOrder();

            expect([during, await ids(list() as never)]).toEqual([
                ["a", "b"],
                ["b", "a"],
            ]);
        });

        it("keeps the Archived chats where they are", async () => {
            const at = (day: number) => ({ isArchived: true, lastMessageAt: `2026-01-0${day}T00:00:00Z` });
            chats = [chat("a", at(2)), chat("b", at(1))];
            await create();
            sidebar.addHolder(() => true);

            chats = [chat("a", at(1)), chat("b", at(2))];
            await readAgain();

            expect(await ids(sidebar.archived)).toEqual(["a", "b"]);
        });
    });

    /** Has every list read again, as a chat changed in this tab does. */
    const readAgain = async () => {
        actions.dispatchEvent(
            Object.assign(new Event("updated"), { getEntityType: () => "uai:copilot-workspace-conversation" }),
        );
        await settle();
    };
});
