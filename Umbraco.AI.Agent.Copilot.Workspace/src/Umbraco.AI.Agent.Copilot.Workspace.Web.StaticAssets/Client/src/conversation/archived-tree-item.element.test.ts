import { afterEach, beforeAll, describe, expect, it, vi } from "vitest";

vi.mock("@umbraco-ai/core", () => ({ UaiEntityActionEvent: { UPDATED: "updated" } }));

await import("./archived-tree-item.element.js");

beforeAll(() => {
    HTMLElement.prototype.attachInternals ??= function () {
        return { setValidity: vi.fn(), setFormValue: vi.fn(), form: null } as unknown as ElementInternals;
    };
});
afterEach(() => {
    document.body.innerHTML = "";
});

describe("an Archived row", () => {
    const mount = async (isForEveryone: boolean) => {
        const row = document.createElement("uai-copilot-workspace-archived-tree-item");
        row.item = {
            conversation: { id: "c1", title: "Checkout", access: "Owner", isArchived: true } as never,
            isForEveryone,
        };
        document.body.appendChild(row);
        await row.updateComplete;
        return row.shadowRoot!.querySelector("#for-everyone");
    };

    it("says when it is archived for everyone", async () => {
        expect(await mount(true)).toBeTruthy();
    });

    it("says nothing otherwise", async () => {
        expect(await mount(false)).toBeNull();
    });

    // Leave is all a Viewer has on a chat archived for everyone.
    it.each([
        [true, true],
        [false, false],
    ])("has a menu for a project Viewer with a share of their own: %s", async (hasOwnShare, hasMenu) => {
        const row = document.createElement("uai-copilot-workspace-archived-tree-item");
        const conversation = {
            id: "c1",
            access: "Viewer",
            projectId: "p1",
            isArchived: true,
            isArchivedForEveryone: true,
        };
        row.item = { conversation: conversation as never, hasOwnShare };
        document.body.appendChild(row);
        await row.updateComplete;

        expect(!!row.shadowRoot!.querySelector("umb-entity-actions-dropdown")).toBe(hasMenu);
    });
});
