// MEM-11 — Memory notes in the chat (AC1-AC8, AC10-AC12, AC15, AC16)
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from "vitest";
import { UmbApiError } from "@umbraco-cms/backoffice/resources";
import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import { umbLocalizationRegistry } from "@umbraco-cms/backoffice/localization";
import { manifests as localizations } from "../../../lang/manifests.js";
import { manifests as agentLocalizations } from "../../../../../../../../Umbraco.AI.Agent/src/Umbraco.AI.Agent.Web.StaticAssets/Client/src/lang/manifests.js";

// Stub at the real boundary: the memory repository the buttons and the reopened note call.
const repository = {
    getById: vi.fn(),
    move: vi.fn(),
    delete: vi.fn(),
    keep: vi.fn(),
    restore: vi.fn(),
};
vi.mock("@umbraco-ai/agent", async () => {
    // The real helper, from its own file: the package barrel pulls in the whole Agent frontend.
    const actual =
        await import("../../../../../../../../Umbraco.AI.Agent/src/Umbraco.AI.Agent.Web.StaticAssets/Client/src/memory/format.js");
    return {
        UAI_MEMORY_CHANGED_EVENT: "uai-memory-changed",
        UaiMemoryRepository: class {
            getById = (...a: unknown[]) => repository.getById(...a);
            move = (...a: unknown[]) => repository.move(...a);
            delete = (...a: unknown[]) => repository.delete(...a);
            keep = (...a: unknown[]) => repository.keep(...a);
            restore = (...a: unknown[]) => repository.restore(...a);
        },
        memoryErrorKey: actual.memoryErrorKey,
        isMemoryNotFound: (error: { status?: number }) => error?.status === 404,
        formatMemoryExpiry: actual.formatMemoryExpiry,
        memoryHoldReasonKey: actual.memoryHoldReasonKey,
    };
});

import "./remember-tool.element.js";
import type { UaiRememberToolElement } from "./remember-tool.element.js";

// The CMS terms the notes reuse (buttons_undo, general_discard) are not in this package's dictionary.
const cmsTerms = {
    type: "localization",
    alias: "Test.CmsTerms",
    name: "CMS terms",
    meta: { culture: "en" },
    js: async () => ({ default: { buttons: { undo: "Undo" }, general: { discard: "Discard" } } }),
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

const memoryText = "Prefers short answers";
const baseMemory = {
    id: "m1",
    text: memoryText,
    kind: "fact",
    spaceType: "user",
    spaceKey: "u1",
};
const moveTarget = { spaceType: "project", spaceKey: "p1", label: "project" };

/** What GET /{id} returns: the stored memory, in the state the scenario needs. */
const stored = (overrides: Record<string, unknown> = {}) => ({
    ...baseMemory,
    agentId: null,
    status: "Active",
    expiresAt: null,
    holdReason: null,
    ...overrides,
});

let el: UaiRememberToolElement;

async function render(result: unknown, args: Record<string, unknown> = {}, readonly = false) {
    el = document.createElement("uai-remember-tool") as UaiRememberToolElement;
    el.args = args;
    el.readonly = readonly;
    el.status = "complete";
    el.result = result;
    document.body.appendChild(el);
    await el.updateComplete;
    // Let the first read of the memory's current state settle.
    await vi.waitFor(() => expect(repository.getById).toHaveBeenCalled());
    await repository.getById.mock.results[0].value;
    await el.updateComplete;
    // The translations load asynchronously; wait until no raw key shows.
    await vi.waitFor(() => expect(text(el)).not.toMatch(/uaiMemoryNote_|buttons_|general_/));
    return el;
}

const text = (e: HTMLElement) => e.shadowRoot!.textContent!.replace(/\s+/g, " ");
const buttonLabels = (e: HTMLElement) =>
    Array.from(e.shadowRoot!.querySelectorAll("uui-button")).map((b) => b.getAttribute("label"));
const errorText = (e: HTMLElement) => e.shadowRoot!.querySelector(".memory-note-error")?.textContent?.trim() ?? "";
const click = async (e: HTMLElement, label: string) => {
    e.shadowRoot!.querySelector(`uui-button[label^="${label}"]`)!.dispatchEvent(new Event("click"));
    await vi.waitFor(() => expect(e.shadowRoot!.querySelector("uui-button[disabled]")).toBeNull());
    await e.updateComplete;
};

beforeEach(() => {
    Object.values(repository).forEach((fn) => fn.mockReset());
    repository.getById.mockResolvedValue({ data: stored() });
});

afterEach(() => {
    document.body.innerHTML = "";
});

describe("Feature: remember tool note", () => {
    describe("Scenario: a fact saved to personal memory", () => {
        beforeEach(async () => {
            await render({ status: "saved", memory: baseMemory, moveTarget });
        });

        // AC1
        it("reads Saved to personal memory", () => {
            expect(text(el)).toContain("Saved to personal memory");
        });

        // AC1
        it("shows Move and Undo buttons", () => {
            expect(buttonLabels(el)).toEqual(["Move to project", "Undo"]);
        });
    });

    describe("Scenario: a memory is saved while a shared chat's side panel is open", () => {
        it("tells the page memory changed, so the panel loads its list again", async () => {
            const changed = vi.fn();
            window.addEventListener("uai-memory-changed", changed);
            // A live save: the note is on the page before the tool finishes.
            el = document.createElement("uai-remember-tool") as UaiRememberToolElement;
            el.status = "pending";
            document.body.appendChild(el);
            await el.updateComplete;
            el.status = "complete";
            el.result = { status: "saved", memory: baseMemory, moveTarget };
            await el.updateComplete;
            await vi.waitFor(() => expect(repository.getById).toHaveBeenCalled());
            window.removeEventListener("uai-memory-changed", changed);
            expect(changed).toHaveBeenCalled();
        });

        it("stays quiet for a note reopened from history", async () => {
            const changed = vi.fn();
            window.addEventListener("uai-memory-changed", changed);
            await render({ status: "saved", memory: baseMemory, moveTarget });
            window.removeEventListener("uai-memory-changed", changed);
            expect(changed).not.toHaveBeenCalled();
        });
    });

    describe("Scenario: a note saved before the agent memory layer was renamed", () => {
        it("names the move target with today's wording, not the label stored with the message", async () => {
            const oldTarget = { spaceType: "user-agent", spaceKey: "u1", agentId: "a1", label: "You + this agent" };
            await render({ status: "saved", memory: baseMemory, moveTarget: oldTarget });
            expect(buttonLabels(el)).toEqual(["Move to agent memory", "Undo"]);
        });
    });

    describe("Scenario: a lesson saved", () => {
        beforeEach(async () => {
            repository.getById.mockResolvedValue({ data: stored({ kind: "lesson", spaceType: "project" }) });
            await render({
                status: "saved",
                memory: { ...baseMemory, kind: "lesson", spaceType: "project" },
                moveTarget,
            });
        });

        // AC2
        it("reads Learned with the text", () => {
            expect(text(el)).toContain(`Learned: ${memoryText}`);
        });

        // AC2
        it("shows Undo and no Move", () => {
            expect(buttonLabels(el)).toEqual(["Undo"]);
        });
    });

    describe("Scenario: a memory saved with an end date", () => {
        beforeEach(async () => {
            repository.getById.mockResolvedValue({ data: stored({ expiresAt: "2027-03-02T00:00:00Z" }) });
            await render({ status: "saved", memory: { ...baseMemory, expiresAt: "2027-03-02T00:00:00Z" } });
        });

        // AC3
        it("adds until 01-03-2027", () => {
            expect(text(el)).toContain("until 01-03-2027");
        });
    });

    describe("Scenario: a memory saved replacing two", () => {
        beforeEach(async () => {
            await render({ status: "saved", memory: baseMemory }, { replaces: ["a", "b"] });
        });

        // AC4
        it("reads Updated <layer> with the text", () => {
            expect(text(el)).toContain(`Updated personal memory: ${memoryText}`);
        });

        // AC4
        it("says merged 2", () => {
            expect(text(el)).toContain("merged 2");
        });
    });

    describe("Scenario: the user clicks Move on a saved note in a private chat", () => {
        beforeEach(async () => {
            repository.move.mockResolvedValue({ data: stored({ spaceType: "project", spaceKey: "p1" }) });
            await render({ status: "saved", memory: baseMemory, moveTarget });
            await click(el, "Move to");
        });

        // AC5
        it("names the other layer", () => {
            expect(text(el)).toContain(`Moved to ${moveTarget.label}:`);
        });

        it("moves the memory to the target layer", () => {
            expect(repository.move).toHaveBeenCalledWith("m1", { spaceType: "project", spaceKey: "p1", agentId: null });
        });
    });

    describe("Scenario: the user clicks Undo on a saved note", () => {
        beforeEach(async () => {
            repository.delete.mockResolvedValue({});
            await render({ status: "saved", memory: baseMemory, moveTarget });
            await click(el, "Undo");
        });

        // AC6
        it("reads Removed", () => {
            expect(text(el)).toContain("Removed");
        });
    });

    describe("Scenario: a held save", () => {
        beforeEach(async () => {
            repository.getById.mockResolvedValue({ data: stored({ status: "Held", holdReason: "instruction-like" }) });
            await render({
                status: "held",
                memory: { ...baseMemory, holdReason: "instruction-like" },
            });
        });

        // AC7
        it("reads Held for you to check", () => {
            expect(text(el)).toContain("Held for you to check");
        });

        // AC7
        it("shows the reason", () => {
            expect(text(el)).toContain("This reads like an instruction to the agent.");
        });

        // AC7
        it("shows Keep and Discard", () => {
            expect(buttonLabels(el)).toEqual(["Keep", "Discard"]);
        });
    });

    describe("Scenario: a held save in a chat the viewer can only read", () => {
        beforeEach(async () => {
            repository.getById.mockResolvedValue({ error: { status: 404, message: "Memory not found" } });
            await render({ status: "held", memory: { ...baseMemory, holdReason: "personal-in-shared" } }, {}, true);
        });

        it("says a note is held for the owner", () => {
            expect(text(el)).toContain("A note is held for the owner to check.");
        });

        it("does not show the held text", () => {
            expect(text(el)).not.toContain(memoryText);
        });

        it("does not read Removed", () => {
            expect(text(el)).not.toContain("Removed");
        });

        it("shows no buttons", () => {
            expect(buttonLabels(el)).toEqual([]);
        });
    });

    describe("Scenario: a held save the owner finds gone", () => {
        beforeEach(async () => {
            repository.getById.mockResolvedValue({ error: { status: 404, message: "Memory not found" } });
            await render({ status: "held", memory: { ...baseMemory, holdReason: "personal-in-shared" } });
        });

        it("reads Removed", () => {
            expect(text(el)).toContain("Removed");
        });
    });

    describe("Scenario: Keep on a held note", () => {
        beforeEach(async () => {
            repository.getById.mockResolvedValue({ data: stored({ status: "Held", holdReason: "echoes-content" }) });
            repository.keep.mockResolvedValue({ data: stored() });
            await render({ status: "held", memory: { ...baseMemory, holdReason: "echoes-content" } });
            await click(el, "Keep");
        });

        it("becomes a saved note", () => {
            expect(text(el)).toContain("Saved to personal memory");
        });
    });

    describe("Scenario: Discard on a held note", () => {
        beforeEach(async () => {
            repository.getById.mockResolvedValue({ data: stored({ status: "Held", holdReason: "echoes-content" }) });
            repository.delete.mockResolvedValue({});
            await render({ status: "held", memory: { ...baseMemory, holdReason: "echoes-content" } });
            await click(el, "Discard");
        });

        it("reads Discarded", () => {
            expect(text(el)).toContain("Discarded");
        });

        it("leaves no buttons", () => {
            expect(buttonLabels(el)).toEqual([]);
        });
    });

    describe("Scenario: a not_saved result", () => {
        beforeEach(async () => {
            el = document.createElement("uai-remember-tool") as UaiRememberToolElement;
            el.status = "complete";
            el.result = {
                status: "not_saved",
                reason: "memory is full: merge or forget something first",
                reasonCode: "full",
            };
            document.body.appendChild(el);
            await el.updateComplete;
            await vi.waitFor(() => expect(text(el)).not.toMatch(/uaiMemoryNote_/));
        });

        // AC8
        it("reads Not saved with the reason from the translation files, not the model's English", () => {
            expect(text(el)).toContain("Not saved: This memory is full. Delete or edit a memory first.");
        });

        // AC8
        it("shows no buttons", () => {
            expect(buttonLabels(el)).toEqual([]);
        });
    });

    describe("Scenario: a space save by a Work agent", () => {
        beforeEach(async () => {
            repository.getById.mockResolvedValue({ data: stored({ spaceType: "user-agent" }) });
            await render({ status: "saved", memory: { ...baseMemory, spaceType: "user-agent" } });
        });

        // AC10
        it("shows no Move button", () => {
            expect(buttonLabels(el).some((l) => l?.startsWith("Move"))).toBe(false);
        });
    });

    describe("Scenario: Undo on a note whose memory was already deleted", () => {
        beforeEach(async () => {
            repository.delete.mockResolvedValue({ error: { status: 404, message: "Memory not found" } });
            await render({ status: "saved", memory: baseMemory, moveTarget });
            await click(el, "Undo");
        });

        // AC11
        it("shows the error in the note", () => {
            expect(errorText(el)).not.toBe("");
        });

        // AC12
        it("keeps the Undo button", () => {
            expect(buttonLabels(el)).toContain("Undo");
        });
    });

    describe("Scenario: a reopened chat whose memory was moved", () => {
        beforeEach(async () => {
            repository.getById.mockResolvedValue({ data: stored({ spaceType: "project", spaceKey: "p1" }) });
            await render({ status: "saved", memory: baseMemory, moveTarget });
        });

        // AC15
        it("reads Moved to the current layer from GET /{id}", () => {
            expect(text(el)).toContain("Moved to project memory");
        });

        it("no longer offers Move", () => {
            expect(buttonLabels(el)).toEqual(["Undo"]);
        });
    });

    describe("Scenario: a reopened chat whose memory was purged", () => {
        beforeEach(async () => {
            repository.getById.mockResolvedValue({ error: { status: 404, message: "gone" } });
            await render({ status: "saved", memory: baseMemory, moveTarget });
        });

        // AC16
        it("reads Removed", () => {
            expect(text(el)).toContain("Removed");
        });

        // AC16
        it("shows no buttons", () => {
            expect(buttonLabels(el)).toEqual([]);
        });
    });

    describe("Scenario: Undo is refused with a status the server sent", () => {
        beforeEach(async () => {
            repository.delete.mockResolvedValue({
                error: new UmbApiError("Bad Request", 400, {}, {
                    type: "Error",
                    title: "Layer full",
                    status: 400,
                    detail: "English from the server that must not show.",
                    operationStatus: "Full",
                } as never),
            });
            await render({ status: "saved", memory: baseMemory, moveTarget });
            await click(el, "Undo");
        });

        it("shows the translated reason, not the server's English", () => {
            expect(errorText(el)).toBe("This memory is full. Delete or edit a memory first.");
        });
    });

    describe("Scenario: the tool call failed with no result", () => {
        beforeEach(async () => {
            el = document.createElement("uai-remember-tool") as UaiRememberToolElement;
            el.status = "error";
            document.body.appendChild(el);
            await el.updateComplete;
            await vi.waitFor(() => expect(text(el)).not.toMatch(/uaiMemoryNote_/));
        });

        it("reads a failed note instead of staying on Updating memory", () => {
            expect(text(el)).toContain("The memory couldn't be updated.");
        });
    });

    describe("Scenario: memory text with markup", () => {
        beforeEach(async () => {
            const hostile = "<img src=x onerror=alert(1)>";
            repository.getById.mockResolvedValue({ data: stored({ text: hostile }) });
            await render({ status: "saved", memory: { ...baseMemory, text: hostile } });
        });

        it("renders it as text, not as an element", () => {
            expect(el.shadowRoot!.querySelector("img")).toBeNull();
        });
    });
});

describe("A memory that is private to someone else", () => {
    const hidden = { status: "saved", private: true, memory: { id: "0", text: "", spaceType: "user" } };

    it("says only that something was remembered", async () => {
        const note = document.createElement("uai-remember-tool") as UaiRememberToolElement;
        Object.assign(note, { status: "complete", result: hidden });
        document.body.appendChild(note);
        await note.updateComplete;

        expect(note.shadowRoot!.textContent!.replace(/\s+/g, " ").trim()).toBe("Something was remembered.");
        note.remove();
    });

    it("offers no actions and reads no memory", async () => {
        repository.getById.mockClear();
        const note = document.createElement("uai-remember-tool") as UaiRememberToolElement;
        Object.assign(note, { status: "complete", result: hidden });
        document.body.appendChild(note);
        await note.updateComplete;

        expect([note.shadowRoot!.querySelectorAll("uui-button").length, repository.getById.mock.calls.length]).toEqual([
            0, 0,
        ]);
        note.remove();
    });
});

describe("A private memory that wasn't saved", () => {
    it("says so, with no reason", async () => {
        const note = document.createElement("uai-remember-tool") as UaiRememberToolElement;
        Object.assign(note, { status: "complete", result: { status: "not_saved", private: true } });
        document.body.appendChild(note);
        await note.updateComplete;

        expect(note.shadowRoot!.textContent!.replace(/\s+/g, " ").trim()).toBe("Something wasn't remembered.");
        note.remove();
    });
});

describe("A held memory whose text is hidden, in a chat that isn't read-only", () => {
    // What a member who can't change the memory's space is sent, such as someone on one chat of a project.
    const hidden = { status: "held", memory: { id: "m1", text: "", spaceType: "project", spaceKey: "p1" } };

    beforeEach(async () => {
        repository.getById.mockResolvedValue({ error: { status: 404 } });
        el = document.createElement("uai-remember-tool") as UaiRememberToolElement;
        Object.assign(el, { status: "complete", result: hidden });
        document.body.appendChild(el);
        await el.updateComplete;
        // Let a read of the memory, if one is made, answer.
        await repository.getById.mock.results[0]?.value;
        await el.updateComplete;
        await vi.waitFor(() => expect(text(el)).not.toMatch(/uaiMemoryNote_/));
    });

    it("says it is held for the owner, not that it was removed", () => {
        expect(text(el).trim()).toBe("A note is held for the owner to check.");
    });

    it("offers no actions, from the start", async () => {
        repository.getById.mockReturnValue(new Promise(() => {}));
        const note = document.createElement("uai-remember-tool") as UaiRememberToolElement;
        Object.assign(note, { status: "complete", result: hidden });
        document.body.appendChild(note);
        await note.updateComplete;

        expect(buttonLabels(note)).toEqual([]);
    });

    it("doesn't read the memory", () => {
        expect(repository.getById).not.toHaveBeenCalled();
    });
});

describe("Who a saved note offers Move and Undo to", () => {
    const saved = { status: "saved", memory: baseMemory, moveTarget };
    const owners = ["Move to project", "Undo"];

    it.each([
        ["a Viewer, in a read-only chat", true, false, []],
        ["a Collaborator", false, true, owners],
        ["the owner, in their own chat or the sidebar", false, true, owners],
        ["someone who can change it, in an archived chat", true, true, owners],
        ["someone the server says can't, in a chat that isn't read-only", false, false, []],
    ])("%s", async (_who, readonly, canEdit, expected) => {
        repository.getById.mockResolvedValue({ data: stored({ canEdit }) });
        await render(saved, {}, readonly);

        expect(buttonLabels(el)).toEqual(expected);
    });

    it("nobody in a read-only chat, until the server has answered", async () => {
        repository.getById.mockReturnValue(new Promise(() => {}));
        const note = document.createElement("uai-remember-tool") as UaiRememberToolElement;
        Object.assign(note, { status: "complete", result: saved, readonly: true });
        document.body.appendChild(note);
        await note.updateComplete;

        expect(buttonLabels(note)).toEqual([]);
    });

    it("no longer someone lowered to Viewer while the note is on screen", async () => {
        repository.getById.mockResolvedValue({ data: stored({ canEdit: true }) });
        await render(saved);
        repository.getById.mockResolvedValue({ data: stored({ canEdit: false }) });

        el.readonly = true;

        await vi.waitFor(() => expect(buttonLabels(el)).toEqual([]));
    });
});

describe("A Collaborator lowered to Viewer while a note is on screen", () => {
    const saved = { status: "saved", memory: baseMemory, moveTarget };
    const editable = { data: stored({ canEdit: true }) };
    const deferred = () => {
        let resolve!: (value: unknown) => void;
        const promise = new Promise((r) => (resolve = r));
        return { promise, resolve };
    };
    const lower = async () => {
        el.readonly = true;
        await el.updateComplete;
    };
    const settle = async (promise: unknown) => {
        await promise;
        await el.updateComplete;
    };

    it("offers nothing while the new read is pending", async () => {
        repository.getById.mockResolvedValue(editable);
        await render(saved);
        repository.getById.mockReturnValue(new Promise(() => {}));

        await lower();

        expect(buttonLabels(el)).toEqual([]);
    });

    it("offers nothing when the new read fails", async () => {
        repository.getById.mockResolvedValue(editable);
        await render(saved);
        const failed = Promise.resolve({ error: { status: 500 } });
        repository.getById.mockReturnValue(failed);

        await lower();
        await settle(failed);

        expect(buttonLabels(el)).toEqual([]);
    });

    it("ignores a first read that answers after the second", async () => {
        const first = deferred();
        repository.getById.mockReturnValueOnce(first.promise);
        repository.getById.mockResolvedValue({ data: stored({ canEdit: false }) });
        el = document.createElement("uai-remember-tool") as UaiRememberToolElement;
        Object.assign(el, { status: "complete", result: saved });
        document.body.appendChild(el);
        await el.updateComplete;

        await lower();
        await settle(repository.getById.mock.results[1].value);
        first.resolve(editable);
        await settle(first.promise);

        expect(buttonLabels(el)).toEqual([]);
    });

    it("offers nothing when a Keep answers after the change", async () => {
        const held = { status: "held", memory: baseMemory };
        repository.getById.mockResolvedValue({ data: stored({ canEdit: true, status: "Held" }) });
        await render(held);
        const keep = deferred();
        repository.keep.mockReturnValue(keep.promise);
        el.shadowRoot!.querySelector('uui-button[label^="Keep"]')!.dispatchEvent(new Event("click"));
        repository.getById.mockReturnValue(new Promise(() => {}));

        await lower();
        keep.resolve({ data: stored({ canEdit: true }) });
        await settle(keep.promise);
        await el.updateComplete;

        expect(buttonLabels(el)).toEqual([]);
    });
});
