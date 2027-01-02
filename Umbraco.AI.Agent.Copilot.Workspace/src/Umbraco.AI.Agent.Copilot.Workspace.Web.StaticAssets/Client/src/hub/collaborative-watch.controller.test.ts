import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { UaiCollaborativeWatch, type UaiWatchedChat } from "./collaborative-watch.controller.js";
import { UaiCollaborativeQueue } from "./collaborative-queue.controller.js";
import { FakeHub } from "./fake-hub.js";

const CHAT = "chat-1";
const PROJECT = "project-1";
const ME = "me";

describe("UaiCollaborativeWatch", () => {
    let hub: FakeHub;
    let log: string[];
    let running: boolean;
    let readable: boolean;
    let typing: string[];
    let shared: boolean;
    let loaded: boolean;
    let watch: UaiCollaborativeWatch;
    let chat: UaiWatchedChat;

    const flush = () => vi.advanceTimersByTimeAsync(0);
    const names = () => typing;
    const run = (runId = "run-1", senderUserKey = "sam") =>
        hub.events.next({ type: "runStarted", conversationId: CHAT, runId, senderUserKey, senderName: "Sam" });
    const agui = (seq: number, runId = "run-1") =>
        hub.events.next({ type: "aguiEvent", conversationId: CHAT, runId, seq, event: `e${seq}` });
    const finished = (runId = "run-1", failed = false) =>
        hub.events.next({ type: "runFinished", conversationId: CHAT, runId, failed });
    const open = async () => {
        watch.open(CHAT, PROJECT, Promise.resolve());
        await flush();
    };

    beforeEach(() => {
        vi.useFakeTimers();
        hub = new FakeHub();
        hub.handlers.Watch = () => {
            log.push("watch");
            return { activeRun: null, queue: [] };
        };
        log = [];
        running = false;
        readable = true;
        shared = true;
        loaded = true;
        chat = {
            get isRunning() {
                return running;
            },
            get isShared() {
                return shared;
            },
            get isLoaded() {
                return loaded;
            },
            reload: async () => void log.push("reload"),
            observeRun: (name) => {
                if (running) return undefined;
                log.push(`observe ${name}`);
                return {
                    add: (m) =>
                        void log.push(
                            `add ${m.id} ${m.content} ${m.sender?.name ?? "me"} ${m.contentParts?.length ?? 0}`,
                        ),
                    apply: (event) => void log.push(`apply ${event}`),
                    gap: () => void log.push("gap"),
                    end: (options) => void log.push(`end ${options?.failed ?? ""}`.trim()),
                };
            },
            refresh: async () => {
                log.push("refresh");
                return readable;
            },
            lostAccess: () => void log.push("lost"),
        };
        const queue = new UaiCollaborativeQueue(hub, {
            sendDetached: async () => ({ outcome: "sent" }),
            notify: () => {},
        });
        watch = new UaiCollaborativeWatch(hub, queue, chat, () => ME);
        watch.typingNames$.subscribe((names) => (typing = names));
    });

    afterEach(() => {
        watch.destroy();
        vi.useRealTimers();
    });

    describe("when to read the chat again", () => {
        const reconnect = async () => {
            hub.connected.next(false);
            hub.connected.next(true);
            await flush();
        };
        const ownRun = async (failed: boolean) => {
            await open();
            log.length = 0;
            watch.ownRunStarted();
            run("run-1", ME);
            finished("run-1", failed);
            await flush();
        };

        it("leaves a private chat alone when Watch and a reconnect complete", async () => {
            shared = false;
            await open();
            await reconnect();
            expect(log).not.toContain("reload");
        });

        it("reads a chat that turns out to be shared after Watch, once", async () => {
            shared = false;
            await open();
            shared = true;
            await open();
            await open();
            expect(log.filter((l) => l === "reload")).toHaveLength(1);
        });

        it("doesn't read a chat that stays private when it is opened again", async () => {
            shared = false;
            await open();
            await open();
            expect(log).not.toContain("reload");
        });

        it("reads a private chat that never loaded", async () => {
            shared = false;
            loaded = false;
            await open();
            expect(log).toContain("reload");
        });

        it("reads a private chat whose reply was being shown when the connection dropped", async () => {
            shared = false;
            await open();
            run();
            log.length = 0;
            await reconnect();
            expect(log).toContain("reload");
        });

        it("reads a private chat with a reply running elsewhere", async () => {
            shared = false;
            hub.handlers.Watch = () => ({
                activeRun: { runId: "run-1", senderUserKey: "sam", senderName: "Sam" },
                queue: [],
            });
            await open();
            expect(log).toContain("reload");
        });

        it("reads a shared chat after this tab's own reply", async () => {
            await ownRun(false);
            expect(log).toEqual(["reload"]);
        });

        it("doesn't after this tab's own reply failed", async () => {
            await ownRun(true);
            expect(log).toEqual([]);
        });

        it("doesn't after this tab's own reply in a private chat", async () => {
            shared = false;
            await ownRun(false);
            expect(log).toEqual([]);
        });
    });

    it("watches before it reloads", async () => {
        await open();
        expect(log).toEqual(["watch", "reload"]);
    });

    it("reloads only after the first load is done", async () => {
        let done!: () => void;
        watch.open(CHAT, PROJECT, new Promise<void>((resolve) => (done = resolve)));
        await flush();
        expect(log).toEqual(["watch"]);
        done();
        await flush();
        expect(log).toEqual(["watch", "reload"]);
    });

    const userMessage = (senderUserKey = "sam", attachmentNames: string[] = []) =>
        hub.events.next({
            type: "userMessage",
            conversationId: CHAT,
            runId: "run-1",
            senderUserKey,
            senderName: "Sam",
            messageId: "u1",
            text: "hi",
            attachmentNames,
        });

    it("shows a sender's message with the names of their files", async () => {
        await open();
        run();
        await flush();
        userMessage("sam", ["a.pdf"]);
        expect(log.at(-1)).toBe("add u1 hi Sam 2");
    });

    it("shows this user's message from another tab as their own", async () => {
        await open();
        run("run-1", ME);
        await flush();
        userMessage(ME);
        expect(log.at(-1)).toBe("add u1 hi me 0");
    });

    it("doesn't add the message of this tab's own run", async () => {
        await open();
        watch.ownRunStarted();
        run("run-1", ME);
        userMessage(ME);
        await flush();
        expect(log.filter((l) => l.startsWith("add"))).toEqual([]);
    });

    it("shows the message of a reply already running", async () => {
        hub.handlers.Watch = () => ({
            activeRun: {
                runId: "run-1",
                senderUserKey: "sam",
                senderName: "Sam",
                messages: [{ messageId: "u1", text: "hi", attachmentNames: [] }],
            },
            queue: [],
        });
        await open();
        expect(log).toContain("add u1 hi Sam 0");
    });

    describe("a typist who has sent", () => {
        const typing = () => hub.events.next({ type: "typing", conversationId: CHAT, userKey: "sam", userName: "Sam" });
        const queued = (...ids: string[]) =>
            hub.events.next({
                type: "queueChanged",
                conversationId: CHAT,
                queue: ids.map((id) => ({
                    id,
                    senderUserKey: "sam",
                    senderName: "Sam",
                    content: "x",
                    dateQueued: "2026-12-29T10:00:00Z",
                })),
            });

        it("is no longer shown once their message is queued", async () => {
            await open();
            typing();
            queued("q1");
            expect(names()).toEqual([]);
        });

        it("is still shown when only their older message is listed again", async () => {
            await open();
            queued("q1");
            typing();
            queued("q1");
            expect(names()).toEqual(["Sam"]);
        });
    });

    it("observes a reply already running, with a gap", async () => {
        hub.handlers.Watch = () => ({
            activeRun: { runId: "run-1", senderUserKey: "sam", senderName: "Sam" },
            queue: [],
        });
        await open();
        expect(log).toEqual(["reload", "observe Sam", "gap"]);
    });

    it("lets a message received while Watch is pending win over its result", async () => {
        let answer!: (state: unknown) => void;
        hub.handlers.Watch = () => new Promise((resolve) => (answer = resolve));
        watch.open(CHAT, PROJECT, Promise.resolve());
        await flush();
        run();
        agui(1);
        finished();
        answer({ activeRun: { runId: "run-1", senderUserKey: "sam", senderName: "Sam" }, queue: [] });
        await flush();
        expect(log).not.toContain("gap");
        expect(log.filter((l) => l.startsWith("observe"))).toEqual(["observe Sam"]);
        expect(log).toContain("apply e1");
    });

    it("follows a reply and reloads when it ends", async () => {
        await open();
        log.length = 0;
        run();
        agui(1);
        agui(2);
        finished();
        await flush();
        expect(log).toEqual(["observe Sam", "reload", "apply e1", "apply e2", "end false", "reload"]);
    });

    it("stops showing a reply after a missing event, and reloads", async () => {
        await open();
        run();
        log.length = 0;
        agui(1);
        agui(3);
        agui(4);
        await flush();
        expect(log).toEqual(["apply e1", "gap", "reload"]);
    });

    it("watches and reloads again after a reconnect", async () => {
        await open();
        run();
        log.length = 0;
        hub.connected.next(false);
        hub.connected.next(true);
        await flush();
        expect(log).toEqual(["end", "watch", "reload"]);
    });

    it("loads without the hub and asks for a connection", async () => {
        hub.connected.next(false);
        await open();
        expect(hub.wanted).toBeGreaterThan(0);
        expect(log).toEqual([]);
        hub.connected.next(true);
        await flush();
        expect(log).toEqual(["watch", "reload"]);
    });

    it("ignores the run this tab started", async () => {
        await open();
        log.length = 0;
        watch.ownRunStarted();
        run("mine", ME);
        agui(1, "mine");
        finished("mine");
        await flush();
        // Only the read after it: nothing is observed.
        expect(log).toEqual(["reload"]);
    });

    it("shows a reply started from the user's other tab", async () => {
        await open();
        log.length = 0;
        run("other-tab", ME);
        await flush();
        expect(log).toContain("observe Sam");
    });

    it("reloads once idle when a reply ran while this chat was busy", async () => {
        await open();
        running = true;
        run();
        finished();
        await flush();
        log.length = 0;
        running = false;
        watch.chatIdle();
        await flush();
        expect(log).toEqual(["reload"]);
    });

    it("reloads once idle when a reply ended while this chat was busy", async () => {
        await open();
        log.length = 0;
        running = true;
        finished("missed");
        await flush();
        running = false;
        watch.chatIdle();
        await flush();
        expect(log).toEqual(["reload"]);
    });

    it("shows who is typing for six seconds after the last signal", async () => {
        await open();
        hub.events.next({ type: "typing", conversationId: CHAT, userKey: "sam", userName: "Sam" });
        await vi.advanceTimersByTimeAsync(5000);
        hub.events.next({ type: "typing", conversationId: CHAT, userKey: "sam", userName: "Sam" });
        await vi.advanceTimersByTimeAsync(5000);
        expect(typing).toEqual(["Sam"]);
        await vi.advanceTimersByTimeAsync(1001);
        expect(typing).toEqual([]);
    });

    it("sends typing at most once a second", async () => {
        await open();
        watch.userTyping();
        watch.userTyping();
        await vi.advanceTimersByTimeAsync(1001);
        watch.userTyping();
        expect(hub.named("Typing")).toHaveLength(2);
    });

    it("re-reads the chat when it changes", async () => {
        await open();
        log.length = 0;
        hub.events.next({ type: "conversationChanged", conversationId: CHAT, change: "attachments" });
        await flush();
        expect(log).toEqual(["refresh"]);
    });

    it("closes the chat when access to it is removed", async () => {
        await open();
        log.length = 0;
        hub.events.next({ type: "accessRemoved", conversationId: CHAT });
        await flush();
        expect(log).toEqual(["lost"]);
        expect(hub.named("Unwatch")).toHaveLength(1);
    });

    it("re-reads first when access to the project is removed, and stays when the chat is still readable", async () => {
        await open();
        log.length = 0;
        hub.events.next({ type: "accessRemoved", projectId: PROJECT });
        await flush();
        expect(log).toEqual(["refresh"]);
    });

    it("closes the chat when it is no longer readable after the project is removed", async () => {
        await open();
        readable = false;
        log.length = 0;
        hub.events.next({ type: "accessRemoved", projectId: PROJECT });
        await flush();
        expect(log).toEqual(["refresh", "lost"]);
    });

    it("unwatches when it closes, as when lowered to Viewer", async () => {
        await open();
        watch.close();
        log.length = 0;
        run();
        await flush();
        expect(hub.named("Unwatch")).toHaveLength(1);
        expect(log).toEqual([]);
    });
});
