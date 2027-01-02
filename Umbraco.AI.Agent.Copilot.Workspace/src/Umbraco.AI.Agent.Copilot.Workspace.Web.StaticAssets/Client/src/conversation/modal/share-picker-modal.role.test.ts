import { afterEach, beforeAll, describe, expect, it, vi } from "vitest";
import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import { umbLocalizationRegistry } from "@umbraco-cms/backoffice/localization";
import { UmbControllerHostElementMixin } from "@umbraco-cms/backoffice/controller-api";
import { UmbBasicState } from "@umbraco-cms/backoffice/observable-api";
import { manifests as localizations } from "../../lang/manifests.js";
import "./share-picker-modal.element.js";
import { uaiCanPickShareRecipient } from "./share-picker-modal.helpers.js";
import type { UaiSharePickerModalElement } from "./share-picker-modal.element.js";

class Host extends UmbControllerHostElementMixin(HTMLElement) {}
customElements.define("uai-test-share-role-host", Host);

async function openPicker(data: Record<string, unknown> = {}) {
    const modal = document.createElement("uai-copilot-workspace-share-picker-modal") as UaiSharePickerModalElement;
    (modal as unknown as { data: unknown }).data = { title: "Q1", hasAttachments: false, ...data };
    document.body.appendChild(modal);
    await modal.updateComplete;
    return modal;
}

async function choose(modal: UaiSharePickerModalElement, id: string, value: string) {
    const select = modal.shadowRoot!.querySelector(`#${id}`) as HTMLElement & { value: string };
    Object.defineProperty(select, "value", { value, writable: true, configurable: true });
    select.dispatchEvent(new Event("change"));
    await modal.updateComplete;
}

/** Picks a person the way the user picker would, then submits, returning what the modal resolved. */
async function submit(modal: UaiSharePickerModalElement) {
    const element = modal as unknown as { _recipient: unknown; updateComplete: Promise<unknown> };
    const setValue = vi.fn();
    modal.modalContext = { setValue, submit: vi.fn(), value: new UmbBasicState({}).asObservable() } as never;
    element._recipient = { unique: "user-1", name: "Priya Shah" };
    await element.updateComplete;
    modal.shadowRoot!.querySelector("#submit")!.dispatchEvent(new Event("click"));
    return setValue.mock.calls[0]?.[0];
}

const updates = (modal: Element) => modal.shadowRoot!.querySelector("#updates");
const warning = (modal: Element) => modal.shadowRoot!.querySelector("#memory-warning")?.textContent?.trim();

beforeAll(async () => {
    // happy-dom lacks it, and the backoffice router asks about it on every click.
    vi.stubGlobal("SVGAElement", class {});
    vi.stubGlobal("fetch", () => Promise.resolve(new Response("", { status: 404 })));
    if (!HTMLElement.prototype.attachInternals) {
        HTMLElement.prototype.attachInternals = function () {
            return { setValidity: vi.fn(), setFormValue: vi.fn(), form: null } as unknown as ElementInternals;
        };
    }
    umbExtensionsRegistry.registerMany(localizations);
    await umbLocalizationRegistry.loadLanguage("en");
    await vi.waitFor(() => {
        const en = umbLocalizationRegistry.localizations.get("en") as unknown as Record<string, unknown> | undefined;
        expect(en?.["uaiCopilotWorkspace_shareRoleLabel"]).toBeDefined();
    });
});

afterEach(() => {
    document.body.innerHTML = "";
});

describe("Feature: choosing a role in the share picker", () => {
    describe("Scenario: Collaborator", () => {
        it("shares as Collaborative", async () => {
            const modal = await openPicker();
            await choose(modal, "role", "Collaborator");
            expect(await submit(modal)).toEqual({ recipientUserKey: "user-1", scopeMode: "Collaborative" });
        });

        it("offers no Updates field", async () => {
            const modal = await openPicker();
            await choose(modal, "role", "Collaborator");
            expect(updates(modal)).toBeNull();
        });

        it("warns that they can change the chat's memory", async () => {
            const modal = await openPicker({ hasMemory: true, hasChatMemory: true });
            await choose(modal, "role", "Collaborator");
            expect(warning(modal)).toContain("change it");
        });

        it("claims no access to the project's memory when the chat has none of its own", async () => {
            const modal = await openPicker({ hasMemory: true, hasChatMemory: false });
            await choose(modal, "role", "Collaborator");
            expect(warning(modal)).toContain("replies shaped by your memory");
        });
    });

    describe("Scenario: Viewer", () => {
        it("opens as a Viewer with a snapshot", async () => {
            const modal = await openPicker();
            expect(updates(modal)).not.toBeNull();
            expect(await submit(modal)).toEqual({ recipientUserKey: "user-1", scopeMode: "Snapshot" });
        });

        it("shares as Live when Updates says so", async () => {
            const modal = await openPicker();
            await choose(modal, "updates", "Live");
            expect(await submit(modal)).toEqual({ recipientUserKey: "user-1", scopeMode: "Live" });
        });
    });

    describe("Scenario: a target without snapshots (a project)", () => {
        it("shares a Viewer as Live, with no Updates field", async () => {
            const modal = await openPicker({ viewerUpdates: false });
            expect(updates(modal)).toBeNull();
            expect(await submit(modal)).toEqual({ recipientUserKey: "user-1", scopeMode: "Live" });
        });
    });

    describe("Scenario: people who can't be picked", () => {
        it("excludes them whatever the casing of their key", () => {
            expect(uaiCanPickShareRecipient("ABC", ["abc"])).toBe(false);
            expect(uaiCanPickShareRecipient("def", ["abc"])).toBe(true);
        });
    });

    describe("Scenario: choosing someone who already has a share", () => {
        const currentShares = [
            { userKey: "user-1", scopeMode: "Collaborative" },
            { userKey: "user-2", scopeMode: "Live" },
        ];
        const pick = async (modal: UaiSharePickerModalElement, unique: string) => {
            (modal as unknown as { _recipient: unknown })._recipient = { unique, name: unique };
            await modal.updateComplete;
        };
        const resolved = async (modal: UaiSharePickerModalElement) => {
            const setValue = vi.fn();
            modal.modalContext = { setValue, submit: vi.fn(), value: new UmbBasicState({}).asObservable() } as never;
            modal.shadowRoot!.querySelector("#submit")!.dispatchEvent(new Event("click"));
            return setValue.mock.calls[0]?.[0]?.scopeMode;
        };

        it.each([
            ["user-1", "Collaborative"],
            ["user-2", "Live"],
        ])("starts from %s's current access", async (unique, scopeMode) => {
            const modal = await openPicker({ currentShares });
            await pick(modal, unique);
            expect(await resolved(modal)).toBe(scopeMode);
        });

        it("goes back to the default for a new person picked afterwards", async () => {
            const modal = await openPicker({ currentShares });
            await pick(modal, "user-1");
            await pick(modal, "new-person");
            expect(await resolved(modal)).toBe("Snapshot");
        });
    });
});

describe("Feature: sharing a project", () => {
    const banner = (modal: Element) => modal.shadowRoot!.querySelector("#project-notice")?.textContent?.trim();

    it("warns that the person will see every chat", async () => {
        const modal = await openPicker({ kind: "project", viewerUpdates: false });

        expect(banner(modal)).toContain("They'll see every chat in this project, including existing ones");
    });

    it("gives no such warning for a chat", async () => {
        expect(banner(await openPicker())).toBeUndefined();
    });

    it("says a project's attachments are what they will see", async () => {
        const modal = await openPicker({ kind: "project", hasAttachments: true });

        expect(modal.shadowRoot!.textContent).toContain("referenced in this project");
    });

    it("describes a viewer of a project", async () => {
        const modal = await openPicker({ kind: "project", viewerUpdates: false });

        await choose(modal, "role", "Viewer");

        const role = modal.shadowRoot!.querySelector("#role")!.closest("umb-property-layout")!;
        expect(role.getAttribute("description")).toContain("and its chats");
    });
});
