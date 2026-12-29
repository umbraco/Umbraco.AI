// T20: what the context panel tells the pickers: who added each item, and what may be removed.
import { afterEach, beforeAll, describe, expect, it, vi } from "vitest";
import { umbLocalizationManager } from "@umbraco-cms/backoffice/localization-api";
import "@umbraco-cms/backoffice/localization";
import { UmbContextProviderController } from "@umbraco-cms/backoffice/context-api";
import { UmbControllerHostElementMixin } from "@umbraco-cms/backoffice/controller-api";
import { UmbBasicState } from "@umbraco-cms/backoffice/observable-api";
import { UMB_CURRENT_USER_CONTEXT } from "@umbraco-cms/backoffice/current-user";
import en from "../../lang/en.js";

// The real pickers would fetch; the panel's side of the contract is the properties it sets on them.
vi.mock("@umbraco-ai/core", () => ({ UaiEntityActionEvent: class {}, dispatchActionEvent: async () => {} }));
vi.mock("@umbraco-ai/agent", async () => ({
    UAI_MEMORY_CHANGED_EVENT: "uai-memory-changed",
    escapeForLocalizedHtml: (text: string) => text,
    UaiMemoryRepository: class {
        getBySpace = async () => ({ error: {} });
    },
}));
vi.mock("@umbraco-cms/backoffice/router", async (importOriginal) => ({
    ...(await importOriginal<typeof import("@umbraco-cms/backoffice/router")>()),
    UmbModalRouteRegistrationController: class {
        addAdditionalPath = () => this;
        onSetup = () => this;
        onSubmit = () => this;
        observeRouteBuilder = () => this;
    },
}));
vi.mock("../repository/conversation.repository.js", () => ({
    UaiConversationRepository: class {
        requestById = async () => ({ error: {} });
        requestSharedWithMe = async () => ({ data: { items: [], total: 0 } });
        getShares = async () => ({ data: [] });
    },
}));

import "./conversation-context-panel.element.js";
import { UAI_CONVERSATION_WORKSPACE_CONTEXT } from "./conversation-workspace.context.js";
import type { UaiConversationDetailModel } from "../types.js";
import type { ProjectResponseModel } from "../../project/types.js";

interface Picker extends HTMLElement {
    itemDetail: (id: unknown) => string | undefined;
    canRemove: (id: string) => boolean;
    canChange: (resource: unknown) => boolean;
}

const resource = (addedByUserKey?: string, addedByName?: string) => ({
    id: "r1",
    resourceTypeId: "text",
    name: "Notes",
    sortOrder: 0,
    injectionMode: "Always",
    addedByUserKey,
    addedByName,
});
const chat = (overrides: Partial<UaiConversationDetailModel> = {}): UaiConversationDetailModel => ({
    id: "22222222-2222-2222-2222-222222222222",
    projectId: null,
    title: "Q1",
    agentIdOrAlias: null,
    profileId: null,
    contextIds: ["mine", "old"],
    contextAttributions: [{ contextId: "mine", addedByUserKey: "jo", addedByName: "Jo" }],
    resources: [],
    isPinned: false,
    isArchived: false,
    isShared: false,
    readonly: false,
    access: "Collaborator",
    startedByUserKey: "sam",
    startedByName: "Sam",
    ...overrides,
});

class Host extends UmbControllerHostElementMixin(HTMLElement) {}
customElements.define("uai-test-attachment-panel-host", Host);

async function mount(model: UaiConversationDetailModel, project?: ProjectResponseModel) {
    const host = document.createElement("uai-test-attachment-panel-host") as Host;
    document.body.appendChild(host);
    new UmbContextProviderController(host, UAI_CONVERSATION_WORKSPACE_CONTEXT, {
        getHostElement: () => host,
        conversation$: new UmbBasicState(model).asObservable(),
        project$: new UmbBasicState(project).asObservable(),
        isResolved$: new UmbBasicState(true).asObservable(),
    } as never);
    new UmbContextProviderController(host, UMB_CURRENT_USER_CONTEXT, {
        getHostElement: () => host,
        unique: new UmbBasicState("jo").asObservable(),
    } as never);
    const panel = document.createElement("uai-copilot-workspace-conversation-context-panel");
    host.appendChild(panel);
    const element = panel as Element & { updateComplete: Promise<unknown>; getContext(t: unknown): Promise<unknown> };
    await element.getContext(UMB_CURRENT_USER_CONTEXT);
    await element.updateComplete;
    const all = (tag: string) => Array.from(panel.shadowRoot!.querySelectorAll<Picker>(tag));
    return { contexts: all("uai-context-picker"), resources: all("uai-resource-list") };
}

beforeAll(() => {
    // happy-dom lacks it, and the panel's buttons are form controls.
    HTMLElement.prototype.attachInternals ??= () =>
        ({ setValidity: () => {}, setFormValue: () => {} }) as unknown as ElementInternals;
    // Registered directly, so the English text is there at once. The dictionary is flat: `section_key`.
    const flat: Record<string, unknown> = { $code: "en", $dir: "ltr" };
    for (const [section, terms] of Object.entries(en as Record<string, Record<string, unknown>>)) {
        for (const [key, value] of Object.entries(terms)) flat[`${section}_${key}`] = value;
    }
    umbLocalizationManager.registerLocalization(flat as never);
});
afterEach(() => (document.body.innerHTML = ""));

describe("Feature: attachments in the context panel", () => {
    it("says who added each context, naming the owner for an old one", async () => {
        const { contexts } = await mount(chat());

        expect(["mine", "old"].map((id) => contexts[0].itemDetail(id))).toEqual(["Added by you", "Added by Sam"]);
    });

    it("lets a collaborator remove only their own context", async () => {
        const { contexts } = await mount(chat());

        expect(["mine", "old"].map((id) => contexts[0].canRemove(id))).toEqual([true, false]);
    });

    it("lets a collaborator change only their own resource", async () => {
        const { resources } = await mount(chat());

        expect([resources[0].canChange(resource("jo")), resources[0].canChange(resource("sam"))]).toEqual([
            true,
            false,
        ]);
    });

    it("lets the owner remove anything", async () => {
        const { contexts } = await mount(chat({ access: "Owner", isStandingIn: true }));

        expect(contexts[0].canRemove("old")).toBe(true);
    });

    it("makes a viewer's lists read-only and names nobody", async () => {
        const { contexts, resources } = await mount(chat({ access: "Viewer", isShared: true, readonly: true }));

        expect([contexts[0].hasAttribute("readonly"), contexts[0].itemDetail("old")]).toEqual([true, undefined]);
        expect(resources[0].hasAttribute("readonly")).toBe(true);
    });

    it("names the project's owner for the project's old items", async () => {
        const { resources } = await mount(chat(), {
            contextIds: [],
            contextAttributions: [],
            resources: [resource()],
            access: "Collaborator",
            ownerName: "Priya",
        } as unknown as ProjectResponseModel);

        expect(resources[0].itemDetail(resource())).toBe("Added by Priya");
    });
});
