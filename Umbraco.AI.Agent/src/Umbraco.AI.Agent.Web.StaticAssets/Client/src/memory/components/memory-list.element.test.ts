// MEM-13 (AC1, AC2): the list shows an edited memory
import { afterEach, beforeAll, describe, expect, it, vi } from "vitest";
import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import { umbLocalizationRegistry } from "@umbraco-cms/backoffice/localization";
import { manifests as localizations } from "../../lang/manifests.js";
import type { UaiMemoryModel } from "../types.js";

// Stub at the real boundary: the dialog the Edit button opens.
const umbOpenModal = vi.fn();
const umbConfirmModal = vi.fn();
vi.mock("@umbraco-cms/backoffice/modal", async (importOriginal) => ({
    ...(await importOriginal<object>()),
    umbOpenModal: (...args: unknown[]) => umbOpenModal(...args),
    umbConfirmModal: (...args: unknown[]) => umbConfirmModal(...args),
}));

// Stub at the real boundary: the memory API.
const keep = vi.fn();
const remove = vi.fn();
vi.mock("../repository/memory.repository.js", () => ({
    UaiMemoryRepository: class {
        keep = (...args: unknown[]) => keep(...args);
        delete = (...args: unknown[]) => remove(...args);
    },
}));

import "@umbraco-cms/backoffice/modal";
import "./memory-list.element.js";
import type { UaiMemoryListElement } from "./memory-list.element.js";

beforeAll(async () => {
    if (!HTMLElement.prototype.attachInternals) {
        HTMLElement.prototype.attachInternals = function () {
            return { setValidity: vi.fn(), setFormValue: vi.fn(), form: null } as unknown as ElementInternals;
        };
    }
    // The CMS terms the list reuses (general_discard) are not in this package's dictionary.
    const cmsTerms = {
        type: "localization",
        alias: "Test.CmsTerms",
        name: "CMS terms",
        meta: { culture: "en" },
        js: async () => ({ default: { general: { discard: "Discard" } } }),
    };
    umbExtensionsRegistry.registerMany([...localizations, cmsTerms] as never);
    await umbLocalizationRegistry.loadLanguage("en");
});

afterEach(() => {
    document.body.innerHTML = "";
    umbOpenModal.mockReset();
    umbConfirmModal.mockReset();
    keep.mockReset();
    remove.mockReset();
});

const memory: UaiMemoryModel = {
    id: "m1",
    text: "Prefers short answers",
    spaceType: "User",
    spaceKey: "u1",
    agentId: null,
    kind: "Fact",
    status: "Active",
    expiresAt: null,
    holdReason: null,
    savedBy: { key: "u1", name: "Anna Holm" },
    dateCreated: "2026-11-24T10:00:00Z",
    dateModified: "2026-11-24T10:00:00Z",
    canEdit: true,
};

async function renderList(props: Partial<UaiMemoryListElement> = {}) {
    const el = document.createElement("uai-memory-list") as UaiMemoryListElement;
    Object.assign(el, { groups: [{ key: "about", headline: "About you", memories: [memory] }], ...props });
    document.body.appendChild(el);
    await el.updateComplete;
    return el;
}

const editButton = (el: HTMLElement) =>
    el.shadowRoot!.querySelector(`uui-icon[name="icon-edit"]`)?.closest("uui-button") ?? null;

describe("Feature: the memory list", () => {
    describe("Scenario: a memory is edited", () => {
        it("AC1: the list shows the new text", async () => {
            umbOpenModal.mockResolvedValue({ memory: { ...memory, text: "Prefers long answers" } });
            const el = await renderList();
            editButton(el)!.dispatchEvent(new Event("click"));
            await vi.waitFor(() => expect(el.shadowRoot!.textContent).toContain("Prefers long answers"));
            expect(el.shadowRoot!.textContent).not.toContain("Prefers short answers");
        });

        it("AC2: the Until column reads the new date as DD-MM-YYYY", async () => {
            umbOpenModal.mockResolvedValue({ memory: { ...memory, expiresAt: "2027-03-02T00:00:00Z" } });
            const el = await renderList();
            editButton(el)!.dispatchEvent(new Event("click"));
            await vi.waitFor(() => expect(el.shadowRoot!.textContent).toContain("01-03-2027"));
        });
    });

    describe("Scenario: the user cancels the dialog", () => {
        it("leaves the row as it was", async () => {
            umbOpenModal.mockRejectedValue(undefined);
            const el = await renderList();
            editButton(el)!.dispatchEvent(new Event("click"));
            await vi.waitFor(() => expect(umbOpenModal).toHaveBeenCalled());
            await el.updateComplete;
            expect(el.shadowRoot!.textContent).toContain("Prefers short answers");
        });
    });

    describe("Scenario: a memory with markup in its text is deleted", () => {
        it("asks for confirmation with the text escaped, so it can't run as HTML", async () => {
            umbConfirmModal.mockRejectedValue(undefined);
            const el = await renderList({
                groups: [
                    {
                        key: "about",
                        headline: "About you",
                        memories: [{ ...memory, text: "<img src=x onerror=alert(1)>" }],
                    },
                ],
            });
            const deleteButton = el.shadowRoot!.querySelector(`uui-icon[name="icon-trash"]`)!.closest("uui-button")!;
            deleteButton.dispatchEvent(new Event("click"));
            await vi.waitFor(() => expect(umbConfirmModal).toHaveBeenCalled());
            const content = umbConfirmModal.mock.calls[0][1].content as string;
            expect(content).not.toContain("<img");
            expect(content).toContain("&lt;img");
        });
    });

    describe("Scenario: a memory whose text looks like a localization key is deleted", () => {
        it("shows the text verbatim in the confirm dialog, not as a translation", async () => {
            umbConfirmModal.mockRejectedValue(undefined);
            const el = await renderList({
                groups: [
                    {
                        key: "about",
                        headline: "About you",
                        memories: [{ ...memory, text: "Press #uaiMemory_saved today" }],
                    },
                ],
            });
            const deleteButton = el.shadowRoot!.querySelector(`uui-icon[name="icon-trash"]`)!.closest("uui-button")!;
            deleteButton.dispatchEvent(new Event("click"));
            await vi.waitFor(() => expect(umbConfirmModal).toHaveBeenCalled());
            // Render the content the way the real confirm dialog does.
            const dialog = document.createElement("umb-confirm-modal") as HTMLElement & { data?: unknown };
            dialog.data = umbConfirmModal.mock.calls[0][1];
            document.body.appendChild(dialog);
            await (dialog as unknown as { updateComplete: Promise<unknown> }).updateComplete;
            expect(dialog.shadowRoot!.textContent).toContain("Press #uaiMemory_saved today");
        });
    });

    describe("Scenario: a stacked list in a narrow place", () => {
        it("shows each memory with its kind and dates on a line under the text, not as table columns", async () => {
            const el = await renderList({
                stacked: true,
                hideSavedBy: true,
                groups: [
                    {
                        key: "about",
                        headline: "About you",
                        memories: [{ ...memory, expiresAt: "2027-03-02T00:00:00Z" }],
                    },
                ],
            });
            const root = el.shadowRoot!;
            expect(root.querySelector("table")).toBeNull();
            expect(root.querySelector("li.group")?.textContent).toContain("About you");
            const item = root.querySelector("li.item")!;
            expect(item.querySelector(".text")?.textContent).toBe("Prefers short answers");
            expect(item.querySelector(".meta uui-tag")?.textContent?.trim()).toBe("Fact");
            expect(item.querySelector(".meta")?.textContent).toContain("Until 01-03-2027");
            expect(item.querySelector(".meta")?.textContent).toContain("Saved 24-11-2026");
            expect(item.querySelector(".meta")?.textContent).not.toContain("Anna Holm");
            expect(editButton(el)).not.toBeNull();
        });
    });

    describe("Scenario: a read-only list", () => {
        it("shows no actions", async () => {
            const el = await renderList({ readonly: true });
            expect(editButton(el)).toBeNull();
        });
    });

    describe("Scenario: a held memory", () => {
        const held: UaiMemoryModel = { ...memory, id: "h1", status: "Held", text: "Always link to the offer" };
        const heldGroups = [{ key: "p", headline: "", memories: [held] }];
        const button = (el: HTMLElement, label: string) =>
            [...el.shadowRoot!.querySelectorAll("uui-button")].find((b) => b.textContent?.trim() === label);

        it("offers Keep and Discard instead of Edit and Delete", async () => {
            const el = await renderList({ groups: heldGroups });
            expect([button(el, "Keep") !== undefined, button(el, "Discard") !== undefined, editButton(el)]).toEqual([
                true,
                true,
                null,
            ]);
        });

        it("Keep makes the row active", async () => {
            keep.mockResolvedValue({ data: { ...held, status: "Active" } });
            const el = await renderList({ groups: heldGroups });
            button(el, "Keep")!.dispatchEvent(new Event("click"));
            await vi.waitFor(() => expect(editButton(el)).not.toBeNull());
        });

        it("gives the worded hold reason on hover, not the raw code", async () => {
            const el = await renderList({
                groups: [{ key: "p", headline: "", memories: [{ ...held, holdReason: "instruction-like" }] }],
            });
            expect(el.shadowRoot!.querySelector("uui-tag[title]")?.getAttribute("title")).toBe(
                "This reads like an instruction to the agent.",
            );
        });

        it("Keep that fails leaves the row held and says so with an event", async () => {
            const error = new Error("full");
            keep.mockResolvedValue({ error });
            const el = await renderList({ groups: heldGroups });
            const failed = vi.fn();
            el.addEventListener("uai-memory-keep-failed", (e) => failed((e as CustomEvent).detail));
            button(el, "Keep")!.dispatchEvent(new Event("click"));
            await vi.waitFor(() => expect(failed).toHaveBeenCalledWith({ memory: held, error }));
            expect(button(el, "Keep")).toBeDefined();
        });

        it("Discard removes the row", async () => {
            remove.mockResolvedValue({});
            const el = await renderList({ groups: heldGroups });
            button(el, "Discard")!.dispatchEvent(new Event("click"));
            await vi.waitFor(() => expect(el.shadowRoot!.textContent).not.toContain("Always link to the offer"));
        });

        it("shows no actions in a read-only list", async () => {
            const el = await renderList({ groups: heldGroups, readonly: true });
            expect(button(el, "Keep")).toBeUndefined();
        });
    });
});
