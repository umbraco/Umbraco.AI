// MEM-11 — Memory notes in the chat (AC9, AC13, AC14)
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from "vitest";
import { UmbApiError } from "@umbraco-cms/backoffice/resources";
import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import { umbLocalizationRegistry } from "@umbraco-cms/backoffice/localization";
import { manifests as localizations } from "../../../lang/manifests.js";
import { manifests as agentLocalizations } from "../../../../../../../../Umbraco.AI.Agent/src/Umbraco.AI.Agent.Web.StaticAssets/Client/src/lang/manifests.js";

// Stub at the real boundary: the memory repository the Undo button and the reopened note call.
const repository = { getById: vi.fn(), restore: vi.fn() };
vi.mock("@umbraco-ai/agent", async () => ({
    // The real helper, from its own file: the package barrel pulls in the whole Agent frontend.
    memoryErrorKey: (
        await import("../../../../../../../../Umbraco.AI.Agent/src/Umbraco.AI.Agent.Web.StaticAssets/Client/src/memory/format.js")
    ).memoryErrorKey,
    UAI_MEMORY_CHANGED_EVENT: "uai-memory-changed",
    UaiMemoryRepository: class {
        getById = (...a: unknown[]) => repository.getById(...a);
        restore = (...a: unknown[]) => repository.restore(...a);
    },
    isMemoryNotFound: (error: { status?: number }) => error?.status === 404,
}));

import "./forget-tool.element.js";
import type { UaiForgetToolElement } from "./forget-tool.element.js";

// The CMS term the note reuses (buttons_undo) is not in this package's dictionary.
const cmsTerms = {
    type: "localization",
    alias: "Test.CmsTerms",
    name: "CMS terms",
    meta: { culture: "en" },
    js: async () => ({ default: { buttons: { undo: "Undo" } } }),
};

beforeAll(async () => {
    if (!HTMLElement.prototype.attachInternals) {
        HTMLElement.prototype.attachInternals = function () {
            return { setValidity: vi.fn(), setFormValue: vi.fn(), form: null } as unknown as ElementInternals;
        };
    }
    umbExtensionsRegistry.registerMany([...localizations, ...agentLocalizations, cmsTerms] as never);
    await umbLocalizationRegistry.loadLanguage("en");
});

const memoryText = "Product pages keep the old SKU format";
const forgotten = { id: "m1", text: memoryText, kind: "fact", spaceType: "project", spaceKey: "p1" };
const stored = (status: string) => ({ ...forgotten, agentId: null, status, expiresAt: null, holdReason: null });

let el: UaiForgetToolElement;

async function render(result: unknown) {
    el = document.createElement("uai-forget-tool") as UaiForgetToolElement;
    el.status = "complete";
    el.result = result;
    document.body.appendChild(el);
    await el.updateComplete;
    await vi.waitFor(() => expect(repository.getById).toHaveBeenCalled());
    await repository.getById.mock.results[0].value;
    await el.updateComplete;
    // The translations load asynchronously; wait until no raw key shows.
    await vi.waitFor(() => expect(text(el)).not.toMatch(/uaiMemoryNote_|buttons_|general_/));
}

const text = (e: HTMLElement) => e.shadowRoot!.textContent!.replace(/\s+/g, " ");
const buttonLabels = (e: HTMLElement) =>
    Array.from(e.shadowRoot!.querySelectorAll("uui-button")).map((b) => b.getAttribute("label"));

beforeEach(() => {
    Object.values(repository).forEach((fn) => fn.mockReset());
    repository.getById.mockResolvedValue({ data: stored("Forgotten") });
});

afterEach(() => {
    document.body.innerHTML = "";
});

describe("Feature: forget tool note", () => {
    describe("Scenario: a forgotten result", () => {
        beforeEach(async () => {
            await render({ status: "forgotten", memory: forgotten });
        });

        // AC9
        it("reads Forgot with the text", () => {
            expect(text(el)).toContain(`Forgot: ${memoryText}`);
        });
    });

    describe("Scenario: a forgotten result offers Undo", () => {
        beforeEach(async () => {
            await render({ status: "forgotten", memory: forgotten });
        });

        // AC13
        it("shows an Undo button", () => {
            expect(buttonLabels(el)).toContain("Undo");
        });
    });

    describe("Scenario: the user clicks Undo on a forgotten note", () => {
        beforeEach(async () => {
            repository.restore.mockResolvedValue({ data: stored("Active") });
            await render({ status: "forgotten", memory: forgotten });
            el.shadowRoot!.querySelector('uui-button[label="Undo"]')!.dispatchEvent(new Event("click"));
            await vi.waitFor(() => expect(repository.restore).toHaveBeenCalled());
            await vi.waitFor(() => expect(text(el)).toContain("Restored"));
        });

        // AC14
        it("calls POST /{id}/restore for the memory", () => {
            expect(repository.restore).toHaveBeenCalledWith("m1");
        });

        // AC14
        it("reads Restored", () => {
            expect(text(el)).toContain("Restored");
        });
    });

    describe("Scenario: Undo fails because the layer is full", () => {
        beforeEach(async () => {
            repository.restore.mockResolvedValue({
                error: new UmbApiError("Bad Request", 400, {}, {
                    type: "Error",
                    title: "Layer full",
                    status: 400,
                    detail: "English from the server that must not show.",
                    operationStatus: "Full",
                } as never),
            });
            await render({ status: "forgotten", memory: forgotten });
            el.shadowRoot!.querySelector('uui-button[label="Undo"]')!.dispatchEvent(new Event("click"));
            await vi.waitFor(() => expect(el.shadowRoot!.querySelector(".memory-note-error")).not.toBeNull());
        });

        it("shows the error in place", () => {
            expect(text(el)).toContain("This memory is full. Delete or edit a memory first.");
            expect(text(el)).not.toContain("English from the server");
        });

        it("keeps Undo", () => {
            expect(buttonLabels(el)).toContain("Undo");
        });
    });

    describe("Scenario: the tool call failed with no result", () => {
        beforeEach(async () => {
            el = document.createElement("uai-forget-tool") as UaiForgetToolElement;
            el.status = "error";
            document.body.appendChild(el);
            await el.updateComplete;
            await vi.waitFor(() => expect(text(el)).not.toMatch(/uaiMemoryNote_/));
        });

        it("reads a failed note instead of staying on Updating memory", () => {
            expect(text(el)).toContain("The memory couldn't be updated.");
        });
    });

    describe("Scenario: a reopened chat whose forgotten memory was purged", () => {
        beforeEach(async () => {
            repository.getById.mockResolvedValue({ error: { status: 404, message: "gone" } });
            await render({ status: "forgotten", memory: forgotten });
        });

        // AC16
        it("reads Removed with the text", () => {
            expect(text(el)).toContain(`Removed: ${memoryText}`);
        });

        it("offers no Undo", () => {
            expect(buttonLabels(el)).toEqual([]);
        });
    });
});

describe("Forgetting a memory that is private to someone else", () => {
    it("says only that something was forgotten, with no buttons", async () => {
        const note = document.createElement("uai-forget-tool");
        Object.assign(note, { status: "complete", result: { status: "forgotten", private: true } });
        document.body.appendChild(note);
        await (note as unknown as { updateComplete: Promise<unknown> }).updateComplete;

        expect([
            note.shadowRoot!.textContent!.replace(/\s+/g, " ").trim(),
            note.shadowRoot!.querySelectorAll("uui-button").length,
        ]).toEqual(["Something was forgotten.", 0]);
        note.remove();
    });
});

describe("Who a forgot note offers Undo to", () => {
    const result = { status: "forgotten", memory: forgotten };
    const mountNote = async (readonly: boolean) => {
        const note = document.createElement("uai-forget-tool") as UaiForgetToolElement;
        Object.assign(note, { status: "complete", result, readonly });
        document.body.appendChild(note);
        await note.updateComplete;
        await repository.getById.mock.results[0].value;
        await note.updateComplete;
        await vi.waitFor(() => expect(text(note)).not.toMatch(/uaiMemoryNote_|buttons_/));
        return note;
    };

    it.each([
        ["a Viewer, in a read-only chat", true, false, []],
        ["a Collaborator", false, true, ["Undo"]],
        ["the owner, in their own chat or the sidebar", false, true, ["Undo"]],
        ["someone who can change it, in an archived chat", true, true, ["Undo"]],
        ["someone the server says can't, in a chat that isn't read-only", false, false, []],
    ])("%s", async (_who, readonly, canEdit, expected) => {
        repository.getById.mockResolvedValue({ data: { ...stored("Forgotten"), canEdit } });

        expect(buttonLabels(await mountNote(readonly))).toEqual(expected);
    });

    it("never a read-only Viewer whose read failed", async () => {
        repository.getById.mockResolvedValue({ error: { status: 500 } });

        expect(buttonLabels(await mountNote(true))).toEqual([]);
    });
});

describe("A Collaborator lowered to Viewer while a forgot note is on screen", () => {
    const lowered = async (next: Promise<unknown>) => {
        repository.getById.mockResolvedValue({ data: { ...stored("Forgotten"), canEdit: true } });
        await render({ status: "forgotten", memory: forgotten });
        repository.getById.mockReturnValue(next);
        el.readonly = true;
        await el.updateComplete;
    };

    it("offers no Undo while the new read is pending", async () => {
        await lowered(new Promise(() => {}));

        expect(buttonLabels(el)).toEqual([]);
    });

    it("offers no Undo when the new read fails", async () => {
        const failed = Promise.resolve({ error: { status: 500 } });
        await lowered(failed);
        await failed;
        await el.updateComplete;

        expect(buttonLabels(el)).toEqual([]);
    });
});
