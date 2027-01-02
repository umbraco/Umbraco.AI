// MEM-15 — Shared chat memory (AC4, AC5, AC8, AC11)
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from "vitest";
import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import { umbLocalizationRegistry } from "@umbraco-cms/backoffice/localization";
import { UmbContextProviderController } from "@umbraco-cms/backoffice/context-api";
import { UmbControllerHostElementMixin } from "@umbraco-cms/backoffice/controller-api";
import { UmbBasicState } from "@umbraco-cms/backoffice/observable-api";
import type { UaiMemoryModel } from "@umbraco-ai/agent";
import { manifests as localizations } from "../../lang/manifests.js";

// Stubs sit at the real boundaries: the memory API (the repository) and the shares API.
const getBySpace = vi.fn();
const getShares = vi.fn();
const deleteMemory = vi.fn();
const keepMemory = vi.fn();
const openModal = vi.fn();
const confirmModal = vi.fn();
vi.mock("@umbraco-ai/agent", async () => {
    const format =
        await import("../../../../../../../Umbraco.AI.Agent/src/Umbraco.AI.Agent.Web.StaticAssets/Client/src/memory/format.js");
    return {
        UAI_MEMORY_CHANGED_EVENT: "uai-memory-changed",
        formatMemoryDate: format.formatMemoryDate,
        escapeForLocalizedHtml: format.escapeForLocalizedHtml,
        isMemoryLayerFull: () => false,
        memoryHoldReasonKey: format.memoryHoldReasonKey,
        UAI_EDIT_MEMORY_MODAL: "edit-memory-modal",
        UaiMemoryRepository: class {
            getBySpace = (...args: unknown[]) => getBySpace(...args);
            delete = (...args: unknown[]) => deleteMemory(...args);
            keep = (...args: unknown[]) => keepMemory(...args);
        },
    };
});
vi.mock("@umbraco-cms/backoffice/modal", async (importOriginal) => ({
    ...(await importOriginal<typeof import("@umbraco-cms/backoffice/modal")>()),
    umbOpenModal: (...args: unknown[]) => openModal(...args),
    umbConfirmModal: (...args: unknown[]) => confirmModal(...args),
}));
vi.mock("../repository/conversation.repository.js", () => ({
    UaiConversationRepository: class {
        requestById = async () => ({ error: {} });
        requestSharedWithMe = async () => ({ data: { items: [], total: 0 } });
        getShares = (...args: unknown[]) => getShares(...args);
        share = vi.fn();
        revokeShare = vi.fn();
    },
}));

import "./conversation-context-panel.element.js";
import { UAI_CONVERSATION_WORKSPACE_CONTEXT } from "./conversation-workspace.context.js";
import type { UaiConversationDetailModel } from "../types.js";
import { UAI_COPILOT_WORKSPACE_HUB_CONTEXT } from "../../hub/copilot-workspace-hub.context.js";
import { FakeHub } from "../../hub/fake-hub.js";

const CHAT = "22222222-2222-2222-2222-222222222222";

const memory = (overrides: Partial<UaiMemoryModel> = {}): UaiMemoryModel => ({
    id: crypto.randomUUID(),
    text: "Campaign budget is 250.000 DKK",
    spaceType: "conversation",
    spaceKey: CHAT,
    agentId: null,
    kind: "Fact",
    status: "Active",
    expiresAt: null,
    holdReason: null,
    savedBy: { key: "u1", name: "Anna Holm" },
    dateCreated: "2027-01-20T10:00:00Z",
    dateModified: "2027-01-20T10:00:00Z",
    canEdit: true,
    ...overrides,
});

const share = (scopeMode = "Live") => ({
    userKey: "u2",
    userName: "Sophie Berg",
    scopeMode,
    dateShared: "2027-01-20T10:00:00Z",
});

const owned = (): UaiConversationDetailModel => ({
    id: CHAT,
    projectId: null,
    title: "Q1",
    agentIdOrAlias: null,
    profileId: null,
    contextIds: [],
    resources: [],
    isPinned: false,
    isArchived: false,
    isShared: false,
    readonly: false,
});
const received = (): UaiConversationDetailModel => ({
    ...owned(),
    isShared: true,
    readonly: true,
    ownerDisplayName: "Anna Holm",
});

class Host extends UmbControllerHostElementMixin(HTMLElement) {}
customElements.define("uai-test-context-panel-host", Host);

/** The open chat of the last mount, to change it while the panel is up, and the hub the panel listens to. */
let chat: UmbBasicState<UaiConversationDetailModel | undefined>;
let hub: FakeHub;

async function mount(conversation: UaiConversationDetailModel) {
    const host = document.createElement("uai-test-context-panel-host") as Host;
    document.body.appendChild(host);
    chat = new UmbBasicState<UaiConversationDetailModel | undefined>(conversation);
    hub = new FakeHub();
    new UmbContextProviderController(host, UAI_COPILOT_WORKSPACE_HUB_CONTEXT, {
        connection: hub,
        getHostElement: () => host,
    } as never);
    const store = {
        getHostElement: () => host,
        conversation$: chat.asObservable(),
        project$: new UmbBasicState(undefined).asObservable(),
        isResolved$: new UmbBasicState(true).asObservable(),
    };
    new UmbContextProviderController(host, UAI_CONVERSATION_WORKSPACE_CONTEXT, store as never);
    const panel = document.createElement("uai-copilot-workspace-conversation-context-panel");
    host.appendChild(panel);
    await vi.waitFor(() => expect(getBySpace).toHaveBeenCalled());
    await vi.waitFor(() => expect(panel.shadowRoot!.querySelectorAll("details").length).toBeGreaterThan(0));
    await (panel as unknown as { updateComplete: Promise<unknown> }).updateComplete;
    return panel;
}

const headings = (panel: Element) =>
    [...panel.shadowRoot!.querySelectorAll("details > summary > span")].map((s) => s.textContent?.trim());
const memorySection = (panel: Element) =>
    [...panel.shadowRoot!.querySelectorAll("details")].find(
        (d) => d.querySelector("summary span")?.textContent?.trim() === "Memory",
    );
const rows = (panel: Element) => [...(memorySection(panel)?.querySelectorAll("uui-ref-node") ?? [])];

beforeAll(async () => {
    // Icons and the backoffice's own services fetch over the network; nothing here should reach one.
    vi.stubGlobal("fetch", () => Promise.resolve(new Response("", { status: 404 })));
    if (!HTMLElement.prototype.attachInternals) {
        HTMLElement.prototype.attachInternals = function () {
            return { setValidity: vi.fn(), setFormValue: vi.fn(), form: null } as unknown as ElementInternals;
        };
    }
    umbExtensionsRegistry.registerMany([
        ...localizations,
        {
            type: "localization",
            alias: "Test.Localization.En",
            name: "English",
            meta: {
                culture: "en",
                localizations: {
                    uaiMemory: {
                        deletedUser: "A deleted user",
                        statusHeld: "Held",
                        keep: "Keep",
                        holdPersonalInShared: "This is about a person, and everyone in this space would see it.",
                    },
                    general: { edit: "Edit", delete: "Delete", discard: "Discard" },
                },
            },
        } as never,
    ]);
    await umbLocalizationRegistry.loadLanguage("en");
    await vi.waitFor(() => {
        const en = umbLocalizationRegistry.localizations.get("en") as unknown as Record<string, unknown> | undefined;
        expect(en?.["uaiCopilotWorkspace_contextMemoryHeading"]).toBeDefined();
    });
});

beforeEach(() => {
    getBySpace.mockReset();
    getShares.mockReset();
    deleteMemory.mockReset();
    keepMemory.mockReset();
    openModal.mockReset();
    confirmModal.mockReset();
    getShares.mockResolvedValue({ data: [] });
});

afterEach(() => {
    document.body.innerHTML = "";
});

describe("Feature: shared chat memory section", () => {
    describe("Scenario: a shared chat with memories, opened by the owner", () => {
        let panel: Element;
        beforeEach(async () => {
            getShares.mockResolvedValue({ data: [share()] });
            getBySpace.mockResolvedValue({ data: [memory(), memory({ text: "Avoid discount language" })] });
            panel = await mount(owned());
        });

        // AC4
        it("shows a Memory section after Shared with listing them", () => {
            expect(headings(panel)).toEqual(["Shared with", "Memory", "Contexts", "Resources"]);
        });

        it("lists one row per memory", () => {
            expect(rows(panel).map((r) => r.querySelector('[slot="name"]')?.textContent)).toEqual([
                "Campaign budget is 250.000 DKK",
                "Avoid discount language",
            ]);
        });

        it("gives each row who saved it and when", () => {
            expect(rows(panel)[0].getAttribute("detail")).toBe("Anna Holm, 20-01-2027");
        });

        it("reads the memories of the chat's own space", () => {
            expect(getBySpace).toHaveBeenCalledWith("conversation", CHAT);
        });

        it("explains in an info tooltip who sees this memory", () => {
            const info = memorySection(panel)!.querySelector("summary uui-icon.info")!;
            expect(info.getAttribute("title")).toContain("shared with sees replies that use them");
        });
    });

    describe("Scenario: a held memory in a shared chat, opened by the owner", () => {
        let panel: Element;
        beforeEach(async () => {
            getShares.mockResolvedValue({ data: [share()] });
            getBySpace.mockResolvedValue({
                data: [
                    memory({ text: "Active one" }),
                    memory({ text: "Anna's allergy", status: "Held", holdReason: "personal-in-shared" }),
                ],
            });
            panel = await mount(owned());
        });

        it("lists the held memory first", () => {
            expect(rows(panel)[0].querySelector('[slot="name"]')?.textContent).toBe("Anna's allergy");
        });

        it("marks the held memory with a Held tag", () => {
            expect(rows(panel)[0].querySelector('uui-tag[slot="tag"]')?.textContent?.trim()).toBe("Held");
        });

        it("gives the reason on hover", () => {
            expect(rows(panel)[0].querySelector("uui-tag")?.getAttribute("title")).toBe(
                "This is about a person, and everyone in this space would see it.",
            );
        });

        it("does not tag an active memory", () => {
            expect(rows(panel)[1].querySelector("uui-tag")).toBeNull();
        });

        it("offers Keep and Discard on the held memory", () => {
            expect(
                [...rows(panel)[0].querySelectorAll("uui-action-bar uui-button")].map((b) => b.textContent?.trim()),
            ).toEqual(["Keep", "Discard"]);
        });

        it("discarding deletes the memory without asking", async () => {
            deleteMemory.mockResolvedValue({});
            (rows(panel)[0].querySelectorAll("uui-action-bar uui-button")[1] as HTMLElement).click();
            await vi.waitFor(() => expect(deleteMemory).toHaveBeenCalled());
            expect(confirmModal).not.toHaveBeenCalled();
        });

        it("keeping makes the memory active", async () => {
            const held = (getBySpace.mock.results[0] as { value: Promise<{ data: UaiMemoryModel[] }> }).value;
            const heldMemory = (await held).data[1];
            keepMemory.mockResolvedValue({ data: { ...heldMemory, status: "Active", holdReason: null } });
            (rows(panel)[0].querySelectorAll("uui-action-bar uui-button")[0] as HTMLElement).click();
            await vi.waitFor(() => expect(rows(panel)[0].querySelector("uui-tag")).toBeNull());
        });
    });

    describe("Scenario: a chat that was never shared", () => {
        // AC5
        it("shows no Memory section", async () => {
            getBySpace.mockResolvedValue({ data: [] });
            const panel = await mount(owned());
            expect(headings(panel)).not.toContain("Memory");
        });
    });

    describe("Scenario: a shared chat with no memories", () => {
        // AC8
        it("reads Nothing remembered in this chat yet", async () => {
            getShares.mockResolvedValue({ data: [share()] });
            getBySpace.mockResolvedValue({ data: [] });
            const panel = await mount(owned());
            expect(memorySection(panel)!.querySelector(".block-body")!.textContent?.trim()).toBe(
                "Nothing remembered in this chat yet",
            );
        });
    });

    describe("Scenario: a chat shared as a Snapshot, opened by the recipient", () => {
        // AC11
        it("shows no Memory section", async () => {
            getBySpace.mockResolvedValue({ error: new Error("404") });
            const panel = await mount(received());
            expect(headings(panel)).not.toContain("Memory");
        });
    });

    describe("Scenario: a chat shared Live, opened by the recipient", () => {
        let panel: Element;
        beforeEach(async () => {
            getBySpace.mockResolvedValue({ data: [memory()] });
            panel = await mount(received());
        });

        it("shows the Memory section", () => {
            expect(headings(panel)).toContain("Memory");
        });

        it("has no Keep, Discard, edit or delete buttons", () => {
            expect(memorySection(panel)!.querySelectorAll("uui-button, uui-action-bar")).toHaveLength(0);
        });

        it("marks the rows readonly", () => {
            expect(rows(panel)[0].hasAttribute("readonly")).toBe(true);
        });
    });

    describe("Scenario: a chat in a project, shared", () => {
        it("shows no Memory section", async () => {
            getShares.mockResolvedValue({ data: [share()] });
            getBySpace.mockResolvedValue({ data: [memory()] });
            const panel = await mount({ ...owned(), projectId: "33333333-3333-3333-3333-333333333333" });
            expect(headings(panel)).not.toContain("Memory");
        });
    });

    describe("Scenario: the owner changes a memory", () => {
        let panel: Element;
        beforeEach(async () => {
            getShares.mockResolvedValue({ data: [share()] });
            getBySpace.mockResolvedValue({
                data: [memory({ id: "m1" }), memory({ id: "m2", text: "Avoid discount language" })],
            });
            panel = await mount(owned());
        });

        const button = (label: string, row = 0) =>
            [...rows(panel)[row].querySelectorAll("uui-button")].find((b) =>
                b.getAttribute("label")?.startsWith(label),
            ) as HTMLElement;
        const names = () => rows(panel).map((r) => r.querySelector('[slot="name"]')?.textContent);

        it("gives each row Edit and Delete", () => {
            expect(rows(panel).map((r) => r.querySelectorAll("uui-button").length)).toEqual([2, 2]);
        });

        it("does not mark the rows readonly", () => {
            expect(rows(panel)[0].hasAttribute("readonly")).toBe(false);
        });

        it("deletes the memory and drops its row once confirmed", async () => {
            confirmModal.mockResolvedValue(undefined);
            deleteMemory.mockResolvedValue({});
            button("Delete").click();
            await vi.waitFor(() => expect(names()).toEqual(["Avoid discount language"]));
            expect(deleteMemory).toHaveBeenCalledWith("m1");
        });

        it("keeps the row when the delete is cancelled", async () => {
            confirmModal.mockRejectedValue(undefined);
            button("Delete").click();
            await vi.waitFor(() => expect(confirmModal).toHaveBeenCalled());
            expect(deleteMemory).not.toHaveBeenCalled();
        });

        it("shows the edited text after Edit saves", async () => {
            openModal.mockResolvedValue({ memory: memory({ id: "m1", text: "Budget is 300.000 DKK" }) });
            button("Edit").click();
            await vi.waitFor(() => expect(names()[0]).toBe("Budget is 300.000 DKK"));
        });
    });

    describe("Scenario: a memory with markup in its text", () => {
        it("shows it as plain text", async () => {
            getShares.mockResolvedValue({ data: [share()] });
            getBySpace.mockResolvedValue({ data: [memory({ text: "<img src=x onerror=alert(1)>" })] });
            const panel = await mount(owned());
            expect(memorySection(panel)!.querySelector("img")).toBeNull();
        });
    });

    describe("Scenario: a long memory", () => {
        it("keeps the full text in the hover title", async () => {
            const text = "A very long memory ".repeat(20).trim();
            getShares.mockResolvedValue({ data: [share()] });
            getBySpace.mockResolvedValue({ data: [memory({ text })] });
            const panel = await mount(owned());
            expect(rows(panel)[0].getAttribute("title")).toBe(text);
        });

        it("cuts the text to one line with an ellipsis", async () => {
            getShares.mockResolvedValue({ data: [share()] });
            getBySpace.mockResolvedValue({ data: [memory({ text: "A very long memory ".repeat(20) })] });
            const panel = await mount(owned());
            const css = (panel.constructor as unknown as { styles: Array<{ cssText?: string }> }).styles
                .map((s) => s.cssText ?? "")
                .join("");
            const rule = css.match(/\.memory-text\s*\{[^}]*\}/)?.[0] ?? "";
            expect(css).toMatch(/\.memory-row\s*\{[^}]*container-type:\s*inline-size/);
            expect(rule).toMatch(/max-width:\s*calc\(100cqw/);
            expect(rule).toMatch(
                /white-space:\s*nowrap[\s\S]*text-overflow:\s*ellipsis|text-overflow:\s*ellipsis[\s\S]*white-space:\s*nowrap/,
            );
        });
    });
});

const member = (overrides: Partial<UaiConversationDetailModel> = {}): UaiConversationDetailModel => ({
    ...owned(),
    access: "Collaborator",
    startedByName: "Anna Holm",
    ...overrides,
});
const viewer = (): UaiConversationDetailModel => ({ ...received(), access: "Viewer" });

const actions = (panel: Element) =>
    [...(memorySection(panel)?.querySelectorAll("uui-action-bar uui-button") ?? [])].map(
        (b) => b.getAttribute("label")?.split(":")[0],
    );
const listed = () => [
    memory({ text: "Active one" }),
    memory({ text: "Held one", status: "Held", holdReason: "personal-in-shared" }),
];
const spacesAsked = () => getBySpace.mock.calls.map((c) => c[0]);
const PROJECT = "33333333-3333-3333-3333-333333333333";

describe("Feature: a member's memory section follows their role", () => {
    describe("Scenario: a collaborator opens the chat", () => {
        it("offers the owner's actions", async () => {
            getBySpace.mockResolvedValue({ data: listed() });
            const panel = await mount(member());
            expect(actions(panel)).toEqual(["Keep", "Discard", "Edit", "Delete"]);
        });
    });

    describe("Scenario: a Live viewer opens the chat", () => {
        it("lists the same memories with no actions", async () => {
            getBySpace.mockResolvedValue({ data: [memory({ canEdit: false })] });
            const panel = await mount(viewer());
            expect([rows(panel).length, actions(panel)]).toEqual([1, []]);
        });
    });

    describe("Scenario: the server says a row can't be changed", () => {
        it("offers a collaborator no actions on it", async () => {
            getBySpace.mockResolvedValue({ data: [memory({ canEdit: false })] });
            const panel = await mount(member());
            expect(actions(panel)).toEqual([]);
        });
    });

    describe("Scenario: a collaborator is lowered to Viewer while the chat is open", () => {
        it("reads the memory again and drops the actions and held rows", async () => {
            getBySpace.mockResolvedValueOnce({ data: listed() });
            const panel = await mount(member());
            getBySpace.mockResolvedValue({ data: [memory({ text: "Active one", canEdit: false })] });

            chat.setValue(viewer());

            await vi.waitFor(() => expect([rows(panel).length, actions(panel)]).toEqual([1, []]));
        });

        it("drops the old rows at once, before the new list answers", async () => {
            getBySpace.mockResolvedValueOnce({ data: listed() });
            const panel = await mount(member());
            getBySpace.mockReturnValue(new Promise(() => {}));

            chat.setValue(viewer());

            await vi.waitFor(() => expect(headings(panel)).not.toContain("Memory"));
        });
    });

    describe("Scenario: a Viewer's share is changed without changing their role", () => {
        it("reads the memory again, and hides the section when the server says no", async () => {
            getBySpace.mockResolvedValueOnce({ data: [memory({ canEdit: false })] });
            const panel = await mount(viewer());
            getBySpace.mockResolvedValue({ error: new Error("404") });

            hub.events.next({ type: "conversationChanged", conversationId: CHAT, change: "members" });

            await vi.waitFor(() => expect(headings(panel)).not.toContain("Memory"));
        });
    });

    describe("Scenario: a chat in a project, opened by a collaborator", () => {
        it("never asks for the project's memory", async () => {
            getBySpace.mockResolvedValue({ data: [] });
            await mount(member({ projectId: PROJECT }));
            expect(spacesAsked()).toEqual(["conversation"]);
        });
    });

    describe("Scenario: the owner's chat in a project", () => {
        it("asks for the project's memory, for the share warning", async () => {
            getBySpace.mockResolvedValue({ data: [] });
            await mount({ ...owned(), access: "Owner", projectId: PROJECT });
            expect(spacesAsked()).toEqual(["conversation", "project"]);
        });
    });

    describe("Scenario: a chat archived for everyone, opened by a collaborator", () => {
        const archived = () => member({ isArchived: true, isArchivedForEveryone: true, readonly: true });

        it("keeps the list readable, with the actions the server still allows", async () => {
            getBySpace.mockResolvedValue({ data: [memory()] });
            const panel = await mount(archived());
            expect([rows(panel).length, actions(panel)]).toEqual([1, ["Edit", "Delete"]]);
        });

        it("keeps the empty section too", async () => {
            getBySpace.mockResolvedValue({ data: [] });
            const panel = await mount(archived());
            expect(headings(panel)).toContain("Memory");
        });
    });

    describe("Scenario: the tooltip", () => {
        it("says the owner and collaborators can change them", async () => {
            getBySpace.mockResolvedValue({ data: [memory()] });
            const panel = await mount(member());
            expect(memorySection(panel)!.querySelector("summary uui-icon.info")!.getAttribute("title")).toContain(
                "The owner and collaborators can change them.",
            );
        });
    });
});
