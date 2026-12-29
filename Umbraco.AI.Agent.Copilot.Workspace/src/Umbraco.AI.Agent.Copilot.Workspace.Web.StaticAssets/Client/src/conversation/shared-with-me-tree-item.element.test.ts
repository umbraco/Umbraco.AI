import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from "vitest";
import { UmbContextProviderController } from "@umbraco-cms/backoffice/context-api";
import { UmbControllerHostElementMixin } from "@umbraco-cms/backoffice/controller-api";

const resolve = vi.fn();
vi.mock("../share/leave/leave.flows.js", () => ({
    uaiResolveConversationLeave: (...args: unknown[]) => resolve(...args),
}));
vi.mock("@umbraco-ai/core", () => ({ UaiEntityActionEvent: { UPDATED: "updated" } }));

const { UAI_COPILOT_WORKSPACE_HUB_CONTEXT } = await import("../hub/copilot-workspace-hub.context.js");
const { FakeHub } = await import("../hub/fake-hub.js");
await import("./shared-with-me-tree-item.element.js");

class Section extends UmbControllerHostElementMixin(HTMLElement) {}
customElements.define("uai-test-shared-row-section", Section);

const item = { conversationId: "c1", title: "Checkout", ownerDisplayName: "Sam" };

beforeAll(() => {
    if (!HTMLElement.prototype.attachInternals) {
        HTMLElement.prototype.attachInternals = function () {
            return { setValidity: vi.fn(), setFormValue: vi.fn(), form: null } as unknown as ElementInternals;
        };
    }
});
let now = 0;
beforeEach(() => {
    resolve.mockReset();
    now = 1_000_000;
    vi.spyOn(Date, "now").mockImplementation(() => now);
});
afterEach(() => {
    vi.restoreAllMocks();
    document.body.innerHTML = "";
});

describe("a Shared with me row's menu", () => {
    let hub: InstanceType<typeof FakeHub>;
    let section: Section;

    beforeEach(() => {
        section = new Section();
        document.body.appendChild(section);
        hub = new FakeHub();
        new UmbContextProviderController(section, UAI_COPILOT_WORKSPACE_HUB_CONTEXT, {
            connection: hub,
            getHostElement: () => undefined,
        } as never);
    });

    const mount = async (conversationId = "c1") => {
        const row = document.createElement("uai-copilot-workspace-shared-with-me-tree-item");
        row.item = { ...item, conversationId } as never;
        section.appendChild(row);
        await row.updateComplete;
        return row;
    };
    const menu = (row: Element) => row.shadowRoot!.querySelector("umb-entity-actions-dropdown");
    const entry = (row: Element) => row.shadowRoot!.querySelector("uui-menu-item")!;
    const hover = (row: Element, pointerType = "mouse") =>
        entry(row).dispatchEvent(new PointerEvent("pointerenter", { pointerType }));
    const focus = (row: Element) => entry(row).dispatchEvent(new FocusEvent("focusin", { bubbles: true }));
    const tap = (row: Element) => entry(row).dispatchEvent(new MouseEvent("click", { bubbles: true }));
    const moved = (conversationId = "c1") =>
        hub.events.next({ type: "conversationChanged", conversationId, change: "project" });
    /** Lets an answered read reach the screen. */
    const settled = async (row: Awaited<ReturnType<typeof mount>>) => {
        await new Promise((done) => requestAnimationFrame(done));
        await row.updateComplete;
    };
    const reached = async () => {
        const row = await mount();
        hover(row);
        await settled(row);
        return row;
    };

    it("reads nothing for showing rows", async () => {
        const rows = [await mount("c1"), await mount("c2")];
        await settled(rows[1]);

        expect(resolve).not.toHaveBeenCalled();
    });

    it.each([
        ["hover", hover],
        ["focus", focus],
        ["tap", tap],
    ])("reads once on the first %s", async (_, reach) => {
        const row = await mount();

        const before = resolve.mock.calls.length;
        reach(row);

        expect([before, resolve.mock.calls.length]).toEqual([0, 1]);
    });

    it("waits for the tap itself when a finger arrives", async () => {
        const row = await mount();

        hover(row, "touch");

        expect(resolve).not.toHaveBeenCalled();
    });

    it("does not read again while a read is pending", async () => {
        resolve.mockReturnValue(new Promise(() => {}));
        const row = await mount();
        hover(row);
        now += 60_000;

        focus(row);
        hover(row);

        expect(resolve).toHaveBeenCalledTimes(1);
    });

    it("does not read again straight after an answer", async () => {
        const row = await reached();

        hover(row);
        focus(row);

        expect(resolve).toHaveBeenCalledTimes(1);
    });

    it("reads again on a later hover, keeping the menu meanwhile", async () => {
        resolve.mockResolvedValue({ mode: "member" });
        const row = await reached();
        resolve.mockReturnValue(new Promise(() => {}));
        now += 60_000;

        hover(row);
        await settled(row);

        expect([resolve.mock.calls.length, !!menu(row)]).toEqual([2, true]);
    });

    it("is offered when the person can leave", async () => {
        resolve.mockResolvedValue({ mode: "member" });

        expect(menu(await reached())).toBeTruthy();
    });

    it("sits with the row's actions, after the link, for the keyboard", async () => {
        resolve.mockResolvedValue({ mode: "member" });

        expect(menu(await reached())!.getAttribute("slot")).toBe("actions");
    });

    it("is not offered when nothing applies, as for a chat in their project", async () => {
        resolve.mockResolvedValue(undefined);

        expect(menu(await reached())).toBeNull();
    });

    it("goes when the chat moves into a project", async () => {
        resolve.mockResolvedValue({ mode: "member" });
        const row = await reached();
        resolve.mockResolvedValue(undefined);

        moved();
        await settled(row);

        expect(menu(row)).toBeNull();
    });

    it("comes back when the chat moves out of the project", async () => {
        resolve.mockResolvedValue(undefined);
        const row = await reached();
        resolve.mockResolvedValue({ mode: "member" });

        moved();
        await settled(row);

        expect(menu(row)).toBeTruthy();
    });

    it("leaves a row nobody has reached unread when its chat changes", async () => {
        const row = await mount();
        await settled(row);

        moved();

        expect(resolve).not.toHaveBeenCalled();
    });
});
