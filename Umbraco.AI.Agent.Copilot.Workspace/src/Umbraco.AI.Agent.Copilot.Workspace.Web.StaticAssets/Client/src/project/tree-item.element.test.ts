// T21: the shared sign on a project's sidebar row.
import { beforeAll, describe, expect, it, vi } from "vitest";

vi.mock("../conversation/tree-item.element.js", () => ({}));

import { UAI_CONVERSATION_SHARED_FLAG, UAI_CONVERSATION_SHARED_WITH_ME_FLAG } from "../constants.js";
import "./tree-item.element.js";

async function flags(project: object) {
    const item = document.createElement("uai-copilot-workspace-project-tree-item") as HTMLElement & {
        project: unknown;
        updateComplete: Promise<boolean>;
    };
    item.project = { projectId: "p1", name: "Spring", conversations: [], ...project };
    document.body.appendChild(item);
    await item.updateComplete;
    const sign = item.shadowRoot!.querySelector("umb-entity-sign-bundle") as unknown as {
        entityFlags: Array<{ alias: string }>;
    };
    return sign.entityFlags.map((f) => f.alias);
}

describe("Feature: the shared sign on a project row", () => {
    it.each([
        ["a project nobody else is on", {}, []],
        ["the user's own shared project", { hasActiveShares: true }, [UAI_CONVERSATION_SHARED_FLAG]],
        ["a project shared with the user", { sharedByOwner: "Sam" }, [UAI_CONVERSATION_SHARED_WITH_ME_FLAG]],
    ])("marks %s", async (_, project, expected) => {
        expect(await flags(project)).toEqual(expected);
    });
});

describe("Feature: loading more of a project's chats", () => {
    // happy-dom lacks it, and UUI buttons ask for it.
    beforeAll(() => {
        if (!HTMLElement.prototype.attachInternals) {
            HTMLElement.prototype.attachInternals = function () {
                return { setValidity: vi.fn(), setFormValue: vi.fn(), form: null } as unknown as ElementInternals;
            };
        }
    });

    async function mount(project: object) {
        const item = document.createElement("uai-copilot-workspace-project-tree-item");
        item.project = { projectId: "p1", name: "Spring", conversations: [], ...project };
        item.open = true;
        document.body.appendChild(item);
        await item.updateComplete;
        return item;
    }
    const more = (item: Element) => item.shadowRoot!.querySelector<HTMLElement>("#load-more");

    it("offers Load more while there is more", async () => {
        expect(more(await mount({ hasMore: true }))).toBeTruthy();
    });

    it("offers none at the end", async () => {
        expect(more(await mount({ hasMore: false }))).toBeNull();
    });

    it("asks for the next page when clicked", async () => {
        const item = await mount({ hasMore: true });
        const asked = vi.fn();
        item.addEventListener("load-more", asked);
        more(item)!.dispatchEvent(new Event("click"));
        expect(asked).toHaveBeenCalledOnce();
    });

    it("doesn't say there are no chats while they are being read", async () => {
        const item = await mount({ isLoading: true });
        expect([item.shadowRoot!.querySelector(".empty"), !!item.shadowRoot!.querySelector("uui-loader-bar")]).toEqual([
            null,
            true,
        ]);
    });

    it("offers a retry, not an empty project, when the chats couldn't be read", async () => {
        const item = await mount({ hasFailed: true });
        const text = item.shadowRoot!.querySelector("uui-menu-item.empty")!.getAttribute("label");
        expect([text?.includes("projectNoConversations"), !!item.shadowRoot!.querySelector("#retry")]).toEqual([
            false,
            true,
        ]);
    });

    it("asks to try again when Retry is clicked", async () => {
        const item = await mount({ hasFailed: true });
        const asked = vi.fn();
        item.addEventListener("retry", asked);
        item.shadowRoot!.querySelector("#retry")!.dispatchEvent(new Event("click"));
        expect(asked).toHaveBeenCalledOnce();
    });
});
