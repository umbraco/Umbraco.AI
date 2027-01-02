// T21: the "Shared with" box of a project, and the read-only editor its members get.
import { beforeEach, describe, expect, it, vi } from "vitest";
import { UmbControllerHostElementMixin } from "@umbraco-cms/backoffice/controller-api";
import { UmbContextProviderController } from "@umbraco-cms/backoffice/context-api";
import { UmbObjectState } from "@umbraco-cms/backoffice/observable-api";
import { UMB_CURRENT_USER_CONTEXT } from "@umbraco-cms/backoffice/current-user";

const repository = vi.hoisted(() => ({
    getShares: vi.fn(),
    share: vi.fn(),
    revokeShare: vi.fn(),
    stopSharing: vi.fn(),
    makeOwner: vi.fn(),
}));
const pickerSetups = vi.hoisted(() => [] as Array<() => { data: Record<string, unknown> } | false>);
vi.mock("@umbraco-cms/backoffice/router", async (importOriginal) => ({
    ...(await importOriginal<typeof import("@umbraco-cms/backoffice/router")>()),
    UmbModalRouteRegistrationController: class {
        addAdditionalPath = () => this;
        onSetup = (setup: (typeof pickerSetups)[number]) => (pickerSetups.push(setup), this);
        onSubmit = () => this;
        observeRouteBuilder = () => this;
    },
}));
vi.mock("../../repository/project.repository.js", () => ({
    UaiProjectRepository: class {
        constructor() {
            Object.assign(this, repository);
        }
    },
}));

import { UAI_PROJECT_WORKSPACE_CONTEXT } from "../project-workspace.context-token.js";
import { UAI_COPILOT_WORKSPACE_HUB_CONTEXT } from "../../../hub/copilot-workspace-hub.context.js";
import { FakeHub } from "../../../hub/fake-hub.js";
import type { UaiProjectDetailModel } from "../../types.js";
import type { UaiShareListElement } from "../../../share/share-list.element.js";
import "./project-details-workspace-view.element.js";

const ID = "44444444-4444-4444-4444-444444444444";
const model = (access: string, overrides: object = {}): UaiProjectDetailModel => ({
    entityType: "uai:copilot-workspace-project",
    unique: ID,
    name: "Spring",
    description: "Sale",
    instructions: "Be brief",
    contextIds: [],
    resources: [],
    access,
    ownerName: "Sam",
    ...overrides,
});

class Host extends UmbControllerHostElementMixin(HTMLElement) {}
customElements.define("uai-test-sharing-host", Host);

let hub: FakeHub;
let memories: UmbObjectState<object[]>;

async function open(access: string, overrides: object = {}) {
    const host = document.createElement("uai-test-sharing-host") as Host;
    document.body.appendChild(host);
    const state = new UmbObjectState<UaiProjectDetailModel | undefined>(model(access, overrides));
    hub = new FakeHub();
    const provide = (token: unknown, value: object) =>
        new UmbContextProviderController(host, token as never, { ...value, getHostElement: () => host } as never);
    memories = new UmbObjectState<object[]>([]);
    provide(UAI_PROJECT_WORKSPACE_CONTEXT, {
        model: state.asObservable(),
        memory: { memories: memories.asObservable() },
        getEntityType: () => "uai:copilot-workspace-project",
    });
    provide(UAI_COPILOT_WORKSPACE_HUB_CONTEXT, { connection: hub });
    provide(UMB_CURRENT_USER_CONTEXT, { unique: new UmbObjectState("me").asObservable() });
    const view = document.createElement("uai-copilot-workspace-project-details-view") as HTMLElement & {
        updateComplete: Promise<boolean>;
    };
    host.appendChild(view);
    await vi.waitFor(() => expect(view.shadowRoot?.querySelector("uui-box")).toBeTruthy());
    const box = view.shadowRoot!.querySelector("uai-copilot-workspace-project-shared-with") as
        | (HTMLElement & { updateComplete: Promise<boolean> })
        | null;
    await repository.getShares.mock.results.at(-1)?.value;
    await box?.updateComplete;
    const list = () => box!.shadowRoot!.querySelector<UaiShareListElement>("uai-share-list")!;
    return { view, box, list };
}

beforeEach(() => {
    vi.clearAllMocks();
    // The pickers look their items up; there is no server here.
    vi.stubGlobal("fetch", () => Promise.resolve(new Response("", { status: 404 })));
    // happy-dom lacks it, and UUI's form controls need it.
    HTMLElement.prototype.attachInternals ??= () =>
        ({ setValidity: () => {}, setFormValue: () => {}, form: null }) as unknown as ElementInternals;
    repository.getShares.mockResolvedValue({
        data: [{ userKey: "jo", userName: "Jo", scopeMode: "Collaborative" }],
    });
    for (const call of [repository.revokeShare, repository.stopSharing, repository.makeOwner]) {
        call.mockResolvedValue({});
    }
});

describe("Feature: who a member can change in the project editor", () => {
    const readonly = async (access: string) => {
        const { view } = await open(access);
        return ["uui-input", "uui-textarea", "uai-context-picker", "uai-resource-list"].map((tag) =>
            view.shadowRoot!.querySelector(tag)!.hasAttribute("readonly"),
        );
    };

    it.each([
        ["Owner", [false, false, false, false]],
        ["Collaborator", [true, true, false, false]],
        ["Viewer", [true, true, true, true]],
    ])("makes the right fields read-only for the %s", async (access, expected) => {
        expect(await readonly(access)).toEqual(expected);
    });
});

describe("Feature: the project's Shared with box", () => {
    it("lets the owner manage and hand over", async () => {
        const { list } = await open("Owner");

        const { parent, isOwner, canHandOver } = list().target!;

        expect([parent, isOwner, canHandOver, list().shares.length]).toEqual([
            { entityType: "uai:copilot-workspace-project", unique: ID },
            true,
            true,
            1,
        ]);
    });

    it("offers the owner Choose and Stop sharing", async () => {
        const { box } = await open("Owner");

        expect(["#share-choose", "#stop-sharing"].map((id) => !!box!.shadowRoot!.querySelector(id))).toEqual([
            true,
            true,
        ]);
    });

    it("shows a collaborator the people and the owner, with nothing to change", async () => {
        const { box, list } = await open("Collaborator");

        expect([
            list().target!.isOwner,
            list().ownerName,
            box!.shadowRoot!.querySelector("#share-choose, #stop-sharing"),
        ]).toEqual([false, "Sam", null]);
    });

    it("doesn't ask for a list a viewer can't read", async () => {
        const { list } = await open("Viewer");

        expect([repository.getShares.mock.calls.length, list().ownerName]).toEqual([0, "Sam"]);
    });

    it("isn't there before the project is saved", async () => {
        const { box } = await open("Owner", { unique: "00000000-0000-0000-0000-000000000000", access: undefined });

        expect(box).toBeNull();
    });

    it("removes a person", async () => {
        const { list } = await open("Owner");

        await list().target!.remove("jo");

        expect(repository.revokeShare).toHaveBeenCalledWith(ID, "jo");
    });

    it("hands the project over", async () => {
        const { list } = await open("Owner");

        await list().target!.makeOwner("jo");

        expect(repository.makeOwner).toHaveBeenCalledWith(ID, "jo");
    });

    it("reads the list again when the members change", async () => {
        await open("Owner");
        repository.getShares.mockClear();

        hub.events.next({ type: "projectChanged", projectId: ID, change: "members" });

        expect(repository.getShares).toHaveBeenCalledWith(ID);
    });
});

describe("Feature: what the project's share picker is told about memory", () => {
    const told = () => (pickerSetups.at(-1)!() as { data: Record<string, unknown> }).data.hasMemory;

    it("says the project has memory", async () => {
        await open("Owner");
        memories.setValue([{ id: "m1" }]);

        expect(told()).toBe(true);
    });

    it("says it has none", async () => {
        await open("Owner");

        expect(told()).toBe(false);
    });
});
