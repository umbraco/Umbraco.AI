import { describe, expect, it, vi } from "vitest";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";

const getSharedWithMe = vi.fn();

const transferOwner = vi.fn();
vi.mock("../../api/sdk.gen.js", () => ({
    ConversationsService: { getSharedWithMe, transferOwner: (options: unknown) => transferOwner(options) },
}));
vi.mock("../../app.js", () => ({ copilotWorkspaceClientReady: Promise.resolve() }));
const tryOptions = vi.fn();
vi.mock("@umbraco-cms/backoffice/resources", () => ({
    tryExecute: (_host: unknown, promise: unknown, options?: unknown) => {
        tryOptions(options);
        return promise;
    },
}));

const { UaiConversationServerDataSource } = await import("./conversation.server.data-source.js");

describe("UaiConversationServerDataSource.getSharedWithMe", () => {
    it("asks for archived chats too, so one its owner archived stays listed", async () => {
        await new UaiConversationServerDataSource({} as UmbControllerHost).getSharedWithMe();

        expect(getSharedWithMe.mock.calls[0][0].query.includeArchived).toBe(true);
    });
});

describe("UaiConversationServerDataSource.transferOwner", () => {
    it("keeps the old owner on as a collaborator", async () => {
        await new UaiConversationServerDataSource({} as never).transferOwner("chat-1", "jo");

        expect(transferOwner).toHaveBeenCalledWith({ path: { id: "chat-1" }, body: { userKey: "jo", leave: false } });
    });

    it("lets the old owner go when asked to", async () => {
        await new UaiConversationServerDataSource({} as never).transferOwner("chat-1", "jo", true);

        expect(transferOwner).toHaveBeenLastCalledWith({
            path: { id: "chat-1" },
            body: { userKey: "jo", leave: true },
        });
    });

    it("leaves a refusal to the caller to explain", async () => {
        await new UaiConversationServerDataSource({} as never).transferOwner("chat-1", "jo");

        expect(tryOptions).toHaveBeenLastCalledWith({ disableNotifications: true });
    });
});
