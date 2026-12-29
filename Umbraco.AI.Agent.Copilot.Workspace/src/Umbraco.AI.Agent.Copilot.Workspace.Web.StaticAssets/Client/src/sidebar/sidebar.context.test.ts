import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { firstValueFrom } from "@umbraco-cms/backoffice/external/rxjs";
import { UmbElementControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbContextProviderController } from "@umbraco-cms/backoffice/context-api";

const api = vi.hoisted(() => ({ requestSharedWithMe: vi.fn(), conversations: vi.fn(), projects: vi.fn() }));

vi.mock("@umbraco-ai/core", () => ({
    UaiEntityActionEvent: { CREATED: "created", UPDATED: "updated", DELETED: "deleted" },
}));
vi.mock("../conversation/repository/conversation.repository.js", () => ({
    UaiConversationRepository: class {
        requestCollection = api.conversations;
        requestSharedWithMe = api.requestSharedWithMe;
    },
}));
vi.mock("../project/repository/project.repository.js", () => ({
    UaiProjectRepository: class {
        requestCollection = api.projects;
    },
}));

import { UaiCopilotWorkspaceSidebarContext } from "./sidebar.context.js";
import { UAI_COPILOT_WORKSPACE_HUB_CONTEXT } from "../hub/copilot-workspace-hub.context.js";
import { FakeHub } from "../hub/fake-hub.js";
import { UMB_ACTION_EVENT_CONTEXT } from "@umbraco-cms/backoffice/action";

describe("UaiCopilotWorkspaceSidebarContext", () => {
    let hub: FakeHub;
    let sidebar: UaiCopilotWorkspaceSidebarContext;
    let host: UmbElementControllerHost;
    let rows: object[];
    let actions: EventTarget & { getHostElement: () => undefined };
    const happened = async (type: string, entityType: string) => {
        actions.dispatchEvent(Object.assign(new Event(type), { getEntityType: () => entityType }));
        await vi.advanceTimersByTimeAsync(10);
    };
    const listed = async () => (await firstValueFrom(sidebar.sharedWithMe)).length;

    beforeEach(async () => {
        vi.useFakeTimers();
        rows = [{ conversationId: "c1" }];
        api.requestSharedWithMe.mockReset().mockImplementation(async () => ({ data: { items: rows } }));
        api.conversations.mockReset().mockResolvedValue({ data: { items: [] } });
        api.projects.mockReset().mockResolvedValue({ data: { items: [] } });
        hub = new FakeHub();

        const element = document.createElement("div");
        document.body.appendChild(element);
        host = new UmbElementControllerHost(element);
        actions = Object.assign(new EventTarget(), { getHostElement: () => undefined });
        new UmbContextProviderController(host, UMB_ACTION_EVENT_CONTEXT, actions as never);
        new UmbContextProviderController(host, UAI_COPILOT_WORKSPACE_HUB_CONTEXT, {
            connection: hub,
            getHostElement: () => undefined,
        } as never);
        sidebar = new UaiCopilotWorkspaceSidebarContext(host);
        host.hostConnected();
        await vi.advanceTimersByTimeAsync(10);
        rows = [];
    });

    afterEach(() => {
        host.getHostElement().remove();
        host.destroy();
        vi.useRealTimers();
    });

    const removed = async (conversationId: string | null) => {
        hub.events.next({ type: "accessRemoved", conversationId, projectId: conversationId ? null : "p1" });
        await vi.advanceTimersByTimeAsync(10);
    };

    it("drops a chat the user was removed from", async () => {
        await removed("c1");
        expect(await listed()).toBe(0);
    });

    it("reads its own list again when a chat moves in or out of a project", async () => {
        api.conversations.mockClear();

        hub.events.next({ type: "conversationChanged", conversationId: "c1", change: "project" });
        await vi.advanceTimersByTimeAsync(10);

        expect(api.conversations).toHaveBeenCalled();
    });

    it("reads the list again when a chat changes hands", async () => {
        hub.events.next({ type: "conversationChanged", conversationId: "c1", change: "members" });
        await vi.advanceTimersByTimeAsync(10);
        expect(await listed()).toBe(0);
    });

    it.each([
        ["updated", "uai:copilot-workspace-conversation"],
        ["deleted", "uai:copilot-workspace-project"],
    ])("reads the list again after %s of %s", async (type, entityType) => {
        await happened(type, entityType);
        expect(await listed()).toBe(0);
    });

    it.each([["c1"], [null]])("reads every list again when access went (chat %s)", async (conversationId) => {
        api.conversations.mockClear();
        api.projects.mockClear();

        await removed(conversationId);

        // Own chats and archived, then projects, then "Shared with me".
        expect([api.conversations.mock.calls.length, api.projects.mock.calls.length, await listed()]).toEqual([
            2, 1, 0,
        ]);
    });
});
