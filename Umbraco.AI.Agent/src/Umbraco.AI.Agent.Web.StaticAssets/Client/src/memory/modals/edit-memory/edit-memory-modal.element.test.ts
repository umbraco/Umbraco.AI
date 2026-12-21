// MEM-13 (AC2-AC6): the edit memory dialog
import { afterEach, beforeAll, describe, expect, it, vi } from "vitest";
import { UmbObjectState } from "@umbraco-cms/backoffice/observable-api";
import { UmbApiError } from "@umbraco-cms/backoffice/resources";
import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import { umbLocalizationRegistry } from "@umbraco-cms/backoffice/localization";
import { manifests as localizations } from "../../../lang/manifests.js";
import type { UaiMemoryModel } from "../../types.js";

// Stub at the real boundary: the repository that calls the server.
const update = vi.fn();
const move = vi.fn();
vi.mock("../../repository/memory.repository.js", () => ({
    UaiMemoryRepository: class {
        update = update;
        move = move;
    },
}));

import "./edit-memory-modal.element.js";
import type { UaiEditMemoryModalElement } from "./edit-memory-modal.element.js";
import type { UaiEditMemoryModalData } from "./edit-memory-modal.token.js";

beforeAll(async () => {
    if (!HTMLElement.prototype.attachInternals) {
        HTMLElement.prototype.attachInternals = function () {
            return { setValidity: vi.fn(), setFormValue: vi.fn(), form: null } as unknown as ElementInternals;
        };
    }
    umbExtensionsRegistry.registerMany(localizations);
    await umbLocalizationRegistry.loadLanguage("en");
});

afterEach(() => {
    document.body.innerHTML = "";
    update.mockReset();
    move.mockReset();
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

async function openDialog(withMemory: UaiMemoryModel = memory, extra: Partial<UaiEditMemoryModalData> = {}) {
    const submit = vi.fn();
    const reject = vi.fn();
    const state = new UmbObjectState<unknown>({});
    const el = document.createElement("uai-edit-memory-modal") as UaiEditMemoryModalElement;
    el.data = { memory: withMemory, ...extra };
    el.modalContext = {
        value: state.asObservable(),
        setValue: (v: unknown) => state.setValue(v),
        submit,
        reject,
    } as never;
    document.body.appendChild(el);
    await el.updateComplete;
    return { el, submit, reject };
}

const textarea = (el: HTMLElement) => el.shadowRoot!.querySelector("uui-textarea") as HTMLElement & { value: string };
const saveButton = (el: HTMLElement) =>
    el.shadowRoot!.querySelector('uui-button[look="primary"]') as HTMLElement & { disabled: boolean };
const counter = (el: HTMLElement) => el.shadowRoot!.querySelector(".counter") as HTMLElement;

async function typeText(el: UaiEditMemoryModalElement, text: string) {
    const area = textarea(el);
    area.value = text;
    area.dispatchEvent(new Event("input"));
    await el.updateComplete;
}

describe("Feature: edit a memory", () => {
    describe("Scenario: picking a date", () => {
        // Given a memory with no end date; When the user picks 01-03-2027 and saves
        it("AC2: saves the date and hands back the saved memory", async () => {
            const saved = { ...memory, expiresAt: "2027-03-02T00:00:00Z" };
            update.mockResolvedValue({ data: saved });
            const { el, submit } = await openDialog();
            const input = el.shadowRoot!.querySelector("#expires") as HTMLInputElement;
            input.value = "2027-03-01";
            input.dispatchEvent(new Event("input"));
            await el.updateComplete;
            saveButton(el).dispatchEvent(new Event("click"));
            await vi.waitFor(() => expect(submit).toHaveBeenCalled());
            expect(update).toHaveBeenCalledWith("m1", {
                text: "Prefers short answers",
                expiresAt: "2027-03-02T00:00:00Z",
            });
            expect(el.value).toEqual({ memory: saved });
        });
    });

    describe("Scenario: saving a memory that already has an end date", () => {
        it("shows the chosen day and sends the same stored end back on every save", async () => {
            const stored = { ...memory, expiresAt: "2027-03-02T00:00:00Z" };
            update.mockResolvedValue({ data: stored });
            const sent: unknown[] = [];
            for (let i = 0; i < 2; i++) {
                const { el, submit } = await openDialog(stored);
                expect((el.shadowRoot!.querySelector("#expires") as HTMLInputElement).value).toBe("2027-03-01");
                saveButton(el).dispatchEvent(new Event("click"));
                await vi.waitFor(() => expect(submit).toHaveBeenCalled());
                sent.push(update.mock.calls[i][1].expiresAt);
            }
            expect(sent).toEqual(["2027-03-02T00:00:00Z", "2027-03-02T00:00:00Z"]);
        });
    });

    describe("Scenario: the text is over 300 characters", () => {
        it("AC3: Save is disabled at 301 characters", async () => {
            const { el } = await openDialog();
            await typeText(el, "a".repeat(301));
            expect(saveButton(el).disabled).toBe(true);
        });

        it("AC3: Save is enabled at exactly 300 characters", async () => {
            const { el } = await openDialog();
            await typeText(el, "a".repeat(300));
            expect(saveButton(el).disabled).toBe(false);
        });

        it("AC4: the counter turns red at 301 characters", async () => {
            const { el } = await openDialog();
            await typeText(el, "a".repeat(301));
            expect(counter(el).classList.contains("over")).toBe(true);
            expect(counter(el).textContent).toContain("301 / 300");
        });
    });

    describe("Scenario: the Memory field is invalid", () => {
        it("is flagged invalid over 300 characters and not at 300", async () => {
            const { el } = await openDialog();
            const invalid = () => el.shadowRoot!.querySelector("umb-property-layout")!.hasAttribute("invalid");
            await typeText(el, "a".repeat(300));
            expect(invalid()).toBe(false);
            await typeText(el, "a".repeat(301));
            expect(invalid()).toBe(true);
        });
    });

    describe("Scenario: the text is empty", () => {
        it("AC5: Save is disabled", async () => {
            const { el } = await openDialog();
            await typeText(el, "");
            expect(saveButton(el).disabled).toBe(true);
        });
    });

    describe("Scenario: the server refuses the text", () => {
        // Given the server answers 400 with a problem detail
        it("AC6: shows the reason under the field and keeps the dialog open", async () => {
            update.mockResolvedValue({
                error: new UmbApiError("Bad Request", 400, {}, {
                    title: "Bad",
                    detail: "English from the server that must not show.",
                    operationStatus: "SecretRefused",
                    status: 400,
                    type: "x",
                } as never),
            });
            const { el, submit } = await openDialog();
            await typeText(el, "sk-" + "a".repeat(40));
            saveButton(el).dispatchEvent(new Event("click"));
            await vi.waitFor(() => expect(el.shadowRoot!.querySelector(".error")).not.toBeNull());
            expect(el.shadowRoot!.querySelector(".error")!.textContent).toContain("This looks like a secret");
            expect(el.shadowRoot!.querySelector(".error")!.textContent).not.toContain("English from the server");
            expect(submit).not.toHaveBeenCalled();
        });
    });
});

describe("Feature: move a memory from the edit dialog", () => {
    const agentMemory: UaiMemoryModel = { ...memory, spaceType: "user-agent", agentId: "a1" };
    const toAboutYou = {
        currentPlace: "Content Assistant only",
        moveOptions: [{ label: "Every agent", target: { spaceType: "user", spaceKey: "u1", agentId: "a1" } }],
    };
    const usedBy = (el: HTMLElement) => el.shadowRoot!.querySelector("#used-by") as HTMLElement | null;

    async function pickMove(el: UaiEditMemoryModalElement) {
        const select = usedBy(el) as HTMLElement & { value: string };
        select.value = "0";
        select.dispatchEvent(new Event("change"));
        await el.updateComplete;
    }

    describe("Scenario: nowhere to move it", () => {
        it("has no Used by field", async () => {
            const { el } = await openDialog();
            expect(usedBy(el)).toBeNull();
        });
    });

    describe("Scenario: moving an agent memory to About you", () => {
        it("saves the edit, then moves it, and hands back the moved memory", async () => {
            const moved = { ...agentMemory, spaceType: "user", agentId: null };
            update.mockResolvedValue({ data: agentMemory });
            move.mockResolvedValue({ data: moved });
            const { el, submit } = await openDialog(agentMemory, toAboutYou);
            await pickMove(el);
            saveButton(el).dispatchEvent(new Event("click"));
            await vi.waitFor(() => expect(submit).toHaveBeenCalled());
            expect(move).toHaveBeenCalledWith("m1", toAboutYou.moveOptions[0].target);
            expect(el.value).toEqual({ memory: moved, moved: true });
        });
    });

    describe("Scenario: the move is refused", () => {
        it("stays open with the reason, and closing still hands back the saved edit", async () => {
            update.mockResolvedValue({ data: agentMemory });
            move.mockResolvedValue({
                error: new UmbApiError(
                    "Bad Request",
                    400,
                    {},
                    {
                        type: "Error",
                        title: "About you not allowed",
                        status: 400,
                        detail: "English from the server that must not show.",
                        operationStatus: "AboutYouNotAllowed",
                    },
                ),
            });
            const { el, submit, reject } = await openDialog(agentMemory, toAboutYou);
            await pickMove(el);
            saveButton(el).dispatchEvent(new Event("click"));
            await vi.waitFor(() => expect(el.shadowRoot!.querySelector('[role="alert"]')).not.toBeNull());
            expect(el.shadowRoot!.querySelector('[role="alert"]')!.textContent).toContain(
                "Personal memory is switched off",
            );
            expect(submit).not.toHaveBeenCalled();
            (el.shadowRoot!.querySelector('uui-button:not([look="primary"])') as HTMLElement).dispatchEvent(
                new Event("click"),
            );
            expect(submit).toHaveBeenCalled();
            expect(reject).not.toHaveBeenCalled();
            expect(el.value).toEqual({ memory: agentMemory });
        });
    });
});
