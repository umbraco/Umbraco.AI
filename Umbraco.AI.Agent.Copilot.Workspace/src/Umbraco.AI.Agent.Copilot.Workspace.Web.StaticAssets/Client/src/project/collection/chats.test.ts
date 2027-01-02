// T28: the project editor's Chats tab, on the core collection.
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { firstValueFrom } from "@umbraco-cms/backoffice/external/rxjs";
import { UmbElementControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbContextProviderController } from "@umbraco-cms/backoffice/context-api";
import { UMB_ACTION_EVENT_CONTEXT } from "@umbraco-cms/backoffice/action";

const getCollection = vi.hoisted(() => vi.fn());

vi.mock("@umbraco-ai/core", () => ({
    UaiEntityActionEvent: { CREATED: "created", UPDATED: "updated", DELETED: "deleted" },
}));
vi.mock("../../conversation/repository/conversation.repository.js", () => ({
    UaiConversationRepository: class {
        requestCollection = getCollection;
    },
}));

import { UaiProjectChatsCollectionRepository } from "./chats-collection.repository.js";
import { UaiProjectChatsCollectionContext } from "./chats-collection.context.js";
import { UAI_COPILOT_WORKSPACE_HUB_CONTEXT } from "../../hub/copilot-workspace-hub.context.js";
import { FakeHub } from "../../hub/fake-hub.js";

const row = (id: string) => ({ id, projectId: "p1", title: id });

describe("Feature: a project's Chats tab", () => {
    let host: UmbElementControllerHost;

    beforeEach(() => {
        vi.useFakeTimers();
        const element = document.createElement("div");
        document.body.appendChild(element);
        host = new UmbElementControllerHost(element);
        getCollection.mockReset().mockResolvedValue({ data: { items: [row("a"), row("b")], total: 2 } });
    });

    afterEach(() => {
        host.getHostElement().remove();
        host.destroy();
        vi.useRealTimers();
    });

    describe("Scenario: reading a page", () => {
        const request = (filter: object) => new UaiProjectChatsCollectionRepository(host).requestCollection(filter);

        it("lists nothing without a project, rather than every chat", async () => {
            const { data } = await request({});
            expect([data?.total, getCollection.mock.calls.length]).toEqual([0, 0]);
        });

        it("sends the filter and order as the server names them", async () => {
            await request({
                projectId: "p1",
                filter: "q",
                startedByMe: true,
                orderBy: "created",
                orderDirection: "asc",
                skip: 50,
                take: 50,
            });
            expect(getCollection).toHaveBeenCalledWith({
                projectId: "p1",
                filter: "q",
                startedByMe: true,
                orderBy: "Created",
                orderDirection: "Ascending",
                skip: 50,
                take: 50,
            });
        });

        it("starts with the last activity first", async () => {
            await request({ projectId: "p1" });
            expect(getCollection.mock.calls[0][0]).toMatchObject({
                orderBy: "LastActivity",
                orderDirection: "Descending",
            });
        });

        it("marks rows as chats", async () => {
            const { data } = await request({ projectId: "p1" });
            expect(data?.items[0]).toMatchObject({ unique: "a", entityType: "uai:copilot-workspace-conversation" });
        });
    });

    describe("Scenario: the list on screen", () => {
        let context: UaiProjectChatsCollectionContext;
        let hub: FakeHub;
        let held: boolean;
        let actions: EventTarget & { getHostElement: () => undefined };
        const settle = () => vi.advanceTimersByTimeAsync(500);
        const ids = async () => (await firstValueFrom(context.items)).map((c) => c.unique);
        const filter = () => getCollection.mock.calls.at(-1)![0];
        const moveUp = async () => {
            getCollection.mockResolvedValue({ data: { items: [row("b"), row("a")], total: 2 } });
            hub.events.next({ type: "conversationChanged", conversationId: "b", change: "title" });
            await settle();
        };

        beforeEach(async () => {
            held = false;
            hub = new FakeHub();
            actions = Object.assign(new EventTarget(), { getHostElement: () => undefined });
            new UmbContextProviderController(host, UMB_ACTION_EVENT_CONTEXT, actions as never);
            new UmbContextProviderController(host, UAI_COPILOT_WORKSPACE_HUB_CONTEXT, {
                connection: hub,
                getHostElement: () => undefined,
            } as never);
            context = new UaiProjectChatsCollectionContext(host);
            (context as unknown as { _repository: unknown })._repository = new UaiProjectChatsCollectionRepository(
                host,
            );
            (context as unknown as { _init: Promise<void> })._init = Promise.resolve();
            context.holdWhile(() => held);
            host.hostConnected();
            context.setFilter({ projectId: "p1" });
            await settle();
        });

        it("keeps the order while someone is in it", async () => {
            held = true;
            await moveUp();
            expect(await ids()).toEqual(["a", "b"]);
        });

        it("applies the new order once they leave", async () => {
            held = true;
            await moveUp();
            held = false;
            context.applyOrder();
            expect(await ids()).toEqual(["b", "a"]);
        });

        it("takes the server's order when the user sorts, though they are in the list", async () => {
            held = true;
            getCollection.mockResolvedValue({ data: { items: [row("b"), row("a")], total: 2 } });
            context.setFilter({ orderBy: "name", orderDirection: "asc" });
            await settle();
            expect(await ids()).toEqual(["b", "a"]);
        });

        it("stays on the page it is on when the list changes elsewhere", async () => {
            getCollection.mockResolvedValue({ data: { items: [row("c")], total: 120 } });
            context.setFilter({ projectId: "p1" });
            await settle();
            context.pagination.setCurrentPageNumber(2);
            await settle();
            getCollection.mockClear();
            hub.events.next({ type: "conversationChanged", conversationId: "c", change: "title" });
            await settle();
            // Still page 2: the read reaches its end, taking in the rows before it.
            expect([context.pagination.getCurrentPageNumber(), filter().skip, filter().take]).toEqual([2, 0, 150]);
        });

        it("goes back to the first page on a new search", async () => {
            getCollection.mockResolvedValue({ data: { items: [row("c")], total: 120 } });
            context.setFilter({ projectId: "p1" });
            await settle();
            context.pagination.setCurrentPageNumber(2);
            await settle();
            context.setFilter({ filter: "c" });
            await settle();
            expect([filter().skip, context.pagination.getCurrentPageNumber()]).toEqual([0, 1]);
        });

        it.each([
            { type: "projectChanged", projectId: "p1", change: "conversationAdded" },
            { type: "conversationChanged", conversationId: "x", change: "project" },
            { type: "accessRemoved", conversationId: "a", projectId: null },
        ] as const)("reads again on $type $change", async (event) => {
            getCollection.mockClear();
            hub.events.next(event);
            await settle();
            expect(getCollection).toHaveBeenCalledTimes(1);
        });

        it.each([
            { type: "projectChanged", projectId: "other", change: "conversationAdded" },
            { type: "conversationChanged", conversationId: "a", change: "attachments" },
        ] as const)("does not read again on $type $change", async (event) => {
            getCollection.mockClear();
            hub.events.next(event);
            await settle();
            expect(getCollection).not.toHaveBeenCalled();
        });

        it("reads again when the hub reconnects", async () => {
            getCollection.mockClear();
            hub.connected.next(false);
            hub.connected.next(true);
            await settle();
            expect(getCollection).toHaveBeenCalledTimes(1);
        });

        it("reads again after a row's own action", async () => {
            getCollection.mockClear();
            actions.dispatchEvent(
                Object.assign(new Event("deleted"), { getEntityType: () => "uai:copilot-workspace-conversation" }),
            );
            await settle();
            expect(getCollection).toHaveBeenCalledTimes(1);
        });

        describe("when the page is full", () => {
            let server: ReturnType<typeof row>[];
            const many = Array.from({ length: 60 }, (_, i) => row(`r${i + 1}`));
            const change = async (next: ReturnType<typeof row>[]) => {
                server = next;
                hub.events.next({ type: "conversationChanged", conversationId: "x", change: "title" });
                await settle();
            };

            beforeEach(async () => {
                server = many;
                getCollection.mockImplementation(async ({ skip = 0, take = 50 }) => ({
                    data: { items: server.slice(skip, skip + take), total: server.length },
                }));
                await change(many);
                held = true;
            });

            it("keeps the bottom row and adds a new chat after it", async () => {
                await change([row("new"), ...many]);
                expect((await ids()).slice(48)).toEqual(["r49", "r50", "new"]);
            });

            it("keeps a row that moved up to the page before", async () => {
                context.pagination.setCurrentPageNumber(2);
                await settle();
                await change([row("r55"), ...many.filter((r) => r.id !== "r55")]);
                expect((await ids()).slice(0, 6)).toEqual(["r51", "r52", "r53", "r54", "r55", "r56"]);
            });

            it("still drops a row that has gone", async () => {
                await change(many.filter((r) => r.id !== "r50"));
                expect(await ids()).not.toContain("r50");
            });

            it("goes back to a page of 50 once they leave", async () => {
                await change([row("new"), ...many]);
                held = false;
                context.applyOrder();
                expect([(await ids()).length, (await ids())[0], (await ids()).at(-1)]).toEqual([50, "new", "r49"]);
            });

            it("ignores a read still in flight when the user sorts", async () => {
                let answer!: (value: unknown) => void;
                getCollection.mockReturnValueOnce(new Promise((resolve) => (answer = resolve)));
                hub.events.next({ type: "conversationChanged", conversationId: "x", change: "title" });
                await settle();
                server = [...many].reverse();
                context.setFilter({ orderBy: "name" });
                answer({ data: { items: many.slice(0, 50), total: 60 } });
                await settle();
                expect((await ids())[0]).toBe("r60");
            });
        });
    });
});
