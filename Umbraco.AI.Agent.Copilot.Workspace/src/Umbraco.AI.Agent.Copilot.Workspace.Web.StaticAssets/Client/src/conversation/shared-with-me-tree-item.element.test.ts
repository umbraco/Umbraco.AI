import { afterEach, beforeAll, describe, expect, it, vi } from "vitest";

vi.mock("@umbraco-ai/core", () => ({ UaiEntityActionEvent: { UPDATED: "updated" } }));

await import("./shared-with-me-tree-item.element.js");

const item = {
    conversationId: "c1",
    title: "Checkout",
    ownerDisplayName: "Sam",
    isPinned: false,
    isArchived: false,
    isArchivedForEveryone: false,
};

beforeAll(() => {
    if (!HTMLElement.prototype.attachInternals) {
        HTMLElement.prototype.attachInternals = function () {
            return { setValidity: vi.fn(), setFormValue: vi.fn(), form: null } as unknown as ElementInternals;
        };
    }
});
afterEach(() => {
    document.body.innerHTML = "";
});

const mount = async (more: object = {}) => {
    const row = document.createElement("uai-copilot-workspace-shared-with-me-tree-item");
    row.item = { ...item, ...more } as never;
    document.body.appendChild(row);
    await row.updateComplete;
    return row.shadowRoot!;
};

describe("a Shared with me row", () => {
    // Pin and Archive apply to everyone it is shared with.
    it("has a menu", async () => {
        const root = await mount();

        expect(root.querySelector("umb-entity-actions-dropdown")!.getAttribute("slot")).toBe("actions");
    });

    it.each([
        ["icon-pushpin", { isPinned: true }],
        ["icon-chat", { isPinned: false }],
        ["icon-chat", { isPinned: true, isArchived: true }],
    ])("shows %s for %o", async (icon, more) => {
        const root = await mount(more);

        expect(root.querySelector("#icon-container uui-icon")!.getAttribute("name")).toBe(icon);
    });

    it("says when it is archived for everyone", async () => {
        const root = await mount({ isArchived: true, isArchivedForEveryone: true });

        expect(root.querySelector("#for-everyone")).toBeTruthy();
    });

    it("says nothing for an archive of the user's own", async () => {
        const root = await mount({ isArchived: true });

        expect(root.querySelector("#for-everyone")).toBeNull();
    });
});
