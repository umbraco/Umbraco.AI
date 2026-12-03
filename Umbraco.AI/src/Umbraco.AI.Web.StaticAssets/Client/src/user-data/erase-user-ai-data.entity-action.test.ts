// MEM-24 — An admin erases a user's AI data (AC4, AC5, AC6, AC11, AC12)
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from "vitest";
import { UmbControllerBase } from "@umbraco-cms/backoffice/class-api";
import { UmbElementControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import { umbLocalizationManager } from "@umbraco-cms/backoffice/localization-api";
import "@umbraco-cms/backoffice/extension-registry";
import "@umbraco-cms/backoffice/localization";
import "@umbraco-cms/backoffice/extension-api";
import en from "../lang/en.js";

// Real entry point: the "Erase AI memory and personal context" user entity action manifest, and the
// dialog it opens, rendered against a fake user (Sophie Larsen) and a fake erase repository (the API
// client behind it). The `uaiUserDataEraseItem` manifests are registered in umbExtensionsRegistry:
// core's personal contexts item, plus the Agent package's memories item for AC5.

// Stub at the real boundary: the erase repository (the API client behind it).
const erase = vi.fn();
vi.mock("./repository/user-data.repository.js", () => ({
    UaiUserDataRepository: class {
        erase = (...args: unknown[]) => erase(...args);
    },
}));

// Stub at the real boundaries: the user lookup and the modal opener.
const requestItems = vi.fn();
vi.mock("@umbraco-cms/backoffice/user", async (importOriginal) => ({
    ...(await importOriginal<object>()),
    UmbUserItemRepository: class {
        requestItems = (...args: unknown[]) => requestItems(...args);
    },
}));
const openModal = vi.fn().mockResolvedValue(undefined);
vi.mock("@umbraco-cms/backoffice/modal", async (importOriginal) => ({
    ...(await importOriginal<object>()),
    umbOpenModal: (...args: unknown[]) => openModal(...args),
}));

import { UMB_USER_ENTITY_TYPE } from "@umbraco-cms/backoffice/user";
import { UaiEraseUserAiDataEntityAction } from "./entity-actions/erase-user-ai-data.action.js";
import { UAI_ERASE_USER_AI_DATA_MODAL } from "./modals/erase-user-ai-data/erase-user-ai-data-modal.token.js";
import { userDataManifests } from "./manifests.js";
import "./modals/erase-user-ai-data/erase-user-ai-data-modal.element.js";
import type { UaiEraseUserAiDataModalElement } from "./modals/erase-user-ai-data/erase-user-ai-data-modal.element.js";

beforeAll(() => {
    // The router's global click handler checks for SVG anchors, which happy-dom lacks.
    (globalThis as { SVGAElement?: unknown }).SVGAElement ??= class {};
    if (!HTMLElement.prototype.attachInternals) {
        HTMLElement.prototype.attachInternals = function () {
            return { setValidity: vi.fn(), setFormValue: vi.fn(), form: null } as unknown as ElementInternals;
        };
    }
    // Real English text, so the toast and dialog read as an editor sees them.
    // The dictionary is flat: `section_key`.
    const flat: Record<string, unknown> = { $code: "en", $dir: "ltr" };
    for (const [section, terms] of Object.entries(en as Record<string, Record<string, unknown>>)) {
        for (const [key, value] of Object.entries(terms)) flat[`${section}_${key}`] = value;
    }
    umbLocalizationManager.registerLocalization(flat as never);
});

const MEMORIES_NOTE = "Memories they saved in projects and shared chats stay with those spaces.";
const ABOUT_YOU_LABEL = '"About you" and agent memories';
const PERSONAL_CONTEXT_LABEL = en.uaiUserData.eraseItemPersonalContext;

const peek = vi.fn();
const submit = vi.fn();
const reject = vi.fn();

function registerAgentMemoriesItem() {
    umbExtensionsRegistry.register({
        type: "uaiUserDataEraseItem",
        alias: "Test.UserDataEraseItem.Memories",
        name: "Test memories item",
        weight: 200,
        meta: { label: ABOUT_YOU_LABEL, note: MEMORIES_NOTE },
    } as never);
}

function registerCoreItems() {
    for (const manifest of userDataManifests.filter((m) => m.type === "uaiUserDataEraseItem")) {
        umbExtensionsRegistry.register(manifest);
    }
}

async function openDialog() {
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
    const el = document.createElement("uai-erase-user-ai-data-modal") as UaiEraseUserAiDataModalElement;
    (el as unknown as { modalContext: unknown }).modalContext = { submit, reject };
    (el as unknown as { data: unknown }).data = { userKey: "sophie-key", userName: "Sophie Larsen" };
    wrapper.appendChild(el);
    await vi.waitFor(() => expect(el.shadowRoot!.querySelector("uui-dialog-layout")).not.toBeNull());
    await el.updateComplete;
    return el;
}

/** The items sentence: "...permanently deletes their <items>." */
function dialogText(el: HTMLElement): string {
    const localized = el.shadowRoot!.querySelector("umb-localize")!;
    return (localized.shadowRoot?.textContent ?? "").trim();
}

function noteText(el: HTMLElement): string {
    const paragraphs = el.shadowRoot!.querySelectorAll("p");
    return (paragraphs[paragraphs.length - 1].textContent ?? "").replace(/\s+/g, " ").trim();
}

async function clickErase(el: HTMLElement) {
    (el.shadowRoot!.querySelector("#erase") as HTMLElement).click();
    await vi.waitFor(() => expect(erase).toHaveBeenCalled());
    await vi.waitFor(() => expect(peek).toHaveBeenCalled());
}

function cleanRegistry() {
    for (const m of umbExtensionsRegistry.getByType("uaiUserDataEraseItem" as never) as Array<{ alias: string }>) {
        umbExtensionsRegistry.unregister(m.alias);
    }
    document.body.innerHTML = "";
}

beforeEach(() => {
    vi.clearAllMocks();
    erase.mockResolvedValue({});
});

afterEach(cleanRegistry);

describe("Feature: an admin erases a user's AI data", () => {
    describe("Scenario: an admin with Users section access opens a user's actions menu", () => {
        const action = userDataManifests.find((m) => m.type === "entityAction") as {
            forEntityTypes: string[];
            meta: { label: string };
            conditions: Array<{ alias: string; match: string }>;
        };

        // AC4
        it('lists "Erase AI memory and personal context"', () => {
            expect(en.uaiUserData.eraseAction).toBe("Erase AI memory and personal context…");
            expect(action.meta.label).toBe("#uaiUserData_eraseAction");
        });

        it("is registered for the user entity type", () => {
            expect(action.forEntityTypes).toContain(UMB_USER_ENTITY_TYPE);
        });

        it("is limited to the Users section", () => {
            expect(action.conditions).toContainEqual({
                alias: "Umb.Condition.SectionAlias",
                match: "Umb.Section.Users",
            });
        });

        it("stays silent when the dialog is cancelled", async () => {
            requestItems.mockResolvedValue({ data: [{ unique: "sophie-key", name: "Sophie Larsen" }] });
            openModal.mockReturnValueOnce(Promise.reject(undefined));
            const host = new UmbElementControllerHost(document.createElement("div"));
            const entityAction = new UaiEraseUserAiDataEntityAction(host, {
                unique: "sophie-key",
                entityType: UMB_USER_ENTITY_TYPE,
            } as never);
            await expect(entityAction.execute()).resolves.toBeUndefined();
        });

        it("opens the erase dialog for the chosen user", async () => {
            requestItems.mockResolvedValue({ data: [{ unique: "sophie-key", name: "Sophie Larsen" }] });
            const wrapper = document.createElement("div");
            const host = new UmbElementControllerHost(wrapper);
            const entityAction = new UaiEraseUserAiDataEntityAction(host, {
                unique: "sophie-key",
                entityType: UMB_USER_ENTITY_TYPE,
            } as never);
            await entityAction.execute();
            expect(openModal).toHaveBeenCalledWith(expect.anything(), UAI_ERASE_USER_AI_DATA_MODAL, {
                data: { userKey: "sophie-key", userName: "Sophie Larsen" },
            });
        });
    });

    describe("Scenario: the Agent package is installed and the admin clicks the action", () => {
        let el: UaiEraseUserAiDataModalElement;
        beforeEach(async () => {
            registerCoreItems();
            registerAgentMemoriesItem();
            el = await openDialog();
            await vi.waitFor(() => expect(dialogText(el)).toContain(ABOUT_YOU_LABEL));
        });

        // AC5
        it("lists personal contexts and resources, and About you and agent memories in the danger dialog", () => {
            expect(dialogText(el)).toBe(
                `Erase AI data for Sophie Larsen? This permanently deletes their ${PERSONAL_CONTEXT_LABEL} and ${ABOUT_YOU_LABEL}.`,
            );
        });
    });

    describe("Scenario: an installed item adds a note", () => {
        it("shows the note before the irreversible warning", async () => {
            registerCoreItems();
            registerAgentMemoriesItem();
            const el = await openDialog();
            await vi.waitFor(() => expect(dialogText(el)).toContain(ABOUT_YOU_LABEL));
            expect(noteText(el)).toBe(`${MEMORIES_NOTE} This can't be undone.`);
        });
    });

    describe("Scenario: the dialog is open and the admin clicks Erase", () => {
        let el: UaiEraseUserAiDataModalElement;
        beforeEach(async () => {
            registerCoreItems();
            el = await openDialog();
            await clickErase(el);
        });

        // AC6
        it('shows the toast "AI data erased for Sophie Larsen"', () => {
            expect(peek).toHaveBeenCalledWith(
                "positive",
                expect.objectContaining({
                    data: expect.objectContaining({ message: "AI data erased for Sophie Larsen" }),
                }),
            );
        });

        // AC6
        it("closes the dialog", () => {
            expect(submit).toHaveBeenCalled();
        });
    });

    describe("Scenario: only core is installed and the admin clicks the action", () => {
        let el: UaiEraseUserAiDataModalElement;
        beforeEach(async () => {
            registerCoreItems();
            el = await openDialog();
            await vi.waitFor(() => expect(dialogText(el)).toContain(PERSONAL_CONTEXT_LABEL));
        });

        // AC12
        it("lists personal contexts and resources only", () => {
            expect(dialogText(el)).toBe(
                `Erase AI data for Sophie Larsen? This permanently deletes their ${PERSONAL_CONTEXT_LABEL}.`,
            );
        });

        it("shows no note, and still says it can't be undone", () => {
            expect(noteText(el)).toBe("This can't be undone.");
        });
    });

    describe("Sad path: the erase request fails", () => {
        let el: UaiEraseUserAiDataModalElement;
        beforeEach(async () => {
            erase.mockResolvedValue({ error: new Error("boom") });
            registerCoreItems();
            el = await openDialog();
            await clickErase(el);
        });

        // AC11
        it("shows an error toast", () => {
            expect(peek).toHaveBeenCalledWith("danger", expect.anything());
        });

        // AC11
        it("keeps the dialog open", () => {
            expect(submit).not.toHaveBeenCalled();
        });
    });
});
