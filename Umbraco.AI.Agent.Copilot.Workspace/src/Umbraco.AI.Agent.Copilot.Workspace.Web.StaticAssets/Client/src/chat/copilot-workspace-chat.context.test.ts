// The real chat context, run controller, strategy, watch and queue. Only the server is faked.
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { BehaviorSubject, firstValueFrom, of } from "@umbraco-cms/backoffice/external/rxjs";
import { UmbElementControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbContextProviderController } from "@umbraco-cms/backoffice/context-api";
import { UMB_CURRENT_USER_CONTEXT } from "@umbraco-cms/backoffice/current-user";

const api = vi.hoisted(() => ({
    requestMessages: vi.fn(),
    requestSharedView: vi.fn(),
    stream: vi.fn(),
}));

vi.mock("../conversation/repository/conversation.repository.js", () => ({
    UaiConversationRepository: class {
        requestMessages = api.requestMessages;
        requestSharedView = api.requestSharedView;
    },
}));
vi.mock("../api/sdk.gen.js", () => ({ StreamService: { streamAgentAGUI: api.stream } }));
vi.mock("./workspace-agent.repository.js", async () => {
    const { of } = await import("@umbraco-cms/backoffice/external/rxjs");
    return {
        UaiWorkspaceAgentRepository: class {
            agentItems$ = of([
                { id: "a1", name: "Writer", alias: "writer" },
                { id: "a2", name: "Editor", alias: "editor" },
            ]);
            async initialize() {}
        },
    };
});

import { UaiCopilotWorkspaceChatContext } from "./copilot-workspace-chat.context.js";
import { UAI_CONVERSATION_WORKSPACE_CONTEXT } from "../conversation/workspace/conversation-workspace.context.js";
import { UAI_COPILOT_WORKSPACE_HUB_CONTEXT } from "../hub/copilot-workspace-hub.context.js";
import { UaiCollaborativeQueue } from "../hub/collaborative-queue.controller.js";
import { FakeHub } from "../hub/fake-hub.js";
import { stashPendingFirstMessage } from "./pending-first-message.js";
import { uaiCancelExpectedLoss, uaiExpectLoss } from "../share/leave/leaving.js";

const flush = () => vi.advanceTimersByTimeAsync(10);
const stored = (id: string, content: string, extra: object = {}) => ({
    id,
    aguiMessageId: id,
    role: "user",
    contentText: content,
    contentJson: null,
    senderUserKey: "me",
    senderName: "Me",
    dateCreated: "2026-07-29T12:00:00Z",
    ...extra,
});

/** A reply stream the test drives by hand. */
function reply() {
    const events: unknown[] = [];
    let wake = () => {};
    let done = false;
    return {
        push: (event: unknown) => (events.push(event), wake()),
        finish() {
            this.push({ type: "RUN_FINISHED", threadId: "t", runId: "r" });
            done = true;
            wake();
        },
        stream: (async function* () {
            while (true) {
                while (events.length) yield events.shift();
                if (done) return;
                await new Promise<void>((resolve) => (wake = resolve));
            }
        })(),
    };
}

describe("UaiCopilotWorkspaceChatContext", () => {
    let hub: FakeHub;
    let queue: UaiCollaborativeQueue;
    let notify: ReturnType<typeof vi.fn>;
    let watchers: number;
    let replies: ReturnType<typeof reply>[];
    let conversation$: BehaviorSubject<any>;
    let target$: BehaviorSubject<any>;
    let project$: BehaviorSubject<any>;
    let context: UaiCopilotWorkspaceChatContext;
    let host: UmbElementControllerHost;

    const chat = (overrides: object = {}) => ({
        id: "c1",
        title: "Chat",
        projectId: null,
        agentIdOrAlias: "a1",
        access: "Owner",
        hasActiveShares: false,
        ...overrides,
    });
    const shared = () => chat({ hasActiveShares: true });
    const messages = async () => (await firstValueFrom(context.messages$)).map((m) => m.content);
    const sent = () => api.stream.mock.calls.map((call) => call[0].body.messages.map((m: any) => m.content));
    const loaded = () => firstValueFrom(context.historyLoaded$);
    const notified = () => notify.mock.calls.map((call) => call[0]);
    const failSend = (status: number) =>
        api.stream.mockImplementationOnce(async () => {
            throw Object.assign(new Error("boom"), { status });
        });

    async function open(conversation = chat(), id = conversation.id) {
        conversation$.next(conversation);
        target$.next({ id, isDraft: false });
        await flush();
    }

    beforeEach(() => {
        vi.useFakeTimers();
        api.requestMessages.mockReset().mockResolvedValue({ data: { items: [] } });
        api.requestSharedView.mockReset().mockResolvedValue({ data: undefined });
        replies = [];
        api.stream.mockReset().mockImplementation(async () => {
            const next = reply();
            replies.push(next);
            return { stream: next.stream };
        });

        hub = new FakeHub();
        hub.handlers.Watch = () => ({ activeRun: null, queue: [] });
        notify = vi.fn();
        watchers = 0;
        queue = new UaiCollaborativeQueue(hub, {
            sendDetached: async () => ({ outcome: "sent" }),
            notify: (notice) => notify(notice),
        });
        conversation$ = new BehaviorSubject<any>(undefined);
        target$ = new BehaviorSubject<any>({ isDraft: false });
        project$ = new BehaviorSubject<any>(undefined);

        const element = document.createElement("div");
        document.body.appendChild(element);
        host = new UmbElementControllerHost(element);
        const provide = (token: unknown, value: object) =>
            new UmbContextProviderController(
                host,
                token as never,
                { getHostElement: () => element, ...value } as never,
            );
        provide(UAI_CONVERSATION_WORKSPACE_CONTEXT, {
            target$,
            conversation$,
            project$,
            isDraft: () => false,
            refresh: async () => true,
            rename: () => {},
            setAgentIdOrAlias: vi.fn(),
        });
        provide(UAI_COPILOT_WORKSPACE_HUB_CONTEXT, {
            connection: hub,
            queue,
            currentUserKey: undefined,
            addWatcher: () => (watchers++, () => watchers--),
            notify,
        });
        provide(UMB_CURRENT_USER_CONTEXT, { unique: of("me") });
        context = new UaiCopilotWorkspaceChatContext(host);
        host.hostConnected();
    });

    afterEach(() => {
        context.destroy();
        host.destroy();
        document.body.innerHTML = "";
        vi.restoreAllMocks();
        vi.useRealTimers();
    });

    describe("losing access", () => {
        const removed = async () => {
            await open(chat({ access: "Collaborator" }));
            hub.events.next({ type: "accessRemoved", conversationId: "c1" });
            await flush();
        };

        afterEach(() => uaiCancelExpectedLoss("c1"));

        it("says so when someone else took it away", async () => {
            await removed();
            expect(notified()).toContain("uaiCopilotWorkspace_accessRemoved");
        });

        it("says nothing more to someone who just left", async () => {
            uaiExpectLoss("c1");
            await removed();
            expect(notified()).not.toContain("uaiCopilotWorkspace_accessRemoved");
        });
    });

    describe("watching", () => {
        it.each(["Owner", "Collaborator"])("watches a chat of an %s", async (access) => {
            await open(chat({ access }));
            expect(hub.named("Watch").length).toBe(1);
        });

        it("never watches for a Viewer", async () => {
            await open(chat({ access: "Viewer" }));
            expect([hub.named("Watch").length, watchers]).toEqual([0, 0]);
        });

        it("doesn't read a private chat again just because Watch completed", async () => {
            await open();
            expect(api.requestMessages).toHaveBeenCalledTimes(1);
        });

        it("reads a shared chat again after Watch", async () => {
            await open(shared());
            expect(api.requestMessages).toHaveBeenCalledTimes(2);
        });

        it("reads an owner's chat again when its project turns out to be shared", async () => {
            await open(chat({ projectId: "p1" }));
            project$.next({ id: "p1", hasActiveShares: true });
            await flush();
            expect(api.requestMessages).toHaveBeenCalledTimes(2);
        });

        it("stops watching a member lowered to Viewer and reads the chat again", async () => {
            await open(chat({ access: "Collaborator" }));
            conversation$.next(chat({ access: "Viewer" }));
            await flush();
            expect([hub.named("Unwatch").length, watchers, api.requestMessages.mock.calls.length]).toEqual([1, 0, 3]);
        });

        it("says a queued message wasn't sent when lowered to Viewer, and doesn't send it", async () => {
            const sendDetached = vi.spyOn(queue, "drop");
            await open(chat({ access: "Collaborator" }));
            await context.sendUserMessage("first");
            await context.sendUserMessage("second");
            queue.yourTurn("c1", queue.items("c1")[0].id);
            conversation$.next(chat({ access: "Viewer" }));
            await flush();
            expect([notified(), sent().length, sendDetached.mock.calls.length]).toEqual([["lost"], 1, 1]);
        });

        it("leaves no queue subscription behind after moving between chats", async () => {
            await open(shared());
            const items$ = vi.spyOn(queue, "items");
            await open(chat({ id: "c2", hasActiveShares: true }));
            await open(shared());
            items$.mockClear();
            queue.add("c1", "held");
            const own = items$.mock.calls.length;
            expect(own).toBe(1);
        });
    });

    describe("a first message whose chat can't be created", () => {
        it("is handed back to the composer with its files", async () => {
            const parts = [{ type: "text" as const, text: "hello" }];
            const returned: unknown[] = [];
            context.returnedDraft$.subscribe((draft) => returned.push(draft));
            const store = await context.getContext(UAI_CONVERSATION_WORKSPACE_CONTEXT);
            Object.assign(store!, { isDraft: () => true, commitDraft: async () => undefined });
            await flush();

            await context.sendUserMessage("hello", parts);

            expect(returned).toEqual([{ text: "hello", contentParts: parts }]);
        });
    });

    describe("sending", () => {
        it("sends at once while nothing else runs", async () => {
            await open(shared());
            await context.sendUserMessage("hello");
            await flush();
            expect(sent()).toEqual([["hello"]]);
        });

        it("queues while its own reply runs in a shared chat", async () => {
            await open(shared());
            await context.sendUserMessage("first");
            await context.sendUserMessage("second");
            expect(queue.items("c1").map((i) => i.text)).toEqual(["second"]);
        });

        it("keeps a private chat as before while its own reply runs", async () => {
            await open();
            await context.sendUserMessage("first");
            expect(await firstValueFrom(context.queue$)).toBeUndefined();
        });

        it("sends as before while the hub is down", async () => {
            hub.connected.next(false);
            await open(shared());
            queue.add("c1", "held");
            await context.sendUserMessage("hello");
            await flush();
            expect(sent()).toEqual([["hello"]]);
        });

        it("reads a shared chat again after its own reply finished", async () => {
            await open(shared());
            await context.sendUserMessage("hello");
            hub.events.next({
                type: "runStarted",
                conversationId: "c1",
                runId: "r",
                senderUserKey: "me",
                senderName: "M",
            });
            await flush();
            api.requestMessages.mockResolvedValue({ data: { items: [stored("s1", "from the store")] } });
            replies[0].finish();
            hub.events.next({ type: "runFinished", conversationId: "c1", runId: "r", failed: false });
            await flush();
            expect(await messages()).toEqual(["from the store"]);
        });

        it("takes the current user from the backoffice, without the hub's", async () => {
            api.requestMessages.mockResolvedValue({
                data: { items: [stored("s1", "hi", { senderUserKey: "other", senderName: "Sam" })] },
            });
            await open(chat({ access: "Viewer" }));
            expect((await firstValueFrom(context.messages$))[0].sender?.name).toBe("Sam");
        });
    });

    describe("while an approval request waits for the user", () => {
        const waiting = () =>
            api.requestMessages.mockResolvedValue({
                data: {
                    items: [
                        stored("s0", "pay it"),
                        {
                            id: "a1",
                            role: "assistant",
                            contentText: "",
                            contentJson: JSON.stringify({
                                role: "assistant",
                                contents: [{ $type: "functionCall", callId: "call", name: "pay", arguments: {} }],
                            }),
                            toolApprovals: [{ toolCallId: "call", status: "Waiting", userKey: "me" }],
                            dateCreated: "2026-07-29T12:00:00Z",
                        },
                    ],
                },
            });
        const queuedItems = () => hub.named("Queue").map((call) => call.args[1] as { seenRequests?: string[] });

        it("queues a message as typed after seeing the request", async () => {
            waiting();
            await open(shared());
            queue.add("c1", "held");
            await context.sendUserMessage("never mind");
            await flush();
            expect(queuedItems().at(-1)?.seenRequests).toEqual(["call"]);
        });

        it("keeps that on a message refused because another reply runs", async () => {
            waiting();
            await open(shared());
            failSend(409);
            await context.sendUserMessage("never mind");
            await flush();
            expect(queuedItems().at(-1)?.seenRequests).toEqual(["call"]);
        });

        it("doesn't mark a message while nothing waits", async () => {
            await open(shared());
            queue.add("c1", "held");
            await context.sendUserMessage("hello");
            await flush();
            expect(queuedItems().at(-1)?.seenRequests).toBeUndefined();
        });

        const thread = (status: string, callId = "new") => ({
            data: {
                items: [
                    {
                        id: "a2",
                        role: "assistant",
                        contentText: "",
                        contentJson: JSON.stringify({
                            role: "assistant",
                            contents: [{ $type: "functionCall", callId, name: "pay", arguments: {} }],
                        }),
                        toolApprovals: [{ toolCallId: callId, status, userKey: "me" }],
                        dateCreated: "2026-07-29T12:00:00Z",
                    },
                ],
            },
        });

        it("keeps a held message when its own reply pauses for an approval", async () => {
            await open(shared());
            await context.sendUserMessage("pay it");
            await context.sendUserMessage("then this");
            const id = queue.items("c1")[0].id;
            api.requestMessages.mockResolvedValue(thread("Waiting", "call"));
            // A turn that was on its way before the server knew of the reply.
            queue.yourTurn("c1", id);
            replies[0].push({
                type: "RUN_FINISHED",
                threadId: "t",
                runId: "r",
                outcome: {
                    type: "interrupt",
                    interrupts: [{ id: "approval:call", reason: "human_approval", toolCallId: "call" }],
                },
            });
            await flush();
            queue.yourTurn("c1", id);
            await flush();
            expect(sent()).toHaveLength(1);
        });

        const asks = async (callId: string) => {
            replies.at(-1)!.push({
                type: "RUN_FINISHED",
                threadId: "t",
                runId: "r",
                outcome: {
                    type: "interrupt",
                    interrupts: [{ id: `approval:${callId}`, reason: "human_approval", toolCallId: callId }],
                },
            });
            await flush();
        };
        it("doesn't count a request the user's own later message cancelled as still shown", async () => {
            waiting();
            await open(shared());
            await context.sendUserMessage("do something else");
            await context.sendUserMessage("and this");
            await flush();
            expect(queuedItems().at(-1)?.seenRequests).toBeUndefined();
        });

        it("says which request a message saw, not one that was cancelled before", async () => {
            waiting();
            await open(shared());
            await context.sendUserMessage("do something else");
            await asks("new");
            queue.add("c1", "held");
            await context.sendUserMessage("never mind");
            await flush();
            expect(queuedItems().at(-1)?.seenRequests).toEqual(["new"]);
        });

        // The card's request and a message waiting behind it.
        const askedWithOneWaiting = async () => {
            await open(shared());
            await context.sendUserMessage("pay it");
            await context.sendUserMessage("then this");
            await asks("new");
            return queue.items("c1")[0].id;
        };

        it.each([
            ["regenerated away", { data: { items: [stored("s0", "pay it")] } }],
            ["answered in another tab", thread("Approved")],
        ])("sends the waiting message once the card's request was %s", async (_, after) => {
            const id = await askedWithOneWaiting();
            api.requestMessages.mockResolvedValue(after);
            queue.yourTurn("c1", id);
            await flush();
            expect(sent().at(-1)).toEqual(["then this"]);
        });

        // Past one page the read holds the oldest messages, so the newest request is never in it.
        it("keeps the card when only part of the chat was read", async () => {
            const id = await askedWithOneWaiting();
            api.requestMessages.mockResolvedValue({ data: { total: 501, items: [stored("s0", "pay it")] } });
            queue.yourTurn("c1", id);
            await flush();
            let card: unknown;
            context.hitlInterrupt$.subscribe((value) => (card = value));
            expect([sent().length, !!card]).toEqual([1, true]);
        });

        it("keeps the waiting message while the card's request still waits", async () => {
            const id = await askedWithOneWaiting();
            api.requestMessages.mockResolvedValue(thread("Waiting"));
            queue.yourTurn("c1", id);
            await flush();
            expect([sent().length, queue.items("c1").map((i) => i.text)]).toEqual([1, ["then this"]]);
        });
    });

    describe("agent picker", () => {
        it("is read-only for a member", async () => {
            await open(chat({ access: "Collaborator" }));
            expect(await firstValueFrom(context.agentReadonly$)).toBe(true);
        });

        it("is not for the owner", async () => {
            await open();
            expect(await firstValueFrom(context.agentReadonly$)).toBe(false);
        });
    });

    describe("a new chat's first message when the first load fails", () => {
        const fail = () => api.requestMessages.mockResolvedValueOnce({ error: new Error("down") });
        beforeEach(() => stashPendingFirstMessage("c1", { content: "my first" }));

        it("is replayed once a reload recovers", async () => {
            fail();
            await open();
            await flush();
            expect(sent()).toEqual([["my first"]]);
        });

        it("says it is waiting", async () => {
            hub.connected.next(false);
            fail();
            await open();
            expect(notified()).toContain("uaiCopilotWorkspace_firstMessageWaiting");
        });

        it("is replayed after a reconnect", async () => {
            hub.connected.next(false);
            fail();
            await open();
            hub.connected.next(true);
            await flush();
            expect(sent()).toEqual([["my first"]]);
        });

        it("says so when the user leaves before it could be sent", async () => {
            hub.connected.next(false);
            fail();
            await open();
            await open(chat({ id: "c2" }));
            expect(notified()).toContain("uaiCopilotWorkspace_firstMessageLost");
        });

        it("says so when the view is closed before it could be sent", async () => {
            hub.connected.next(false);
            fail();
            await open();
            context.destroy();
            expect(notified()).toContain("uaiCopilotWorkspace_firstMessageLost");
        });

        it("is sent once when the load succeeds", async () => {
            await open(shared());
            await flush();
            expect(sent()).toEqual([["my first"]]);
        });

        it("isn't sent again by a later reload", async () => {
            await open(shared());
            replies[0].finish();
            await flush();
            hub.connected.next(false);
            hub.connected.next(true);
            await flush();
            expect(sent()).toEqual([["my first"]]);
        });
    });

    describe("a first load that fails", () => {
        it("is read again in a private chat once Watch answers", async () => {
            api.requestMessages.mockResolvedValueOnce({ error: new Error("down") });
            await open();
            expect(await loaded()).toBe(true);
        });
    });
});
