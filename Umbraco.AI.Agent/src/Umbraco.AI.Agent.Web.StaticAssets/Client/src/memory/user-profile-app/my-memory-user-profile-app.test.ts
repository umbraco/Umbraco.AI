// MEM-12 (AC1, AC2, AC3, AC6, AC8, AC10-AC13, AC15) and MEM-18 (AC8): Your AI memory
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from "vitest";
import { UmbControllerBase } from "@umbraco-cms/backoffice/class-api";
import { UmbElementControllerHost } from "../../testing/element-controller-host.js";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import { umbLocalizationRegistry } from "@umbraco-cms/backoffice/localization";
import { manifests as localizations } from "../../lang/manifests.js";
import type { MemoryResponseModel, MineMemoryResponseModel } from "../../api/types.gen.js";

// Real entry points: the memory table (a user profile app) and the personal switch (a user profile
// property), rendered with real <uai-memory-list>, stubbed at the generated API client.
const getMineMemories = vi.fn();
const updateMinePreferences = vi.fn();
const deleteMemory = vi.fn();
const keepMemory = vi.fn();
vi.mock("../../api/index.js", () => ({
    MemoriesService: {
        getMineMemories: (...args: unknown[]) => getMineMemories(...args),
        updateMinePreferences: (...args: unknown[]) => updateMinePreferences(...args),
        deleteMemory: (...args: unknown[]) => deleteMemory(...args),
        keepMemory: (...args: unknown[]) => keepMemory(...args),
    },
}));

const umbConfirmModal = vi.fn();
vi.mock("@umbraco-cms/backoffice/modal", async (importOriginal) => ({
    ...(await importOriginal<object>()),
    umbConfirmModal: (...args: unknown[]) => umbConfirmModal(...args),
}));

import "../components/memory-list.element.js";
import "./my-memory-user-profile-app.element.js";
import "./my-memory-switch.element.js";
import { memoryManifests } from "../manifests.js";
import { myMemoryStore } from "./my-memory.store.js";

beforeAll(async () => {
    if (!HTMLElement.prototype.attachInternals) {
        HTMLElement.prototype.attachInternals = function () {
            return { setValidity: vi.fn(), setFormValue: vi.fn(), form: null } as unknown as ElementInternals;
        };
    }
    umbExtensionsRegistry.registerMany(localizations);
    await umbLocalizationRegistry.loadLanguage("en");
});

const peek = vi.fn();

function memory(text: string, extra: Partial<MemoryResponseModel> = {}): MemoryResponseModel {
    return {
        id: crypto.randomUUID(),
        text,
        spaceType: "user",
        spaceKey: "u1",
        agentId: null,
        kind: "fact",
        status: "active",
        expiresAt: null,
        holdReason: null,
        createdBy: { key: "u1", name: "Anna Holm" },
        dateCreated: "2026-11-24T10:00:00Z",
        dateModified: "2026-11-24T10:00:00Z",
        canEdit: true,
        ...extra,
    } as MemoryResponseModel;
}

function mine(extra: Partial<MineMemoryResponseModel> = {}): MineMemoryResponseModel {
    return {
        aboutYou: [],
        agents: [],
        aboutYouEnabled: true,
        siteMemoryEnabled: true,
        personalMemoryPolicy: "allowed",
        ...extra,
    };
}

/** Renders an element under a host that provides the notification context. */
async function render<T extends HTMLElement>(tag: string, response: MineMemoryResponseModel, ready: string) {
    getMineMemories.mockResolvedValue({ data: response });
    const wrapper = document.createElement("div");
    document.body.appendChild(wrapper);
    const host = new UmbElementControllerHost(wrapper);
    host.hostConnected();
    class FakeNotifications extends UmbControllerBase {
        peek = peek;
        constructor(h: UmbElementControllerHost) {
            super(h);
            this.provideContext(UMB_NOTIFICATION_CONTEXT, this as never);
        }
    }
    new FakeNotifications(host);
    const el = document.createElement(tag) as T;
    wrapper.appendChild(el);
    await vi.waitFor(() => expect(el.shadowRoot!.querySelector(ready)).not.toBeNull());
    return el;
}

const renderTable = (response: MineMemoryResponseModel) =>
    render("uai-my-memory-user-profile-app", response, "uui-box");

async function renderSwitch(response: MineMemoryResponseModel) {
    const el = await render("uai-my-memory-switch", response, "uui-toggle, #not-allowed-note");
    return el;
}

function listRoot(el: HTMLElement) {
    return el.shadowRoot!.querySelector("uai-memory-list")!.shadowRoot!;
}

const groupHeaders = (el: HTMLElement) =>
    Array.from(listRoot(el).querySelectorAll("li.group")).map((g) => g.textContent!.replace(/\s+/g, " ").trim());
const rows = (el: HTMLElement) => Array.from(listRoot(el).querySelectorAll("li.item"));
const toggle = (el: HTMLElement) => el.shadowRoot!.querySelector("uui-toggle") as HTMLElement & { checked: boolean };

beforeEach(() => {
    getMineMemories.mockReset();
    updateMinePreferences.mockReset().mockResolvedValue({ data: undefined });
    deleteMemory.mockReset().mockResolvedValue({ data: undefined });
    keepMemory.mockReset();
    umbConfirmModal.mockReset();
    peek.mockReset();
});

afterEach(() => {
    document.body.innerHTML = "";
});

describe("Feature: Your AI memory", () => {
    describe("Scenario: about-you and private memories with two agents", () => {
        let el: HTMLElement;

        beforeEach(async () => {
            el = await renderTable(
                mine({
                    aboutYou: [memory("Likes tea")],
                    agents: [
                        {
                            agentId: "a1",
                            agentName: "Brand Writer",
                            memoryOff: false,
                            memories: [memory("Wants bold names", { kind: "lesson" })],
                        },
                        { agentId: "a2", agentName: "SEO Helper", memoryOff: false, memories: [memory("Max 155")] },
                    ],
                }),
            );
        });

        // AC1
        it("AC1: shows an About you group and one group per agent", () => {
            expect(groupHeaders(el).map((h) => h.split(" · ")[0])).toEqual(["About you", "Brand Writer", "SEO Helper"]);
        });

        // AC2
        it("AC2: the lesson's Kind pill reads Lesson", () => {
            const lessonRow = rows(el).find((r) => r.textContent!.includes("Wants bold names"))!;
            expect(lessonRow.querySelector(".meta uui-tag")?.textContent?.trim()).toBe("Lesson");
        });

        // AC3
        it("AC3: deleting a memory and confirming removes the row", async () => {
            umbConfirmModal.mockResolvedValue(undefined);
            const row = rows(el).find((r) => r.textContent!.includes("Likes tea"))!;
            row.querySelector(`uui-icon[name="icon-trash"]`)!.closest("uui-button")!.dispatchEvent(new Event("click"));
            await vi.waitFor(() => expect(rows(el).some((r) => r.textContent!.includes("Likes tea"))).toBe(false));
            expect(deleteMemory).toHaveBeenCalled();
        });

        it("keeps a deleted row gone when the personal switch changes after", async () => {
            umbConfirmModal.mockResolvedValue(undefined);
            const row = rows(el).find((r) => r.textContent!.includes("Likes tea"))!;
            row.querySelector(`uui-icon[name="icon-trash"]`)!.closest("uui-button")!.dispatchEvent(new Event("click"));
            await vi.waitFor(() => expect(rows(el).some((r) => r.textContent!.includes("Likes tea"))).toBe(false));
            await myMemoryStore.setAboutYouEnabled(el as never, false);
            await (el as unknown as { updateComplete: Promise<unknown> }).updateComplete;
            expect(rows(el).some((r) => r.textContent!.includes("Wants bold names"))).toBe(true);
            expect(rows(el).some((r) => r.textContent!.includes("Likes tea"))).toBe(false);
        });
    });

    describe("Scenario: the personal switch is off", () => {
        // AC6
        it("AC6: the About you group header reads paused", async () => {
            const el = await renderTable(mine({ aboutYou: [memory("Likes tea")], aboutYouEnabled: false }));
            expect(groupHeaders(el)[0]).toContain("paused");
        });

        it("does not read paused while the switch is on", async () => {
            const el = await renderTable(mine({ aboutYou: [memory("Likes tea")], aboutYouEnabled: true }));
            expect(groupHeaders(el)[0]).not.toContain("paused");
        });
    });

    describe("Scenario: an agent now has memory off", () => {
        // AC12
        it("AC12: that agent's group header reads memory is off for this agent", async () => {
            const el = await renderTable(
                mine({
                    agents: [
                        { agentId: "a2", agentName: "SEO Helper", memoryOff: true, memories: [memory("Max 155")] },
                    ],
                }),
            );
            expect(groupHeaders(el)[0]).toContain("memory is off for this agent");
        });
    });

    describe("Scenario: no memories", () => {
        // AC13
        it("AC13: shows an empty state explaining about-you and per-agent memory", async () => {
            const el = await render("uai-my-memory-user-profile-app", mine(), "#empty");
            const text = el.shadowRoot!.querySelector("#empty")!.textContent!;
            expect(text).toContain("facts about you");
            expect(text).toContain("each agent");
        });
    });

    describe("Scenario: the site's Agent Memory switch is off", () => {
        // AC15
        it("AC15: shows the note 'Your admin has turned off agent memory'", async () => {
            const el = await renderTable(mine({ siteMemoryEnabled: false }));
            expect(el.shadowRoot!.querySelector("#site-off-note")!.textContent).toContain(
                "Your admin has turned off agent memory",
            );
        });

        it("still lists the memories so they can be deleted", async () => {
            const el = await renderTable(mine({ siteMemoryEnabled: false, aboutYou: [memory("Likes tea")] }));
            expect(rows(el).length).toBe(1);
        });

        it("shows no note while the site switch is on", async () => {
            const el = await renderTable(mine());
            expect(el.shadowRoot!.querySelector("#site-off-note")).toBeNull();
        });
    });

    describe("Scenario: a held memory in a full layer", () => {
        let el: HTMLElement;

        beforeEach(async () => {
            keepMemory.mockResolvedValue({
                error: { name: "UmbApiError", status: 400, problemDetails: { title: "Layer full", status: 400 } },
            });
            el = await renderTable(mine({ aboutYou: [memory("Pinned fact", { status: "held" })] }));
        });

        it("explains Keep and Discard with a Held tag even though the list hides Status", () => {
            const tags = Array.from(listRoot(el).querySelectorAll("uui-tag")).map((t) => t.textContent?.trim());
            expect(tags).toContain("Held");
        });

        it("shows a general toast when Keep is refused", async () => {
            const keep = Array.from(listRoot(el).querySelectorAll("uui-button")).find(
                (b) => b.textContent?.trim() === "Keep",
            )!;
            keep.dispatchEvent(new Event("click"));
            await vi.waitFor(() => expect(peek).toHaveBeenCalled());
            expect(peek.mock.calls[0][1].data.message).toBe("This memory layer is full: delete or edit a memory first");
        });
    });

    describe("Scenario: the personal switch under Opt-in", () => {
        // AC8
        it("AC8: starts off for a user who never touched it", async () => {
            const el = await renderSwitch(mine({ personalMemoryPolicy: "optIn", aboutYouEnabled: false }));
            expect(toggle(el).checked).toBe(false);
        });

        it("turning it on saves at once", async () => {
            const el = await renderSwitch(mine({ personalMemoryPolicy: "optIn", aboutYouEnabled: false }));
            toggle(el).checked = true;
            toggle(el).dispatchEvent(new Event("change"));
            await vi.waitFor(() =>
                expect(updateMinePreferences).toHaveBeenCalledWith({ body: { aboutYouEnabled: true } }),
            );
        });

        it("rolls the switch back and shows an error when the save fails", async () => {
            updateMinePreferences.mockResolvedValue({ error: new Error("500") });
            const el = await renderSwitch(mine({ personalMemoryPolicy: "optIn", aboutYouEnabled: false }));
            toggle(el).checked = true;
            toggle(el).dispatchEvent(new Event("change"));
            await vi.waitFor(() => expect(peek).toHaveBeenCalledWith("danger", expect.anything()));
            await vi.waitFor(() => expect(toggle(el).checked).toBe(false));
        });
    });

    describe("Scenario: personal memory is Not allowed", () => {
        // AC10
        it("AC10: hides the switch", async () => {
            const el = await renderSwitch(mine({ personalMemoryPolicy: "notAllowed", aboutYouEnabled: false }));
            expect(toggle(el)).toBeNull();
        });

        // AC11
        it("AC11: shows the note 'Your admin has turned off personal memory'", async () => {
            const el = await renderSwitch(mine({ personalMemoryPolicy: "notAllowed", aboutYouEnabled: false }));
            expect(el.shadowRoot!.querySelector("#not-allowed-note")!.textContent).toContain(
                "Your admin has turned off personal memory",
            );
        });
    });
});

describe("Feature: the Agent package adds its pieces to the user profile", () => {
    // MEM-18 AC8: the switch is a row in core's "Your AI" box
    it("registers the personal switch as a uaiUserProfileProperty with the label 'Let agents remember things about me'", () => {
        const property = memoryManifests.find((m) => m.type === "uaiUserProfileProperty") as unknown as {
            meta: { label: string };
        };
        expect(property).toBeDefined();
        const key = property.meta.label.replace("#uaiMemory_", "");
        // localization from en.ts
        return import("../../lang/en.js").then(({ default: en }) => {
            expect((en as unknown as { uaiMemory: Record<string, string> }).uaiMemory[key]).toBe(
                "Let agents remember things about me",
            );
        });
    });

    it("registers the memory table as its own user profile app after core's Your AI app and the CMS apps", () => {
        const app = memoryManifests.find((m) => m.type === "userProfileApp") as unknown as { weight: number };
        expect(app).toBeDefined();
        expect(app.weight).toBeLessThan(20);
        expect(app.weight).toBeLessThan(100);
    });
});
