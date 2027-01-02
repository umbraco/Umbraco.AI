// T31: the notice on an archived chat says whether the user can restore it.
import { afterEach, describe, expect, it, vi } from "vitest";
import { UmbContextProviderController } from "@umbraco-cms/backoffice/context-api";
import { UmbControllerHostElementMixin } from "@umbraco-cms/backoffice/controller-api";
import { UmbBasicState } from "@umbraco-cms/backoffice/observable-api";

vi.mock("../../chat/copilot-workspace-chat.context.js", () => ({
    UaiCopilotWorkspaceChatContext: class {
        loadAgents = async () => {};
        historyLoaded$ = { subscribe: () => ({ unsubscribe: () => {} }) };
    },
}));
vi.mock("@umbraco-ai/core", () => ({ UaiEntityActionEvent: { UPDATED: "updated" } }));

const { UAI_CONVERSATION_WORKSPACE_CONTEXT } = await import("./conversation-workspace.context.js");
await import("./conversation-chat-view.element.js");

class Host extends UmbControllerHostElementMixin(HTMLElement) {}
customElements.define("uai-test-chat-view-host", Host);

afterEach(() => {
    document.body.innerHTML = "";
});

describe("Feature: the notice on an archived chat", () => {
    const notice = async (conversation: object) => {
        const host = document.createElement("uai-test-chat-view-host") as Host;
        document.body.appendChild(host);
        new UmbContextProviderController(host, UAI_CONVERSATION_WORKSPACE_CONTEXT, {
            getHostElement: () => host,
            conversation$: new UmbBasicState(conversation).asObservable(),
            isReadonly$: new UmbBasicState(true).asObservable(),
            isResolved$: new UmbBasicState(true).asObservable(),
            target$: new UmbBasicState({}).asObservable(),
        } as never);
        const view = document.createElement("uai-copilot-workspace-conversation-chat-view");
        host.appendChild(view);
        await (view as unknown as { updateComplete: Promise<unknown> }).updateComplete;
        return view.shadowRoot!.querySelector("uai-chat")!.getAttribute("readonly-notice");
    };

    it.each([
        ["readOnlyNotice", "Owner", true],
        ["readOnlyNotice", "Collaborator", false],
        ["archivedForEveryoneReadOnlyNotice", "Collaborator", true],
    ])("is %s for a %s, archived for everyone: %s", async (key, access, isArchivedForEveryone) => {
        expect(await notice({ isArchived: true, access, isArchivedForEveryone })).toBe(`uaiCopilotWorkspace_${key}`);
    });

    it.each([
        ["sharedReadOnlyNotice", false],
        ["archivedForEveryoneReadOnlyNotice", true],
    ])("is %s on a Viewer's archived shared view, archived for everyone: %s", async (key, isArchivedForEveryone) => {
        const view = { isArchived: true, isShared: true, ownerDisplayName: "Sam", access: "Viewer" };

        expect(await notice({ ...view, isArchivedForEveryone })).toBe(`uaiCopilotWorkspace_${key}`);
    });
});
