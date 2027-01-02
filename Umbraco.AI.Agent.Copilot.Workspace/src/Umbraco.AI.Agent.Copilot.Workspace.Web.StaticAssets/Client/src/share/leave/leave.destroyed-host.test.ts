import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { UMB_ACTION_EVENT_CONTEXT } from "@umbraco-cms/backoffice/action";
import { UmbContextProviderController } from "@umbraco-cms/backoffice/context-api";
import { UmbControllerHostElementMixin } from "@umbraco-cms/backoffice/controller-api";
import { UmbElementMixin } from "@umbraco-cms/backoffice/element-api";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";

const repository = { leave: vi.fn(), transferOwner: vi.fn() };

vi.mock("@umbraco-cms/backoffice/modal", async (importOriginal) => ({
    ...(await importOriginal<typeof import("@umbraco-cms/backoffice/modal")>()),
    umbConfirmModal: async () => {},
}));
vi.mock("@umbraco-ai/agent", () => ({ escapeForLocalizedHtml: (text: string) => text }));
vi.mock("@umbraco-ai/core", () => ({
    UaiEntityActionEvent: {
        deleted: (unique: string) => Object.assign(new Event("deleted"), { unique }),
        updated: (unique: string) => Object.assign(new Event("updated"), { unique }),
    },
    // As the real one does it: the context is looked up from the host when the event is sent.
    dispatchActionEvent: async (host: { getContext: (token: unknown) => Promise<EventTarget> }, event: Event) => {
        (await host.getContext(UMB_ACTION_EVENT_CONTEXT)).dispatchEvent(event);
    },
}));
vi.mock("../../conversation/repository/conversation.repository.js", () => ({
    UaiConversationRepository: class {
        leave = repository.leave;
        transferOwner = repository.transferOwner;
    },
}));
vi.mock("../../project/repository/project.repository.js", () => ({ UaiProjectRepository: class {} }));

const { uaiHandOverAndLeave, uaiLeaveAsMember } = await import("./leave.flows.js");

class Section extends UmbControllerHostElementMixin(HTMLElement) {}
customElements.define("uai-test-leave-section", Section);
class View extends UmbElementMixin(HTMLElement) {}
customElements.define("uai-test-leave-view", View);

const subject = { kind: "conversation" as const, id: "c1", name: "Checkout" };
let actions: EventTarget;
let view: View;
let sent: ReturnType<typeof vi.fn>;

/** The server says access went before it answers, and the view closes on that. */
const closeViewDuringRequest = async () => {
    view.destroy();
    view.remove();
    return {};
};

beforeEach(() => {
    const section = new Section();
    document.body.appendChild(section);
    actions = Object.assign(new EventTarget(), { getHostElement: () => undefined });
    sent = vi.fn();
    actions.addEventListener("deleted", sent);
    actions.addEventListener("updated", sent);
    new UmbContextProviderController(section, UMB_ACTION_EVENT_CONTEXT, actions as never);
    new UmbContextProviderController(section, UMB_NOTIFICATION_CONTEXT, {
        peek: () => {},
        getHostElement: () => undefined,
    } as never);
    view = new View();
    section.appendChild(view);
    repository.leave.mockImplementation(closeViewDuringRequest);
    repository.transferOwner.mockImplementation(closeViewDuringRequest);
});
afterEach(() => {
    document.body.innerHTML = "";
});

describe("leaving from a view that closes during the request", () => {
    it("still tells the lists after a member leaves", async () => {
        void uaiLeaveAsMember(view, { ...subject, mode: "member", ownerName: "Sam" });

        await vi.waitFor(() => expect(sent).toHaveBeenCalled());
    });

    it.each([false, true])("still tells the lists after a hand over with stay %s", async (stay) => {
        void uaiHandOverAndLeave(view, { ...subject, collaborators: [] }, { userKey: "jo", stay });

        await vi.waitFor(() => expect(sent).toHaveBeenCalled());
    });
});
