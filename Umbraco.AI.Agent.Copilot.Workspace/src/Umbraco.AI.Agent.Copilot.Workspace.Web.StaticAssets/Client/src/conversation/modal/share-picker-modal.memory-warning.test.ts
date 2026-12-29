// MEM-14 — Project memory (AC10)
import { beforeAll, describe, expect, it, vi } from "vitest";
import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import { umbLocalizationRegistry } from "@umbraco-cms/backoffice/localization";
import { UmbControllerHostElementMixin } from "@umbraco-cms/backoffice/controller-api";
import { manifests as localizations } from "../../lang/manifests.js";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { uaiShareMemoryWarningKey } from "./share-picker-modal.helpers.js";
import { uaiShareHasMemory } from "../workspace/conversation-context-panel.helpers.js";
import "./share-picker-modal.element.js";
import type { UaiSharePickerModalElement } from "./share-picker-modal.element.js";

class Host extends UmbControllerHostElementMixin(HTMLElement) {}
customElements.define("uai-test-share-picker-host", Host);

async function openPicker(data: Record<string, unknown>) {
    const modal = document.createElement("uai-copilot-workspace-share-picker-modal") as UaiSharePickerModalElement;
    (modal as unknown as { data: unknown }).data = { title: "Q1", hasAttachments: false, ...data };
    document.body.appendChild(modal);
    await modal.updateComplete;
    return modal;
}

const warning = (modal: Element) => modal.shadowRoot!.querySelector("#memory-warning")?.textContent?.trim();

beforeAll(async () => {
    if (!HTMLElement.prototype.attachInternals) {
        HTMLElement.prototype.attachInternals = function () {
            return { setValidity: vi.fn(), setFormValue: vi.fn(), form: null } as unknown as ElementInternals;
        };
    }
    umbExtensionsRegistry.registerMany(localizations);
    await umbLocalizationRegistry.loadLanguage("en");
    await vi.waitFor(() => {
        const en = umbLocalizationRegistry.localizations.get("en") as unknown as Record<string, unknown> | undefined;
        expect(en?.["uaiCopilotWorkspace_shareMemoryWarning"]).toBeDefined();
    });
});

describe("Feature: share warning mentions memory", () => {
    describe("Scenario: the owner shares a chat in a project with memories", () => {
        // AC10
        it("warns that the recipient will see replies shaped by the owner's memory", async () => {
            const hasMemory = uaiShareHasMemory([], true);
            const modal = await openPicker({ hasMemory });
            expect(warning(modal)).toContain("replies shaped by your memory");
        });
    });

    describe("Scenario: the owner shares a chat with no memory", () => {
        it("shows no memory warning", async () => {
            const modal = await openPicker({ hasMemory: uaiShareHasMemory([], false) });
            expect(warning(modal)).toBeUndefined();
        });

        it("has no warning key", () => {
            expect(uaiShareMemoryWarningKey(false)).toBeUndefined();
        });
    });

    describe("Scenario: the chat itself holds memories", () => {
        it("counts them", () => {
            expect(uaiShareHasMemory([{} as never], false)).toBe(true);
        });
    });
});

describe("Feature: the warning when sharing a project with memory", () => {
    const pick = async (modal: UaiSharePickerModalElement, role: string) => {
        const select = modal.shadowRoot!.querySelector("#role") as HTMLElement & { value: string };
        select.value = role;
        select.dispatchEvent(new UmbChangeEvent());
        await modal.updateComplete;
    };
    const open = () => openPicker({ kind: "project", viewerUpdates: false, hasMemory: true });

    it("says a viewer can see it and will see replies shaped by it", async () => {
        expect(warning(await open())).toBe(
            "This project has memory. The person you share with can see it, and will see replies shaped by it.",
        );
    });

    it("says a collaborator can see it and change it", async () => {
        const modal = await open();
        await pick(modal, "Collaborator");
        expect(warning(modal)).toBe("This project has memory. The person you share with can see it and change it.");
    });

    it("says nothing for a project with no memory", async () => {
        expect(warning(await openPicker({ kind: "project", hasMemory: false }))).toBeUndefined();
    });
});
