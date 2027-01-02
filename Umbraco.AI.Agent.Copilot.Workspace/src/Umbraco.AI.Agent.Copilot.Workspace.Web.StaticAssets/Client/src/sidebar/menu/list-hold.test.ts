// T31: every list with row menus stays still while someone is in it.
import { afterEach, describe, expect, it, vi } from "vitest";
import { UmbContextProviderController } from "@umbraco-cms/backoffice/context-api";
import { UmbControllerHostElementMixin } from "@umbraco-cms/backoffice/controller-api";
import { UmbBasicState } from "@umbraco-cms/backoffice/observable-api";

vi.mock("@umbraco-ai/core", () => ({
    UaiEntityActionEvent: { CREATED: "created", UPDATED: "updated", DELETED: "deleted" },
}));

const { UAI_COPILOT_WORKSPACE_SIDEBAR_CONTEXT } = await import("../sidebar.context.js");
await import("./shared-with-me-menu.element.js");
await import("./archived-footer.element.js");

class Host extends UmbControllerHostElementMixin(HTMLElement) {}
customElements.define("uai-test-list-hold-host", Host);

afterEach(() => {
    document.body.innerHTML = "";
});

describe.each(["uai-copilot-workspace-shared-with-me-menu", "uai-copilot-workspace-archived-footer"])("%s", (tag) => {
    it("holds the order while the pointer is in it", async () => {
        const host = document.createElement("uai-test-list-hold-host") as Host;
        document.body.appendChild(host);
        const holders: Array<() => boolean> = [];
        const empty = () => new UmbBasicState([]).asObservable();
        new UmbContextProviderController(host, UAI_COPILOT_WORKSPACE_SIDEBAR_CONTEXT, {
            getHostElement: () => host,
            sharedWithMe: empty(),
            archived: empty(),
            archivedShared: empty(),
            activePath: empty(),
            addHolder: (isHeld: () => boolean) => (holders.push(isHeld), () => {}),
            applyOrder: () => {},
        } as never);
        const list = document.createElement(tag);
        host.appendChild(list);

        list.dispatchEvent(new PointerEvent("pointerenter"));

        await vi.waitFor(() => expect(holders.map((isHeld) => isHeld())).toEqual([true]));
    });
});
