import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from "vitest";
import { UmbControllerHostElementMixin } from "@umbraco-cms/backoffice/controller-api";

// The routed modals' callbacks are what a test can drive.
const routes = new Map<string, { setup?: (params: object) => any; submit?: (value: any, data?: any) => void }>();
vi.mock("@umbraco-cms/backoffice/router", async (importOriginal) => ({
    ...(await importOriginal<typeof import("@umbraco-cms/backoffice/router")>()),
    UmbModalRouteRegistrationController: class {
        #route: typeof routes extends Map<string, infer T> ? T : never = {};
        constructor(_host: unknown, token: { toString(): string }) {
            routes.set(token.toString(), this.#route);
        }
        addAdditionalPath = () => this;
        onSetup = (setup: (params: object) => unknown) => ((this.#route.setup = setup), this);
        onSubmit = (submit: (value: unknown) => void) => ((this.#route.submit = submit), this);
        observeRouteBuilder = () => this;
    },
}));
const resolveChat = vi.fn();
const resolveProject = vi.fn();
const handOver = vi.fn();
const unavailable = vi.fn();
vi.mock("./leave.flows.js", () => ({
    uaiNotifyLeaveUnavailable: (...args: unknown[]) => unavailable(...args),
    uaiResolveConversationLeave: (...args: unknown[]) => resolveChat(...args),
    uaiResolveProjectLeave: (...args: unknown[]) => resolveProject(...args),
    uaiHandOverAndLeave: (...args: unknown[]) => handOver(...args),
}));
vi.mock("@umbraco-ai/agent", () => ({ escapeForLocalizedHtml: (text: string) => text }));

const { UaiOwnerLeaveRouteController } = await import("./owner-leave.context.js");
const { UAI_OWNER_LEAVE_MODAL_ALIAS } = await import("./owner-leave-modal.token.js");
await import("./owner-leave-modal.element.js");

class Host extends UmbControllerHostElementMixin(HTMLElement) {}
customElements.define("uai-test-owner-leave-host", Host);

const jo = { userKey: "jo", userName: "Jo", scopeMode: "Collaborative" };
const data = { kind: "conversation", id: "c1", name: "Checkout", collaborators: [jo] };

beforeAll(() => {
    if (!HTMLElement.prototype.attachInternals) {
        HTMLElement.prototype.attachInternals = function () {
            return { setValidity: vi.fn(), setFormValue: vi.fn(), form: null } as unknown as ElementInternals;
        };
    }
});
beforeEach(() => {
    vi.clearAllMocks();
    routes.clear();
});
afterEach(() => {
    document.body.innerHTML = "";
});

describe("the owner leave route", () => {
    const route = () => {
        new UaiOwnerLeaveRouteController(document.createElement("uai-test-owner-leave-host") as Host);
        return routes.get(UAI_OWNER_LEAVE_MODAL_ALIAS)!;
    };

    it("opens with the collaborators, not yet staying", async () => {
        resolveChat.mockResolvedValue({ ...data, mode: "handOver" });

        const setup = await route().setup!({ kind: "conversation", id: "c1" });

        expect(setup).toEqual({ data, value: { userKey: "", stay: false } });
    });

    it("doesn't open for someone with nobody to hand it to", async () => {
        resolveProject.mockResolvedValue({ mode: "member" });

        expect(await route().setup!({ kind: "project", id: "p1" })).toBe(false);
        expect(unavailable).toHaveBeenCalled();
    });

    it("hands over to the person picked", () => {
        route().submit!({ userKey: "jo", stay: true }, data);

        expect(handOver).toHaveBeenCalledWith(expect.anything(), data, { userKey: "jo", stay: true });
    });
});

describe("the owner leave dialog", () => {
    async function mount() {
        const element = document.createElement("uai-copilot-workspace-owner-leave-modal");
        const submit = vi.fn();
        const setValue = vi.fn();
        element.data = data as never;
        element.modalContext = {
            submit,
            reject: vi.fn(),
            setValue,
            updateValue: vi.fn(),
            value: { subscribe: () => ({ unsubscribe: () => {} }) },
            getValue: () => element.value,
        } as never;
        document.body.appendChild(element);
        await element.updateComplete;
        return { element, submit, setValue, picker: routes.get("Umb.Modal.CollectionItemPicker")! };
    }

    it("lets the picker choose collaborators only", async () => {
        const { picker } = await mount();
        const pickable = picker.setup!({}).data.pickableFilter;

        expect([pickable({ unique: "jo" }), pickable({ unique: "al" })]).toEqual([true, false]);
    });

    it.each([false, true])("submits the person picked, staying: %s", async (stay) => {
        const { element, submit, setValue, picker } = await mount();
        const checkbox = element.shadowRoot!.querySelector("#stay") as HTMLElement & { checked: boolean };
        checkbox.checked = stay;
        checkbox.dispatchEvent(new Event("change"));

        picker.submit!({ selection: ["jo"] });

        await vi.waitFor(() => expect(submit).toHaveBeenCalled());
        expect(setValue).toHaveBeenLastCalledWith({ userKey: "jo", stay });
    });
});
