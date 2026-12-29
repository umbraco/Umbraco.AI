// T28: what the Chats tab shows when there is nothing to list, and what a row's menu offers.
import { afterEach, beforeAll, describe, expect, it, vi } from "vitest";
import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import { umbLocalizationRegistry } from "@umbraco-cms/backoffice/localization";
import { UmbContextProviderController } from "@umbraco-cms/backoffice/context-api";
import { UmbControllerHostElementMixin } from "@umbraco-cms/backoffice/controller-api";
import { UmbBasicState } from "@umbraco-cms/backoffice/observable-api";
import { manifests as localizations } from "../../lang/manifests.js";

vi.mock("@umbraco-ai/core", () => ({
    UaiEntityActionEvent: { CREATED: "created", UPDATED: "updated", DELETED: "deleted" },
}));
vi.mock("../../conversation/repository/conversation.repository.js", () => ({
    UaiConversationRepository: class {},
}));

import { UaiProjectChatsCollectionContext } from "./chats-collection.context.js";
import "./chats-collection.element.js";
import "./views/project-chat-actions.element.js";

class Host extends UmbControllerHostElementMixin(HTMLElement) {}
customElements.define("uai-test-chats-host", Host);

async function mount(filter: object, access: string) {
    const host = document.createElement("uai-test-chats-host") as Host;
    document.body.appendChild(host);
    new UmbContextProviderController(host, "UmbWorkspaceContext", {
        getHostElement: () => host,
        getEntityType: () => "uai:copilot-workspace-project",
        model: new UmbBasicState({ access }).asObservable(),
    } as never);
    const context = new UaiProjectChatsCollectionContext(host);
    const stubbed = context as unknown as { _repository: unknown; _init: Promise<void> };
    stubbed._repository = { requestCollection: async () => ({ data: { items: [], total: 0 } }) };
    stubbed._init = Promise.resolve();
    context.setFilter(filter);
    const element = document.createElement("uai-copilot-workspace-project-chats-collection");
    host.appendChild(element);
    await vi.waitFor(() => expect(element.shadowRoot!.querySelector("#empty-state")).toBeTruthy());
    return element.shadowRoot!;
}

const heading = (root: ShadowRoot) => root.querySelector("#empty-state h4")!.textContent?.trim();

describe("Feature: the Chats tab with nothing to list", () => {
    beforeAll(async () => {
        // happy-dom lacks it, and UUI buttons ask for it.
        if (!HTMLElement.prototype.attachInternals) {
            HTMLElement.prototype.attachInternals = function () {
                return { setValidity: vi.fn(), setFormValue: vi.fn(), form: null } as unknown as ElementInternals;
            };
        }
        umbExtensionsRegistry.registerMany(localizations);
        await umbLocalizationRegistry.loadLanguage("en");
    });

    afterEach(() => {
        document.body.innerHTML = "";
    });

    it("says there are no chats yet", async () => {
        const root = await mount({ projectId: "p1" }, "Owner");
        await vi.waitFor(() => expect(heading(root)).toBe("No chats in this project yet"));
    });

    it.each(["Owner", "Collaborator"])("offers a New chat to a %s", async (access) => {
        const root = await mount({ projectId: "p1" }, access);
        await vi.waitFor(() => expect(root.querySelector("#new-chat")).toBeTruthy());
    });

    it("offers no New chat to a viewer", async () => {
        const root = await mount({ projectId: "p1" }, "Viewer");
        await vi.waitFor(() => expect(heading(root)).toBe("No chats in this project yet"));
        expect(root.querySelector("#new-chat")).toBeNull();
    });

    it.each([{ filter: "q" }, { startedByMe: true }])("says nothing matches %o", async (filter) => {
        const root = await mount({ projectId: "p1", ...filter }, "Owner");
        await vi.waitFor(() => expect(heading(root)).toContain("general_searchNoResult"));
        expect(root.querySelector("#new-chat")).toBeNull();
    });
});

describe("Feature: a chat row's menu", () => {
    const menuFor = async (access: string, more: object = {}) => {
        const element = document.createElement("uai-copilot-workspace-project-chat-actions");
        element.item = { id: "c1", unique: "c1", entityType: "x", access, projectId: "p1", ...more } as never;
        document.body.appendChild(element);
        await element.updateComplete;
        return element.shadowRoot!.querySelector("umb-entity-actions-dropdown");
    };

    afterEach(() => {
        document.body.innerHTML = "";
    });

    it("is there for the chat's owner", async () => {
        expect(await menuFor("Owner")).toBeTruthy();
    });

    // Pin and Archive are theirs too.
    it.each(["Collaborator", "Viewer"])("is there for a %s", async (access) => {
        expect(await menuFor(access)).toBeTruthy();
    });

    it("is not there for a Collaborator when the chat is archived for everyone", async () => {
        expect(await menuFor("Collaborator", { isArchivedForEveryone: true })).toBeNull();
    });
});
