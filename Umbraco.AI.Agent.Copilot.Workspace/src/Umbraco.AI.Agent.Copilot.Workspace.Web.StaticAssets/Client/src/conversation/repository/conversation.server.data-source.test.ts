import { describe, expect, it, vi } from "vitest";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";

const getSharedWithMe = vi.fn();

vi.mock("../../api/sdk.gen.js", () => ({ ConversationsService: { getSharedWithMe } }));
vi.mock("../../app.js", () => ({ copilotWorkspaceClientReady: Promise.resolve() }));
vi.mock("@umbraco-cms/backoffice/resources", () => ({ tryExecute: (_host: unknown, promise: unknown) => promise }));

const { UaiConversationServerDataSource } = await import("./conversation.server.data-source.js");

describe("UaiConversationServerDataSource.getSharedWithMe", () => {
    it("asks for archived chats too, so one its owner archived stays listed", async () => {
        await new UaiConversationServerDataSource({} as UmbControllerHost).getSharedWithMe();

        expect(getSharedWithMe.mock.calls[0][0].query.includeArchived).toBe(true);
    });
});
