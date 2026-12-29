import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { firstValueFrom } from "@umbraco-cms/backoffice/external/rxjs";
import { UmbElementControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbContextProviderController } from "@umbraco-cms/backoffice/context-api";

const api = vi.hoisted(() => ({ requestSharedWithMe: vi.fn() }));

vi.mock("../conversation/repository/conversation.repository.js", () => ({
    UaiConversationRepository: class {
        requestCollection = async () => ({ data: { items: [] } });
        requestSharedWithMe = api.requestSharedWithMe;
    },
}));
vi.mock("../project/repository/project.repository.js", () => ({
    UaiProjectRepository: class {
        requestCollection = async () => ({ data: { items: [] } });
    },
}));

import { UaiCopilotWorkspaceSidebarContext } from "./sidebar.context.js";
import { UAI_COPILOT_WORKSPACE_HUB_CONTEXT } from "../hub/copilot-workspace-hub.context.js";
import { FakeHub } from "../hub/fake-hub.js";

describe("UaiCopilotWorkspaceSidebarContext", () => {
    let hub: FakeHub;
    let sidebar: UaiCopilotWorkspaceSidebarContext;
    let host: UmbElementControllerHost;
    let rows: object[];
    const listed = async () => (await firstValueFrom(sidebar.sharedWithMe)).length;

    beforeEach(async () => {
        vi.useFakeTimers();
        rows = [{ conversationId: "c1" }];
        api.requestSharedWithMe.mockReset().mockImplementation(async () => ({ data: { items: rows } }));
        hub = new FakeHub();

        const element = document.createElement("div");
        document.body.appendChild(element);
        host = new UmbElementControllerHost(element);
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

    it("leaves the list alone when only a project share went", async () => {
        await removed(null);
        expect(await listed()).toBe(1);
    });
});
