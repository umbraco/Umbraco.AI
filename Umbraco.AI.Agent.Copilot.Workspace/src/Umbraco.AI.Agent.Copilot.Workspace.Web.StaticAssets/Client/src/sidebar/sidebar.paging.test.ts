// T28: a project loads its own chats, 10 at a time, and the order stays put while someone is in the list.
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { firstValueFrom } from "@umbraco-cms/backoffice/external/rxjs";
import { UmbElementControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbContextProviderController } from "@umbraco-cms/backoffice/context-api";

const api = vi.hoisted(() => ({ conversations: vi.fn(), byId: vi.fn(), projects: vi.fn() }));

vi.mock("@umbraco-ai/core", () => ({
    UaiEntityActionEvent: { CREATED: "created", UPDATED: "updated", DELETED: "deleted" },
}));
vi.mock("../conversation/repository/conversation.repository.js", () => ({
    UaiConversationRepository: class {
        requestCollection = api.conversations;
        requestById = api.byId;
        requestSharedWithMe = async () => ({ data: { items: [] } });
    },
}));
vi.mock("../project/repository/project.repository.js", () => ({
    UaiProjectRepository: class {
        requestCollection = api.projects;
        requestSharedWithMe = async () => ({ data: { items: [] } });
    },
}));

import { UaiCopilotWorkspaceSidebarContext } from "./sidebar.context.js";
import { UAI_COPILOT_WORKSPACE_HUB_CONTEXT } from "../hub/copilot-workspace-hub.context.js";
import { FakeHub } from "../hub/fake-hub.js";

const chat = (n: number, more: object = {}) => ({
    id: `c${n}`,
    projectId: "p1",
    isPinned: false,
    isArchived: false,
    // c1 is the most recently active.
    lastMessageAt: new Date(Date.UTC(2026, 0, 1) - n * 60000).toISOString(),
    dateCreated: "2025-01-01T00:00:00Z",
    ...more,
});

describe("Feature: a project's chats in the sidebar", () => {
    let sidebar: UaiCopilotWorkspaceSidebarContext;
    let host: UmbElementControllerHost;
    let hub: FakeHub;
    let server: ReturnType<typeof chat>[];
    /** What the all-chats read answers; defaults to everything. */
    let listed: (() => ReturnType<typeof chat>[]) | undefined;

    const settle = () => vi.advanceTimersByTimeAsync(10);
    const project = async () => (await firstValueFrom(sidebar.projects))[0];
    const ids = async () => (await project()).conversations.map((c) => c.id);
    const pageReads = () => api.conversations.mock.calls.map((c) => c[0]).filter((f) => f.projectId);
    const changed = async () => {
        hub.events.next({ type: "conversationChanged", conversationId: "c1", change: "title" });
        await settle();
    };

    const create = async (path = "/") => {
        window.history.pushState({}, "", path);
        const element = document.createElement("div");
        document.body.appendChild(element);
        host = new UmbElementControllerHost(element);
        new UmbContextProviderController(host, UAI_COPILOT_WORKSPACE_HUB_CONTEXT, {
            connection: hub,
            addWatcher: () => () => {},
            getHostElement: () => undefined,
        } as never);
        sidebar = new UaiCopilotWorkspaceSidebarContext(host);
        host.hostConnected();
        await settle();
    };

    beforeEach(() => {
        vi.useFakeTimers();
        const stored = new Map<string, string>();
        vi.stubGlobal("localStorage", {
            getItem: (key: string) => stored.get(key) ?? null,
            setItem: (key: string, value: string) => void stored.set(key, value),
        });
        hub = new FakeHub();
        server = Array.from({ length: 25 }, (_, i) => chat(i + 1));
        listed = undefined;
        api.conversations.mockReset().mockImplementation(async (filter: { projectId?: string; take?: number }) => {
            const rows = filter.projectId
                ? server.filter((c) => c.projectId === filter.projectId)
                : (listed?.() ?? server);
            return { data: { items: rows.slice(0, filter.take ?? 200), total: rows.length } };
        });
        api.byId.mockReset().mockImplementation(async (id: string) => ({ data: server.find((c) => c.id === id) }));
        api.projects.mockReset().mockResolvedValue({ data: { items: [{ id: "p1", name: "One" }] } });
    });

    afterEach(() => {
        host?.getHostElement().remove();
        host?.destroy();
        vi.unstubAllGlobals();
        window.history.pushState({}, "", "/");
        vi.useRealTimers();
    });

    const expand = async () => {
        sidebar.toggleProject("p1");
        await settle();
    };

    describe("Scenario: paging", () => {
        it("reads nothing for a project that isn't expanded", async () => {
            await create();
            expect(pageReads()).toEqual([]);
        });

        it("shows the 10 most recently active once expanded", async () => {
            await create();
            await expand();
            expect(await ids()).toEqual(server.slice(0, 10).map((c) => c.id));
        });

        it("offers more while there are more", async () => {
            await create();
            await expand();
            expect((await project()).hasMore).toBe(true);
        });

        it("adds 10 at a time", async () => {
            await create();
            await expand();
            sidebar.loadMore("p1");
            await settle();
            expect((await ids()).length).toBe(20);
        });

        it("offers no more at the end", async () => {
            await create();
            await expand();
            sidebar.loadMore("p1");
            sidebar.loadMore("p1");
            await settle();
            expect([(await ids()).length, (await project()).hasMore]).toEqual([25, false]);
        });

        it("keeps the loaded pages when the hub reconnects", async () => {
            await create();
            await expand();
            sidebar.loadMore("p1");
            await settle();
            hub.connected.next(false);
            hub.connected.next(true);
            await settle();
            expect([(await project()).isOpen, (await ids()).length]).toEqual([true, 20]);
        });

        it("still shows 10 beside a pinned chat", async () => {
            server[2] = chat(3, { isPinned: true });
            await create();
            await expand();
            expect((await ids()).length).toBe(10);
        });

        it("lists a pinned chat while the project is closed", async () => {
            server[2] = chat(3, { isPinned: true });
            await create();
            expect((await firstValueFrom(sidebar.pinned)).map((c) => c.id)).toEqual(["c3"]);
        });

        it("remembers what is expanded", async () => {
            localStorage.setItem("uai-cw-expanded-projects", '["p1"]');
            await create();
            expect((await ids()).length).toBe(10);
        });
    });

    describe("Scenario: the open chat", () => {
        it("shows even when not among those loaded", async () => {
            listed = () => server.slice(0, 5);
            await create("/section/copilot-workspace/conversation/c22");
            expect((await ids()).at(-1)).toBe("c22");
        });

        it("opens its project", async () => {
            await create("/section/copilot-workspace/conversation/c22");
            expect((await project()).isOpen).toBe(true);
        });

        it("is listed once when it is among those loaded", async () => {
            await create("/section/copilot-workspace/conversation/c2");
            expect((await ids()).filter((id) => id === "c2")).toHaveLength(1);
        });

        it("is listed once when its page is loaded later", async () => {
            await create("/section/copilot-workspace/conversation/c12");
            sidebar.loadMore("p1");
            await settle();
            expect((await ids()).filter((id) => id === "c12")).toHaveLength(1);
        });
    });

    describe("Scenario: a chat moves up while someone is in the list", () => {
        const moveUp = () => {
            server = [chat(5, { lastMessageAt: "2026-02-01T00:00:00Z" }), ...server.filter((c) => c.id !== "c5")];
        };
        let held: boolean;
        const inList = async () => {
            held = false;
            await create();
            sidebar.addHolder(() => held);
            await expand();
            held = true;
        };

        it("keeps the order", async () => {
            await inList();
            const before = await ids();
            moveUp();
            await changed();
            expect(await ids()).toEqual(before);
        });

        it("applies the new order once they leave", async () => {
            await inList();
            moveUp();
            await changed();
            held = false;
            sidebar.applyOrder();
            expect((await ids())[0]).toBe("c5");
        });

        it("adds a new chat at the end", async () => {
            await inList();
            server = [chat(0), ...server];
            await changed();
            expect((await ids())[0]).toBe("c1");
            expect(await ids()).toContain("c0");
        });

        it("still drops a chat that has gone", async () => {
            await inList();
            server = server.filter((c) => c.id !== "c3");
            await changed();
            expect(await ids()).not.toContain("c3");
        });
    });

    const recentIds = async () => (await firstValueFrom(sidebar.recent)).map((c) => c.id);
    const pinnedIds = async () => (await firstValueFrom(sidebar.pinned)).map((c) => c.id);
    const openLoose = async (more: object) => {
        api.byId.mockResolvedValue({ data: chat(99, { projectId: null, ...more }) });
        await create("/section/copilot-workspace/conversation/c99");
    };

    describe("Scenario: the open chat belongs elsewhere", () => {
        it.each([false, true])(
            "keeps a chat shared directly out of Recent and Pinned (pinned %s)",
            async (isPinned) => {
                await openLoose({ access: "Collaborator", isPinned });
                expect([...(await recentIds()), ...(await pinnedIds())]).not.toContain("c99");
            },
        );

        it("lists the user's own chat that no read returned", async () => {
            await openLoose({ access: "Owner" });
            expect(await recentIds()).toContain("c99");
        });
    });

    describe("Scenario: a pinned chat that isn't among the latest", () => {
        beforeEach(() => {
            server[6] = chat(7, { isPinned: true });
            listed = () => server.slice(0, 5);
        });

        it("stays under its project, as Pinned doesn't have it", async () => {
            await create();
            await expand();
            expect([(await ids()).includes("c7"), (await ids()).length]).toEqual([true, 10]);
        });

        it("leaves 10 under the project once it is open and so in Pinned", async () => {
            await create("/section/copilot-workspace/conversation/c7");
            await expand();
            expect([await pinnedIds(), (await ids()).length]).toEqual([["c7"], 10]);
        });
    });

    describe("Scenario: reading the open chat again", () => {
        const openOld = async () => {
            listed = () => server.slice(0, 5);
            await create("/section/copilot-workspace/conversation/c22");
        };

        it.each([
            ["fails", 500, true],
            ["says it is gone", 404, false],
        ])("keeps it unless the read %s", async (_, status, kept) => {
            await openOld();
            api.byId.mockResolvedValue({ error: { status } });
            await changed();
            expect((await ids()).includes("c22")).toBe(kept);
        });

        it("ignores an older read that answers after a newer one", async () => {
            await openOld();
            let answer!: (value: unknown) => void;
            api.byId.mockReturnValueOnce(new Promise((resolve) => (answer = resolve)));
            await changed();
            api.byId.mockResolvedValue({ data: chat(22, { title: "New" }) });
            await changed();

            answer({ data: chat(22, { title: "Old" }) });
            await settle();

            expect(((await project()).conversations.at(-1) as { title?: string }).title).toBe("New");
        });
    });

    describe("Scenario: the first page can't be read", () => {
        const failing = async () => {
            const answer = api.conversations.getMockImplementation()!;
            api.conversations.mockImplementation(async (filter) =>
                filter.projectId ? { error: { status: 500 } } : answer(filter),
            );
            await create();
            await expand();
            return () => api.conversations.mockImplementation(answer);
        };

        it("says it failed", async () => {
            await failing();
            expect((await project()).hasFailed).toBe(true);
        });

        it("reads it again on retry", async () => {
            const recover = await failing();
            recover();
            sidebar.retry("p1");
            await settle();
            expect([(await project()).hasFailed, (await ids()).length]).toEqual([false, 10]);
        });
    });

    describe("Scenario: a new chat arrives in a full list while someone is in it", () => {
        let held: boolean;
        beforeEach(() => (held = false));

        const inFullProject = async () => {
            await create();
            sidebar.addHolder(() => held);
            await expand();
            held = true;
        };
        const arrive = async () => {
            server = [chat(0), ...server];
            await changed();
        };

        it("keeps the bottom row and adds the new one after it", async () => {
            await inFullProject();
            const before = await ids();
            await arrive();
            expect(await ids()).toEqual([...before, "c0"]);
        });

        it("keeps it through further arrivals", async () => {
            await inFullProject();
            await arrive();
            server = [chat(-1), ...server];
            await changed();
            expect((await ids()).slice(9)).toEqual(["c10", "c0", "c-1"]);
        });

        it("still drops a chat that has gone", async () => {
            await inFullProject();
            server = server.filter((c) => c.id !== "c10");
            await changed();
            expect(await ids()).not.toContain("c10");
        });

        it("goes back to a page of 10 once they leave", async () => {
            await inFullProject();
            await arrive();
            held = false;
            sidebar.applyOrder();
            expect([(await ids()).length, (await ids())[0], (await ids()).includes("c10")]).toEqual([10, "c0", false]);
        });

        it("keeps the bottom row of Recent too, at its 200", async () => {
            server = Array.from({ length: 200 }, (_, i) => chat(i + 1, { projectId: null }));
            await create();
            sidebar.addHolder(() => held);
            held = true;
            server = [chat(0, { projectId: null }), ...server];
            await changed();
            expect((await recentIds()).slice(198)).toEqual(["c199", "c200", "c0"]);
        });
        describe("Scenario: rows that weren't on screen, while someone is in the list", () => {
            let held: boolean;
            beforeEach(() => (held = false));

            const inList = async () => {
                await create();
                sidebar.addHolder(() => held);
                held = true;
            };
            const search = async (term: string) => {
                sidebar.setSearch(term);
                await settle();
            };
            /** The all-chats and page reads match the search on ids ending in "0". */
            const searchable = () => {
                const answer = api.conversations.getMockImplementation()!;
                api.conversations.mockImplementation(async (filter: { search?: string }) => {
                    if (!filter.search) return answer(filter);
                    const items = server.filter((c) => c.id.endsWith(filter.search!));
                    return { data: { items, total: items.length } };
                });
            };

            it("shows 10 of a project expanded then", async () => {
                await inList();
                await expand();
                expect(await ids()).toEqual(server.slice(0, 10).map((c) => c.id));
            });

            it("shows 10 of one collapsed and expanded again", async () => {
                await inList();
                await expand();
                await expand();
                await changed();
                await expand();
                expect(await ids()).toEqual(server.slice(0, 10).map((c) => c.id));
            });

            it("shows 10 of a project once a search is cleared", async () => {
                searchable();
                await inList();
                await expand();
                await search("0");
                await search("");
                expect(await ids()).toEqual(server.slice(0, 10).map((c) => c.id));
            });

            it("lists only the matches of a new search, in their own order", async () => {
                searchable();
                await inList();
                await expand();
                await search("0");
                expect(await ids()).toEqual(["c10", "c20"]);
            });

            it("puts Recent and Pinned in the server's order once a search is cleared", async () => {
                server = Array.from({ length: 12 }, (_, i) => chat(i + 1, { projectId: null, isPinned: i > 8 }));
                searchable();
                await inList();
                await search("2");
                await search("");
                expect([await recentIds(), await pinnedIds()]).toEqual([
                    server.slice(0, 9).map((c) => c.id),
                    ["c10", "c11", "c12"],
                ]);
            });
        });
    });
});
