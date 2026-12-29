import { afterEach, beforeAll, describe, expect, it, vi } from "vitest";
import { BehaviorSubject, of, Subject } from "rxjs";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import { umbLocalizationRegistry } from "@umbraco-cms/backoffice/localization";
import { manifests as localizations } from "../../lang/manifests.js";
import { UAI_CHAT_CONTEXT, type UaiChatContextApi } from "../context.js";
import type { UaiChatMessage, UaiQueuedDraft, UaiQueuedMessage, UaiToolApproval } from "../types/index.js";
import { manifests as approvalManifests } from "../manifests/approval.manifests.js";
import "./approval-base.element.js";
import "./message.element.js";
import "./queued-message.element.js";
import "./typing-indicator.element.js";
import "./input.element.js";
import "./chat.element.js";
import type { UaiChatElement } from "./chat.element.js";

beforeAll(async () => {
    HTMLElement.prototype.attachInternals ??= function () {
        return { setValidity: vi.fn(), setFormValue: vi.fn(), form: null } as unknown as ElementInternals;
    };
    umbExtensionsRegistry.registerMany([...localizations, ...approvalManifests] as never);
    umbLocalizationRegistry.loadLanguage("en");
    // The strings load asynchronously: wait until one renders.
    const probe = await mount("uai-typing-indicator", { names: ["Sam"] });
    await vi.waitFor(() => expect(textOf(probe)).toBe("Sam is typing…"));
    probe.remove();
});

afterEach(() => document.body.replaceChildren());

async function mount<T extends HTMLElement>(tag: string, props: Record<string, unknown>, parent = document.body) {
    const element = document.createElement(tag) as T;
    Object.assign(element, props);
    parent.appendChild(element);
    await (element as unknown as { updateComplete: Promise<unknown> }).updateComplete;
    return element;
}

const root = (element: Element) => element.shadowRoot!;
const textOf = (element: Element) => root(element).textContent!.replace(/\s+/g, " ").trim();
const at = new Date();
// uui-button's own click() needs DOM classes the test environment lacks.
const press = (button: Element) => button.dispatchEvent(new MouseEvent("click"));

describe("A message with a sender", () => {
    const message = (isCurrentUser: boolean, name = "Priya Shah"): UaiChatMessage => ({
        id: "u",
        role: "user",
        content: "Hi",
        timestamp: at,
        sender: { name, isCurrentUser },
    });

    it("names another person", async () => {
        const el = await mount("uai-chat-message", { message: message(false) });

        expect(textOf(el)).toContain("Priya Shah");
    });

    it("marks another person's message for their colour", async () => {
        const el = await mount("uai-chat-message", { message: message(false) });

        expect(root(el).querySelector(".message.user.other")).not.toBeNull();
    });

    it("leaves the user's own message as it was", async () => {
        const el = await mount("uai-chat-message", { message: message(true, "Me Myself") });

        expect(textOf(el)).toBe("Hi");
    });

    it("renders a name as text, never as markup", async () => {
        const el = await mount("uai-chat-message", { message: message(false, "<img src=x>**bold**") });

        expect(root(el).querySelector("img")).toBeNull();
    });
});

describe("A tool approval on a message", () => {
    const message = (...approvals: Array<Partial<UaiToolApproval>>): UaiChatMessage => ({
        id: "a",
        role: "assistant",
        content: "",
        timestamp: at,
        toolCalls: approvals.map((_, i) => ({ id: `c${i}`, name: "publish", arguments: "{}", status: "pending" })),
        toolApprovals: approvals.map((a, i) => ({
            toolCallId: `c${i}`,
            status: "Waiting",
            userName: "Priya Shah",
            isCurrentUser: false,
            title: "Publish",
            ...a,
        })),
    });

    // A restored request is a card: uai-approval-base hosting the same element the live card uses.
    const cards = (el: Element) => [...root(el).querySelectorAll("uai-approval-base")];
    const inside = (card: Element) => card.shadowRoot!.querySelector("uai-agent-approval-default")!.shadowRoot!;
    const buttons = (el: Element) =>
        cards(el).flatMap((card) => [...inside(card).querySelectorAll<HTMLElement>("uui-button")]);
    const render = async (m: UaiChatMessage, props = {}) => {
        const el = await mount("uai-chat-message", { message: m, canAnswerApprovals: true, ...props });
        await vi.waitFor(() => cards(el).forEach((card) => expect(inside(card)).toBeDefined()));
        return el;
    };

    it("says who it waits for", async () => {
        const el = await render(message({}));

        expect(textOf(el)).toContain("Waiting for Priya Shah to approve");
    });

    it("has no buttons for anyone else", async () => {
        const el = await render(message({ title: "Publish Home", confirmPhrase: "Home" }));

        expect(cards(el)).toHaveLength(0);
    });

    it("has approve and deny buttons for that person", async () => {
        const el = await render(message({ isCurrentUser: true }));

        expect(buttons(el).map((b) => b.getAttribute("label"))).toEqual(["Approve", "Deny"]);
    });

    const cardText = (el: Element) => inside(cards(el)[0]).textContent!.replace(/\s+/g, " ");

    it("shows the request's own title and message", async () => {
        const el = await render(message({ isCurrentUser: true, title: "Publish Home", message: "Publishes Home." }));

        expect(cardText(el)).toMatch(/Publish Home.*Publishes Home\./);
    });

    it("only offers deny when the request's title is unknown", async () => {
        const el = await render(message({ isCurrentUser: true, title: undefined }));

        expect(buttons(el).map((b) => b.getAttribute("label"))).toEqual(["Deny"]);
    });

    it("falls back to the tool and its arguments", async () => {
        const m = message({ isCurrentUser: true, title: undefined });
        m.toolCalls![0].arguments = '{"id":"home"}';

        const el = await render(m);

        expect(cardText(el)).toMatch(/publish.*\{"id":"home"\}/);
    });

    const typeInto = (el: Element, value: string) => {
        const input = inside(cards(el)[0]).querySelector("uui-input") as HTMLElement & { value: string };
        input.value = value;
        input.dispatchEvent(new Event("input", { bubbles: true, composed: true }));
    };
    const approveDisabled = (el: Element) => buttons(el)[0].hasAttribute("disabled");
    const phrase = () => message({ isCurrentUser: true, confirmPhrase: "Home" });
    const defaultElement = (el: Element) =>
        (inside(cards(el)[0]).host as unknown as { updateComplete: Promise<unknown> }).updateComplete;

    it("keeps approve disabled until the phrase matches", async () => {
        const el = await render(phrase());

        typeInto(el, "Hom");
        await defaultElement(el);

        expect(approveDisabled(el)).toBe(true);
    });

    it("enables approve once the phrase matches", async () => {
        const el = await render(phrase());

        typeInto(el, "Home");
        await defaultElement(el);

        expect(approveDisabled(el)).toBe(false);
    });

    it("keeps what was typed when the message is rendered again", async () => {
        const m = phrase();
        const el = (await render(m)) as HTMLElement & { message: UaiChatMessage; updateComplete: Promise<unknown> };
        typeInto(el, "Home");

        el.message = structuredClone(m);
        await el.updateComplete;
        await (cards(el)[0] as unknown as { updateComplete: Promise<unknown> }).updateComplete;
        await vi.waitFor(() => expect(inside(cards(el)[0])).toBeDefined());

        expect(approveDisabled(el)).toBe(false);
    });

    it("names the tool on the buttons when several calls wait", async () => {
        const el = await render(message({ isCurrentUser: true }, { isCurrentUser: true }));

        expect(buttons(el).map((b) => b.getAttribute("label"))).toEqual([
            "Approve publish",
            "Deny publish",
            "Approve publish",
            "Deny publish",
        ]);
    });

    it("sends the answer", async () => {
        const el = await render(message({ isCurrentUser: true }));
        const answered = vi.fn();
        el.addEventListener("approval-respond", (e) => answered((e as CustomEvent).detail));

        press(buttons(el)[0]);

        expect(answered).toHaveBeenCalledWith([{ toolCallId: "c0", approved: true }]);
    });

    it("waits for every answer of one reply before sending", async () => {
        const el = await render(message({ isCurrentUser: true }, { isCurrentUser: true }));
        const answered = vi.fn();
        el.addEventListener("approval-respond", (e) => answered((e as CustomEvent).detail));

        press(buttons(el)[0]);

        expect(answered).not.toHaveBeenCalled();
    });

    it("has no buttons while the live card is showing", async () => {
        const el = await render(message({ isCurrentUser: true }), { hasLiveApproval: true });

        expect(cards(el)).toHaveLength(0);
    });

    it("has no buttons in a read-only chat", async () => {
        const el = await render(message({ isCurrentUser: true }), { readonly: true });

        expect(cards(el)).toHaveLength(0);
    });

    it.each([
        ["NotAnswered", "Cancelled. Priya Shah didn't answer it."],
        ["SameAction", "Cancelled. The same action was already answered."],
        ["AccessChanged", "Cancelled. Access to this chat changed, so it can't be approved."],
    ] as const)("says why it was cancelled: %s", async (cancelReason, expected) => {
        const el = await render(message({ status: "Cancelled", cancelReason }));

        expect(textOf(el)).toContain(expected);
    });

    it("says nothing once approved", async () => {
        const el = await render(message({ status: "Approved" }));

        expect(root(el).querySelector(".approval")).toBeNull();
    });
});

describe("A queued message", () => {
    const item = (isCurrentUser: boolean): UaiQueuedMessage => ({
        id: "q1",
        text: "**Also** <b>this</b>",
        senderName: "Sam Okafor",
        isCurrentUser,
    });
    const buttons = (el: Element) => [...root(el).querySelectorAll<HTMLElement>("uui-button")];

    it("renders its text as plain text", async () => {
        const el = await mount("uai-queued-message", { item: item(true) });

        expect(textOf(el)).toContain("**Also** <b>this</b>");
    });

    it("has labelled edit and delete buttons for its sender", async () => {
        const el = await mount("uai-queued-message", { item: item(true) });

        expect(buttons(el).map((b) => b.getAttribute("label"))).toEqual([
            "Edit queued message",
            "Delete queued message",
        ]);
    });

    it("has no buttons for anyone else", async () => {
        const el = await mount("uai-queued-message", { item: item(false) });

        expect(buttons(el)).toHaveLength(0);
    });

    it("names another sender", async () => {
        const el = await mount("uai-queued-message", { item: item(false) });

        expect(textOf(el)).toContain("Sam Okafor · Queued");
    });

    it("tells its sender it waits for their answer", async () => {
        const el = await mount("uai-queued-message", { item: { ...item(true), waitingForApproval: true } });

        expect(textOf(el)).toContain("You · Waiting for you to answer the request above");
    });

    it("shows anyone else a held message as queued", async () => {
        const el = await mount("uai-queued-message", { item: { ...item(false), waitingForApproval: true } });

        expect(textOf(el)).toContain("Sam Okafor · Queued");
    });

    it.each(["edit", "delete"])("asks to %s it", async (action) => {
        const el = await mount("uai-queued-message", { item: item(true) });
        const asked = vi.fn();
        el.addEventListener(`queued-${action}`, (e) => asked((e as CustomEvent).detail));

        press(buttons(el)[action === "edit" ? 0 : 1]);

        expect(asked).toHaveBeenCalledWith("q1");
    });
});

describe("The typing indicator", () => {
    const render = (names: string[]) => mount("uai-typing-indicator", { names });

    it("is a polite live region even when nobody types", async () => {
        const el = await render([]);

        expect(root(el).querySelector('[aria-live="polite"]')).not.toBeNull();
    });

    it.each([
        [[], ""],
        [["Sam"], "Sam is typing…"],
        [["Sam", "Priya"], "Sam and Priya are typing…"],
        [["Sam", "Priya", "Jo"], "Several people are typing…"],
    ])("describes %j", async (names, expected) => {
        const el = await render(names);

        expect(textOf(el)).toBe(expected);
    });
});

class TestChatHostElement extends UmbLitElement {}
customElements.define("test-chat-host", TestChatHostElement);

async function mountChat(overrides: Partial<UaiChatContextApi>) {
    const host = await mount<TestChatHostElement>("test-chat-host", {});
    const context = {
        getHostElement: () => host,
        messages$: new BehaviorSubject<UaiChatMessage[]>([]),
        streamingContent$: of(""),
        agentState$: of(undefined),
        isRunning$: of(false),
        hitlInterrupt$: of(undefined),
        pendingApproval$: of(undefined),
        agents: of([{ id: "1", name: "Agent", alias: "agent" }]),
        selectedAgent: of(undefined),
        resolvedAgent$: of(undefined),
        sendUserMessage: vi.fn(),
        ...overrides,
    } as unknown as UaiChatContextApi;
    host.provideContext(UAI_CHAT_CONTEXT, context);
    const chat = await mount<UaiChatElement>("uai-chat", {}, host);
    await chat.updateComplete;
    const composer = () => root(chat).querySelector("uai-chat-input") as HTMLElement & { disabled: boolean };
    return { chat, composer, context };
}

describe("The chat", () => {
    it("shows queued messages under the thread", async () => {
        const { chat } = await mountChat({ queue$: of([{ id: "q1", text: "later", isCurrentUser: true }]) });

        expect(root(chat).querySelectorAll("uai-queued-message")).toHaveLength(1);
    });

    it("keeps the composer open while running when it queues", async () => {
        const { composer } = await mountChat({ isRunning$: of(true), queue$: of([]) });

        expect(composer().disabled).toBe(false);
    });

    it("blocks the composer while running when it doesn't queue", async () => {
        const { composer } = await mountChat({ isRunning$: of(true) });

        expect(composer().disabled).toBe(true);
    });

    it("says whose reply is streaming", async () => {
        const { chat } = await mountChat({ observedReply$: of({ userName: "Priya", isStreaming: true }) });

        expect(textOf(chat)).toContain("Replying to Priya…");
    });

    it("says whose reply is running when it can't be streamed", async () => {
        const { chat } = await mountChat({ observedReply$: of({ userName: "Priya", isStreaming: false }) });

        expect(textOf(chat)).toContain("Priya's reply is running…");
    });

    it("passes typing names to the indicator", async () => {
        const { chat } = await mountChat({ typingNames$: of(["Sam"]) });

        expect((root(chat).querySelector("uai-typing-indicator") as unknown as { names: string[] }).names).toEqual([
            "Sam",
        ]);
    });

    it("says the user is typing as they type", async () => {
        const userTyping = vi.fn();
        const { composer } = await mountChat({ userTyping });
        await (composer() as unknown as { updateComplete: Promise<unknown> }).updateComplete;
        const textarea = root(composer()).querySelector("uui-textarea") as HTMLElement & { value: string };

        textarea.value = "h";
        textarea.dispatchEvent(new Event("input"));

        expect(userTyping).toHaveBeenCalled();
    });

    const draftOf = (composer: HTMLElement) =>
        (root(composer).querySelector("uui-textarea") as HTMLElement & { value: string }).value;

    it("puts an edited queued message back above what is typed", async () => {
        const { chat, composer } = await mountChat({
            queue$: of([{ id: "q1", text: "queued", isCurrentUser: true }]),
            editQueuedMessage: () => ({
                text: "queued",
                contentParts: [
                    { type: "text", text: "queued" },
                    {
                        type: "document",
                        source: { type: "data", value: btoa("abc"), mimeType: "text/plain" },
                        metadata: { filename: "notes.txt" },
                    },
                ],
            }),
        });
        const textarea = root(composer()).querySelector("uui-textarea") as HTMLElement & { value: string };
        textarea.value = "typed";
        textarea.dispatchEvent(new Event("input"));

        root(chat)
            .querySelector("uai-queued-message")!
            .dispatchEvent(new CustomEvent("queued-edit", { detail: "q1" }));
        await chat.updateComplete;
        await (composer() as unknown as { updateComplete: Promise<unknown> }).updateComplete;

        expect([draftOf(composer()), textOf(composer()).includes("notes.txt")]).toEqual(["queued\ntyped", true]);
    });

    it("keeps a file sent by reference when a queued message is edited", async () => {
        const stored = {
            type: "document" as const,
            source: { type: "url" as const, value: "/files/1" },
            metadata: { filename: "brief.pdf" },
        };
        const { composer } = await mountChat({});
        const input = composer() as unknown as {
            restoreDraft(draft: unknown): void;
            takeAttachmentContentParts(text: string): Promise<unknown[]>;
            updateComplete: Promise<unknown>;
        };

        input.restoreDraft({ text: "queued", contentParts: [stored] });
        await input.updateComplete;

        const shown = textOf(composer()).includes("brief.pdf");
        expect([shown, await input.takeAttachmentContentParts("queued")]).toEqual([
            true,
            [{ type: "text", text: "queued" }, stored],
        ]);
    });

    it("takes back a message the surface couldn't send, with its files", async () => {
        const returnedDraft$ = new Subject<UaiQueuedDraft>();
        const { composer } = await mountChat({ returnedDraft$ });

        returnedDraft$.next({
            text: "hello",
            contentParts: [
                {
                    type: "document",
                    source: { type: "data", value: btoa("abc"), mimeType: "text/plain" },
                    metadata: { filename: "notes.txt" },
                },
            ],
        });
        await (composer() as unknown as { updateComplete: Promise<unknown> }).updateComplete;

        expect([draftOf(composer()), textOf(composer()).includes("notes.txt")]).toEqual(["hello", true]);
    });

    it("asks the surface to delete a queued message", async () => {
        const deleteQueuedMessage = vi.fn();
        const { chat } = await mountChat({
            queue$: of([{ id: "q1", text: "queued", isCurrentUser: true }]),
            deleteQueuedMessage,
        });

        root(chat)
            .querySelector("uai-queued-message")!
            .dispatchEvent(new CustomEvent("queued-delete", { detail: "q1" }));

        expect(deleteQueuedMessage).toHaveBeenCalledWith("q1");
    });
});

describe("The agent picker", () => {
    const picker = async (overrides: Partial<UaiChatContextApi>) => {
        const { composer } = await mountChat({
            agents: of([{ id: "a1", name: "Writer", alias: "writer" }]),
            ...overrides,
        });
        await vi.waitFor(() => expect(root(composer()).querySelector(".agent-select")).not.toBeNull());
        return root(composer()).querySelector(".agent-select")!;
    };

    it("is read-only when the surface says so", async () => {
        expect((await picker({ agentReadonly$: of(true) })).hasAttribute("disabled")).toBe(true);
    });

    it("stays open without the flag", async () => {
        expect((await picker({})).hasAttribute("disabled")).toBe(false);
    });
});

describe("Starter prompts on an empty chat", () => {
    const offered = async (props: Record<string, unknown>) => {
        const { chat } = await mountChat({
            starterPrompts$: of([{ prompt: "Hi", display: "Hi" }]),
            sendStarterPrompt: vi.fn(),
        });
        Object.assign(chat, props);
        await chat.updateComplete;
        return !!root(chat).querySelector("uai-starter-prompts");
    };

    it("are offered to someone who can write", async () => {
        expect(await offered({})).toBe(true);
    });

    // A read-only chat would show the sent message and then refuse it.
    it.each([{ readonly: true }, { ready: false }])("are not offered with %o", async (props) => {
        expect(await offered(props)).toBe(false);
    });
});
