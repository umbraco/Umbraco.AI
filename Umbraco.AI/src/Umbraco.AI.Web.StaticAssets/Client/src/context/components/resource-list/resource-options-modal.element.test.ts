// MT10 (AC2, AC3, AC4, AC6, AC7, AC9), MT11 (AC3), MT12 (AC1-AC3), MT13 (AC1, AC2): the resource modal.
//
// The real <uai-resource-options-modal> is rendered and driven through its data and its settings editor's
// change event. The size check is stubbed at the generated SDK, the boundary the other specs use.
// Assumed names (rename here if the build differs):
// - SDK call `ContextResourceTypesService.measureContextResource({ path: { id }, body: { settings } })`
//   resolving `{ data: { characters, words, status, detail, alwaysLimitCharacters } }`
// - resource type model gains `defaultInjectionMode: "Always" | "OnDemand"`
// - the Size row is `#size`, the Always warning is `#always-warning`, the description's validation
//   message is `.description-error`, and the Add/Save button is the primary `uui-button`
// - the modal holds Media settings as `{ media: [{ mediaKey }] }`, and the settings editor
//   (`uai-model-editor`) reports changes as `change` events with `detail.model`
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from "vitest";

const measure = vi.fn();
const tryExecuteOptions = vi.fn();
vi.mock("../../../api/sdk.gen.js", () => ({
    ContextResourceTypesService: { measureContextResource: (...args: unknown[]) => measure(...args) },
}));
vi.mock("@umbraco-cms/backoffice/resources", () => ({
    tryExecute: async (_host: unknown, promise: Promise<unknown>, options?: unknown) => {
        tryExecuteOptions(options);
        return promise;
    },
}));

import { umbLocalizationManager } from "@umbraco-cms/backoffice/localization-api";
import "@umbraco-cms/backoffice/localization";
import en from "../../../lang/en.js";
import "./resource-options-modal.element.js";
import type { UaiResourceOptionsModalElement } from "./resource-options-modal.element.js";

beforeAll(() => {
    // Real English text, so the Size row reads as an editor sees it. The dictionary is flat: `section_key`.
    const flat: Record<string, unknown> = { $code: "en", $dir: "ltr" };
    for (const [section, terms] of Object.entries(en as Record<string, Record<string, unknown>>)) {
        for (const [key, value] of Object.entries(terms)) flat[`${section}_${key}`] = value;
    }
    umbLocalizationManager.registerLocalization(flat as never);
    if (!HTMLElement.prototype.attachInternals) {
        HTMLElement.prototype.attachInternals = function () {
            return {
                setValidity: vi.fn(),
                setFormValue: vi.fn(),
                checkValidity: () => true,
                form: null,
            } as unknown as ElementInternals;
        };
    }
});

const mediaType = { id: "media", name: "Media", defaultInjectionMode: "OnDemand", settingsSchema: null };
const textType = { id: "text", name: "Text", defaultInjectionMode: "Always", settingsSchema: null };
const pickedFile = { media: [{ mediaKey: "11111111-1111-1111-1111-111111111111" }] };

function measurement(overrides: Record<string, unknown> = {}) {
    return {
        data: {
            characters: 5000,
            words: 800,
            status: "ok",
            detail: "Read from Marketing-Playbook-2026.pdf, 42 pages.",
            alwaysLimitCharacters: 20000,
            ...overrides,
        },
    };
}

interface OpenOptions {
    resourceType?: Record<string, unknown>;
    resource?: { name: string; description: string | null; settings: Record<string, unknown>; injectionMode: string };
}

async function openModal(opts: OpenOptions = {}) {
    const el = document.createElement("uai-resource-options-modal") as UaiResourceOptionsModalElement;
    el.data = { resourceType: opts.resourceType ?? mediaType, resource: opts.resource } as never;
    el.modalContext = { submit: vi.fn(), reject: vi.fn(), setValue: vi.fn(), getValue: vi.fn() } as never;
    document.body.appendChild(el);
    await settle(el);
    return el;
}

async function settle(el: UaiResourceOptionsModalElement) {
    await vi.advanceTimersByTimeAsync(0);
    await el.updateComplete;
}

async function changeSettings(el: UaiResourceOptionsModalElement, model: Record<string, unknown>) {
    el.shadowRoot!.querySelector("uai-model-editor")!.dispatchEvent(new CustomEvent("change", { detail: { model } }));
    await el.updateComplete;
}

const text = (el: HTMLElement, selector: string) => el.shadowRoot!.querySelector(selector)?.textContent?.trim();
const addButton = (el: HTMLElement) => el.shadowRoot!.querySelector('uui-button[look="primary"]') as HTMLElement;
const injectionSelect = (el: HTMLElement) =>
    el.shadowRoot!.getElementById("injectionMode") as HTMLElement & { value: string };

// Feature: the resource modal
describe("Feature: resource options modal", () => {
    beforeEach(() => {
        vi.useFakeTimers();
        measure.mockReset();
        tryExecuteOptions.mockReset();
        measure.mockResolvedValue(measurement());
    });

    afterEach(() => {
        document.body.innerHTML = "";
        vi.useRealTimers();
    });

    describe("Scenario: the modal is open on a Media resource with a readable file", () => {
        let el: UaiResourceOptionsModalElement;

        beforeEach(async () => {
            el = await openModal({
                resource: {
                    name: "Playbook",
                    description: "Brand rules",
                    settings: pickedFile,
                    injectionMode: "OnDemand",
                },
            });
        });

        it("shows the word count in the Size row", () => {
            expect(text(el, "#size")).toContain("About 800 words");
        });

        it("shows the detail line in the Size row", () => {
            expect(text(el, "#size")).toContain("Read from Marketing-Playbook-2026.pdf, 42 pages.");
        });
    });

    describe("Scenario: the size check has not returned yet", () => {
        it('shows "Measuring…"', async () => {
            measure.mockReturnValue(new Promise(() => {}));

            const el = await openModal({
                resource: {
                    name: "Playbook",
                    description: "Brand rules",
                    settings: pickedFile,
                    injectionMode: "OnDemand",
                },
            });

            expect(text(el, "#size")).toContain("Measuring…");
        });
    });

    describe("Scenario: the settings change after the modal opened", () => {
        let el: UaiResourceOptionsModalElement;

        beforeEach(async () => {
            el = await openModal({
                resource: {
                    name: "Playbook",
                    description: "Brand rules",
                    settings: pickedFile,
                    injectionMode: "OnDemand",
                },
            });
            measure.mockClear();
            await changeSettings(el, pickedFile);
        });

        it("does not check again before 500 ms have passed", async () => {
            await vi.advanceTimersByTimeAsync(499);

            expect(measure).not.toHaveBeenCalled();
        });

        it("checks again 500 ms after the last change", async () => {
            await vi.advanceTimersByTimeAsync(500);

            expect(measure).toHaveBeenCalledTimes(1);
        });

        it("restarts the wait when the settings change again", async () => {
            await vi.advanceTimersByTimeAsync(300);
            await changeSettings(el, pickedFile);
            await vi.advanceTimersByTimeAsync(300);

            expect(measure).not.toHaveBeenCalled();
        });
    });

    describe("Scenario: a Text resource is open", () => {
        it('shows "About N words" in the Size row', async () => {
            measure.mockResolvedValue(measurement({ words: 120, detail: null }));

            const el = await openModal({
                resourceType: textType,
                resource: { name: "Voice", description: null, settings: { content: "Hello" }, injectionMode: "Always" },
            });

            expect(text(el, "#size")).toContain("About 120 words");
        });
    });

    describe("Scenario: a new Media resource is added", () => {
        it("starts with Injection Mode On-Demand", async () => {
            const el = await openModal({ resourceType: mediaType });

            expect(injectionSelect(el).value).toBe("OnDemand");
        });
    });

    describe("Scenario: a new Text resource is added", () => {
        it("starts with Injection Mode Always", async () => {
            const el = await openModal({ resourceType: textType });

            expect(injectionSelect(el).value).toBe("Always");
        });
    });

    describe("Scenario: a saved Media resource is edited with Always", () => {
        it("keeps the saved Injection Mode", async () => {
            const el = await openModal({
                resource: { name: "Playbook", description: null, settings: pickedFile, injectionMode: "Always" },
            });

            expect(injectionSelect(el).value).toBe("Always");
        });
    });

    describe("Scenario: On-Demand with an empty description", () => {
        let el: UaiResourceOptionsModalElement;

        beforeEach(async () => {
            el = await openModal({ resourceType: mediaType });
        });

        it("disables Add", () => {
            expect(addButton(el).hasAttribute("disabled")).toBe(true);
        });
    });

    describe("Scenario: Always with an empty description", () => {
        it("keeps Add enabled", async () => {
            const el = await openModal({ resourceType: textType });

            expect(addButton(el).hasAttribute("disabled")).toBe(false);
        });
    });

    describe("Scenario: Always and the measured size is under the limit", () => {
        it("shows no warning", async () => {
            measure.mockResolvedValue(measurement({ characters: 5000, words: 800 }));

            const el = await openModal({
                resource: { name: "Playbook", description: null, settings: pickedFile, injectionMode: "Always" },
            });

            expect(el.shadowRoot!.querySelector("#always-warning")).toBeNull();
        });
    });

    describe("Scenario: Always and the measured size is over the limit", () => {
        it("shows the warning under Injection Mode", async () => {
            measure.mockResolvedValue(measurement({ characters: 112350, words: 18412 }));

            const el = await openModal({
                resource: { name: "Playbook", description: null, settings: pickedFile, injectionMode: "Always" },
            });

            expect(el.shadowRoot!.querySelector("#always-warning")).not.toBeNull();
        });
    });

    // Sad path

    describe("Scenario: the size check returned a status with no words", () => {
        const savedMedia = {
            name: "Playbook",
            description: "Brand rules",
            settings: pickedFile,
            injectionMode: "OnDemand",
        };

        it('shows "Too large to read (over 50 MB)" for tooLarge', async () => {
            measure.mockResolvedValue(measurement({ status: "tooLarge", characters: null, words: null, detail: null }));

            const el = await openModal({ resource: savedMedia });

            expect(text(el, "#size")).toContain("Too large to read (over 50 MB)");
        });

        it('shows "Size unknown" for failed', async () => {
            measure.mockResolvedValue(measurement({ status: "failed", characters: null, words: null, detail: null }));

            const el = await openModal({ resource: savedMedia });

            expect(text(el, "#size")).toContain("Size unknown");
        });

        it('shows "Size unknown" when the request errors', async () => {
            measure.mockResolvedValue({ error: new Error("boom") });

            const el = await openModal({ resource: savedMedia });

            expect(text(el, "#size")).toContain("Size unknown");
        });

        it('shows "No text found" and the detail line for empty', async () => {
            measure.mockResolvedValue(
                measurement({ status: "empty", characters: 0, words: 0, detail: "Scanned.pdf has no text." }),
            );

            const el = await openModal({ resource: savedMedia });

            expect(text(el, "#size")).toContain("No text found");
            expect(text(el, "#size")).toContain("Scanned.pdf has no text.");
        });
    });

    describe("Scenario: the size check is sent", () => {
        const resource = { name: "Playbook", description: null, settings: pickedFile, injectionMode: "OnDemand" };

        it("sends the resource type id and the current settings", async () => {
            await openModal({ resource });

            expect(measure).toHaveBeenCalledWith({ path: { id: "media" }, body: { settings: pickedFile } });
        });

        it("asks for no error toast", async () => {
            await openModal({ resource });

            expect(tryExecuteOptions).toHaveBeenCalledWith({ disableNotifications: true });
        });
    });

    describe("Scenario: an older size check returns after a newer one", () => {
        it("keeps the newer answer", async () => {
            let resolveOld!: (value: unknown) => void;
            measure.mockReturnValueOnce(new Promise((resolve) => (resolveOld = resolve)));
            measure.mockResolvedValueOnce(measurement({ words: 800 }));

            const el = await openModal({
                resource: { name: "Playbook", description: null, settings: pickedFile, injectionMode: "OnDemand" },
            });
            await changeSettings(el, pickedFile);
            await vi.advanceTimersByTimeAsync(500);
            resolveOld(measurement({ words: 5 }));
            await settle(el);

            expect(text(el, "#size")).toContain("About 800 words");
        });
    });

    describe("Scenario: a Media resource with no file picked", () => {
        it('shows "Pick a file to see its size"', async () => {
            const el = await openModal({ resourceType: mediaType });

            expect(text(el, "#size")).toContain("Pick a file to see its size");
        });

        it("does not ask the server for the size", async () => {
            await openModal({ resourceType: mediaType });

            expect(measure).not.toHaveBeenCalled();
        });
    });

    describe("Scenario: the size check returned unavailable", () => {
        it('shows "You can\'t read this file"', async () => {
            measure.mockResolvedValue(
                measurement({ status: "unavailable", characters: null, words: null, detail: null }),
            );

            const el = await openModal({
                resource: {
                    name: "Playbook",
                    description: "Brand rules",
                    settings: pickedFile,
                    injectionMode: "OnDemand",
                },
            });

            expect(text(el, "#size")).toContain("You can't read this file");
        });
    });

    describe("Scenario: On-Demand with an empty description that has been touched", () => {
        it('shows "Add a description so the AI knows when to read this."', async () => {
            const el = await openModal({
                resource: { name: "Playbook", description: null, settings: pickedFile, injectionMode: "OnDemand" },
            });

            el.shadowRoot!.getElementById("description")!.dispatchEvent(new Event("blur"));
            await el.updateComplete;

            expect(text(el, ".description-error")).toBe("Add a description so the AI knows when to read this.");
        });
    });

    describe("Scenario: On-Demand with an empty description that has not been touched", () => {
        it("shows no description error", async () => {
            const el = await openModal({
                resource: { name: "Playbook", description: null, settings: pickedFile, injectionMode: "OnDemand" },
            });

            expect(el.shadowRoot!.querySelector(".description-error")).toBeNull();
        });
    });

    describe("Scenario: Always and over the limit, the warning text", () => {
        const alwaysResource = {
            name: "Playbook",
            description: null,
            settings: pickedFile,
            injectionMode: "Always",
        };

        it("states the limit in words", async () => {
            measure.mockResolvedValue(measurement({ characters: 112350, words: 18412 }));

            const el = await openModal({ resource: alwaysResource });

            const text = el.shadowRoot!.querySelector("#always-warning")!.textContent!;
            expect(text).toContain(`first ${(3278).toLocaleString()} words`);
        });

        it("states the limit in characters when there is no word count", async () => {
            measure.mockResolvedValue(measurement({ characters: 112350, words: null }));

            const el = await openModal({ resource: alwaysResource });

            const text = el.shadowRoot!.querySelector("#always-warning")!.textContent!;
            expect(text).toContain(`first ${(20000).toLocaleString()} characters`);
        });
    });

    describe("Scenario: the same oversized resource set to On-Demand", () => {
        it("shows no warning", async () => {
            measure.mockResolvedValue(measurement({ characters: 112350, words: 18412 }));

            const el = await openModal({
                resource: {
                    name: "Playbook",
                    description: "Brand rules",
                    settings: pickedFile,
                    injectionMode: "OnDemand",
                },
            });

            expect(el.shadowRoot!.querySelector("#always-warning")).toBeNull();
        });
    });
});
