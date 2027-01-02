// T20: a saved chat's contexts and resources go through the attachments route, and a refused save is rolled back.
import { beforeEach, describe, expect, it, vi } from "vitest";
import { UmbControllerHostElementMixin } from "@umbraco-cms/backoffice/controller-api";
import { UmbContextProviderController } from "@umbraco-cms/backoffice/context-api";
import { UMB_CURRENT_USER_CONTEXT } from "@umbraco-cms/backoffice/current-user";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import { UmbBasicState } from "@umbraco-cms/backoffice/observable-api";
import { firstValueFrom } from "@umbraco-cms/backoffice/external/rxjs";

const requestById = vi.fn();
const update = vi.fn();
const updateAttachments = vi.fn();
const create = vi.fn();
vi.mock("../repository/conversation.repository.js", () => ({
    UaiConversationRepository: class {
        requestById = (...args: unknown[]) => requestById(...args);
        update = (...args: unknown[]) => update(...args);
        updateAttachments = (...args: unknown[]) => updateAttachments(...args);
        create = (...args: unknown[]) => create(...args);
    },
}));
vi.mock("../../project/repository/project.repository.js", () => ({
    UaiProjectRepository: class {},
}));

import { UaiConversationWorkspaceContext } from "./conversation-workspace.context.js";

const ID = "11111111-1111-1111-1111-111111111111";
const theirs = {
    id: "r1",
    resourceTypeId: "text",
    name: "Theirs",
    sortOrder: 0,
    settings: {},
    injectionMode: "Always",
    addedByUserKey: "sam",
    addedByName: "Sam",
};
const response = (overrides: object = {}) => ({
    data: {
        id: ID,
        title: "Chat",
        contextIds: ["a"],
        contextAttributions: [],
        resources: [theirs],
        access: "Collaborator",
        isArchived: false,
        ...overrides,
    },
});
const refused = { error: { problemDetails: { status: 403 } } };

class Host extends UmbControllerHostElementMixin(HTMLElement) {}
customElements.define("uai-test-attachments-host", Host);

const peek = vi.fn();
const attachmentSaves = (count: number) => vi.waitFor(() => expect(updateAttachments).toHaveBeenCalledTimes(count));
const notified = () => vi.waitFor(() => expect(peek).toHaveBeenCalled());

async function open() {
    const host = document.createElement("uai-test-attachments-host") as Host;
    document.body.appendChild(host);
    new UmbContextProviderController(host, UMB_NOTIFICATION_CONTEXT, { getHostElement: () => host, peek } as never);
    new UmbContextProviderController(host, UMB_CURRENT_USER_CONTEXT, {
        getHostElement: () => host,
        unique: new UmbBasicState("me").asObservable(),
    } as never);
    const context = new UaiConversationWorkspaceContext(host);
    await context.getContext(UMB_CURRENT_USER_CONTEXT);
    await context.setConversationId(ID);
    return context;
}
const current = async (context: UaiConversationWorkspaceContext) => (await firstValueFrom(context.conversation$))!;

beforeEach(() => {
    vi.clearAllMocks();
    requestById.mockResolvedValue(response());
});

describe("Feature: attaching to a saved chat", () => {
    it("saves through the attachments route, without saying who attached what", async () => {
        updateAttachments.mockResolvedValue(response({ contextIds: ["a", "b"] }));
        const context = await open();

        context.setContexts(["a", "b"]);
        await attachmentSaves(1);

        const { addedByUserKey: _key, addedByName: _name, ...plain } = theirs;
        expect(updateAttachments.mock.calls[0].slice(0, 2)).toEqual([
            ID,
            { contextIds: ["a", "b"], resources: [plain] },
        ]);
    });

    it("marks what the user adds as theirs before the server answers", async () => {
        updateAttachments.mockReturnValue(new Promise(() => {}));
        const context = await open();

        context.setContexts(["a", "b"]);

        expect((await current(context)).contextAttributions).toEqual([
            { contextId: "b", addedByUserKey: "me", addedByName: "" },
        ]);
    });

    it("takes the ids the server gave", async () => {
        updateAttachments.mockResolvedValue(response({ resources: [theirs, { ...theirs, id: "server-id" }] }));
        const context = await open();

        context.setResources([theirs, { ...theirs, id: "client-id" }]);

        await vi.waitFor(async () =>
            expect((await current(context)).resources.map((r) => r.id)).toEqual(["r1", "server-id"]),
        );
    });
});

describe("Feature: a refused attachment save", () => {
    async function refuse() {
        updateAttachments.mockResolvedValueOnce(refused);
        const context = await open();
        // Someone else attached "c" while this copy was open.
        requestById.mockResolvedValue(response({ contextIds: ["a", "c"] }));
        context.setContexts(["a", "forbidden"]);
        // The notification comes after the rollback.
        await notified();
        return context;
    }

    it("shows what the server holds", async () => {
        expect((await current(await refuse())).contextIds).toEqual(["a", "c"]);
    });

    it("says why", async () => {
        await refuse();

        expect(peek).toHaveBeenCalledWith("danger", {
            data: { message: expect.stringContaining("uaiCopilotWorkspace_attachmentsRefused") },
        });
    });

    it("doesn't send the refused item with the next save", async () => {
        const context = await refuse();
        updateAttachments.mockResolvedValue(response());

        context.setContexts([...(await current(context)).contextIds, "b"]);
        await attachmentSaves(2);

        expect(updateAttachments.mock.calls[1][1].contextIds).toEqual(["a", "c", "b"]);
    });

    it("doesn't send it with a change that was already waiting", async () => {
        updateAttachments.mockResolvedValueOnce(refused).mockResolvedValue(response());
        const context = await open();

        context.setContexts(["a", "forbidden"]);
        context.setContexts(["a", "forbidden", "b"]);
        await attachmentSaves(2);

        expect(updateAttachments.mock.calls[1][1].contextIds).toEqual(["a"]);
    });

    it("goes back to the previous list when the chat can't be read again", async () => {
        updateAttachments.mockResolvedValueOnce(refused);
        const context = await open();
        requestById.mockResolvedValue({ error: {} });

        context.setContexts(["a", "forbidden"]);
        await notified();

        expect((await current(context)).contextIds).toEqual(["a"]);
    });
});

describe("Feature: a refused new chat", () => {
    async function commit() {
        create.mockResolvedValue(refused);
        const context = await open();
        await context.startDraft();
        context.setContexts(["forbidden"]);
        await context.commitDraft("Hello");
        return context;
    }

    it("says why", async () => {
        await commit();

        expect(peek).toHaveBeenCalledWith("danger", {
            data: { message: expect.stringContaining("uaiCopilotWorkspace_chatCreateRefused") },
        });
    });

    it("keeps what was attached, so the user can remove the one at fault", async () => {
        expect((await current(await commit())).contextIds).toEqual(["forbidden"]);
    });
});
