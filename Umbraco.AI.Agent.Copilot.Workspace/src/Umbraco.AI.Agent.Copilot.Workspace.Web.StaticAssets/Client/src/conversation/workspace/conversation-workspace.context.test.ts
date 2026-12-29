// SC-18 — Wire: recipient reads a shared conversation end-to-end.
// Real entry point exercised: UaiConversationWorkspaceContext#reload()'s fallback to
// setSharedConversationId() when the owner lookup 404s — the only path `setConversationId()` (the
// one method the `conversation/:id` route calls) has to resolve either an owned or a shared
// conversation id.
import { beforeEach, describe, expect, it, vi } from "vitest";
import { UmbElementControllerHost } from "@umbraco-cms/backoffice/controller-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { firstValueFrom } from "@umbraco-cms/backoffice/external/rxjs";
import { UmbContextProviderController } from "@umbraco-cms/backoffice/context-api";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";

// Stub at the real boundary: the repository the store delegates to.
const requestById = vi.fn();
const requestSharedView = vi.fn();
const update = vi.fn(() => new Promise<object>(() => {}));
vi.mock("../repository/conversation.repository.js", () => ({
    UaiConversationRepository: class {
        update = update;
        requestById = requestById;
        requestSharedView = requestSharedView;
    },
}));

const requestProjectById = vi.fn();
vi.mock("../../project/repository/project.repository.js", () => ({
    UaiProjectRepository: class {
        requestById = requestProjectById;
    },
}));

import { UaiConversationWorkspaceContext } from "./conversation-workspace.context.js";
import type { ConversationResponseModel, SharedConversationResponseModel } from "../types.js";

const OWNED_ID = "11111111-1111-1111-1111-111111111111";
const SHARED_ID = "22222222-2222-2222-2222-222222222222";
const MISSING_ID = "33333333-3333-3333-3333-333333333333";

function ownedResponse(overrides: Partial<ConversationResponseModel> = {}): ConversationResponseModel {
    return {
        id: OWNED_ID,
        projectId: null,
        title: "Owned",
        agentIdOrAlias: null,
        profileId: null,
        contextIds: [],
        resources: [],
        isPinned: false,
        isArchived: false,
        hasActiveShares: false,
        dateCreated: "2026-07-29T12:00:00Z",
        dateModified: "2026-07-29T12:00:00Z",
        lastMessageAt: null,
        ...overrides,
    } as ConversationResponseModel;
}

function sharedResponse(overrides: Partial<SharedConversationResponseModel> = {}): SharedConversationResponseModel {
    return {
        id: SHARED_ID,
        title: "Shared",
        agentIdOrAlias: null,
        profileId: null,
        ownerDisplayName: "Jane Owner",
        contextIds: [],
        resources: [],
        messages: [],
        dateCreated: "2026-07-29T12:00:00Z",
        dateModified: "2026-07-29T12:00:00Z",
        lastMessageAt: null,
        ...overrides,
    };
}

function createHost(): UmbControllerHost {
    const element = document.createElement("div");
    document.body.appendChild(element);
    const host = new UmbElementControllerHost(element);
    host.hostConnected();
    return host;
}

describe("Feature: UaiConversationWorkspaceContext#setConversationId (owned-or-shared resolution)", () => {
    beforeEach(() => {
        requestById.mockReset();
        requestSharedView.mockReset();
        requestProjectById.mockReset();
    });

    describe("Scenario: the id belongs to a conversation the acting user owns", () => {
        let context: UaiConversationWorkspaceContext;

        beforeEach(async () => {
            requestById.mockResolvedValue({ data: ownedResponse() });
            context = new UaiConversationWorkspaceContext(createHost());
            await context.setConversationId(OWNED_ID);
        });

        it("loads the owner's view and never falls back to the shared view", () => {
            expect(requestSharedView).not.toHaveBeenCalled();
        });

        it("resolves the model as not shared / editable", async () => {
            const conversation = await firstValueFrom(context.conversation$);
            expect(conversation).toMatchObject({ id: OWNED_ID, isShared: false, readonly: false });
        });
    });

    describe("Scenario: the id belongs to a conversation shared with the acting user, not owned by them", () => {
        let context: UaiConversationWorkspaceContext;

        beforeEach(async () => {
            requestById.mockResolvedValue({ data: undefined });
            requestSharedView.mockResolvedValue({ data: sharedResponse() });
            context = new UaiConversationWorkspaceContext(createHost());
            await context.setConversationId(SHARED_ID);
        });

        it("tries the owner lookup first", () => {
            expect(requestById).toHaveBeenCalledWith(SHARED_ID);
        });

        it("falls back to the shared view once the owner lookup 404s", () => {
            expect(requestSharedView).toHaveBeenCalledWith(SHARED_ID);
        });

        it("resolves the model as shared and read-only, naming the owner", async () => {
            const conversation = await firstValueFrom(context.conversation$);
            expect(conversation).toMatchObject({
                id: SHARED_ID,
                isShared: true,
                readonly: true,
                ownerDisplayName: "Jane Owner",
            });
        });

        it("marks the target resolved", async () => {
            expect(await firstValueFrom(context.isResolved$)).toBe(true);
        });

        it("never fetches an owning project — a share never carries one", () => {
            expect(requestProjectById).not.toHaveBeenCalled();
        });
    });

    describe("Scenario: the id belongs to neither — truly not found", () => {
        let context: UaiConversationWorkspaceContext;

        beforeEach(async () => {
            requestById.mockResolvedValue({ data: undefined });
            requestSharedView.mockResolvedValue({ data: undefined });
            context = new UaiConversationWorkspaceContext(createHost());
            await context.setConversationId(MISSING_ID);
        });

        it("tries both the owner and shared lookups", () => {
            expect(requestById).toHaveBeenCalledWith(MISSING_ID);
            expect(requestSharedView).toHaveBeenCalledWith(MISSING_ID);
        });

        it("leaves the model undefined, same as today's not-found handling", async () => {
            expect(await firstValueFrom(context.conversation$)).toBeUndefined();
        });

        it("still marks the target resolved, so the view can show its own not-found state", async () => {
            expect(await firstValueFrom(context.isResolved$)).toBe(true);
        });
    });
});

describe("UaiConversationWorkspaceContext#refresh", () => {
    const notFound = { error: { status: 404 } };

    const open = async () => {
        requestById.mockReset().mockResolvedValue({ data: ownedResponse() });
        requestSharedView.mockReset();
        const host = new UmbElementControllerHost(document.createElement("div"));
        const store = new UaiConversationWorkspaceContext(host);
        await store.setConversationId(OWNED_ID);
        return store;
    };
    const model = (store: UaiConversationWorkspaceContext) => firstValueFrom(store.conversation$);

    it("takes someone else's change", async () => {
        const store = await open();
        requestById.mockResolvedValue({ data: ownedResponse({ title: "Renamed", access: "Collaborator" }) });
        expect([await store.refresh(), (await model(store))?.title]).toEqual([true, "Renamed"]);
    });

    it("becomes read-only for a member lowered to Viewer", async () => {
        const store = await open();
        requestById.mockResolvedValue(notFound);
        requestSharedView.mockResolvedValue({ data: sharedResponse({ id: OWNED_ID }) });
        await store.refresh();
        expect((await model(store))?.readonly).toBe(true);
    });

    it("reports a chat the user can no longer read", async () => {
        const store = await open();
        requestById.mockResolvedValue(notFound);
        requestSharedView.mockResolvedValue(notFound);
        expect(await store.refresh()).toBe(false);
    });

    it.each(["owner", "shared"])("keeps a write made while the %s read was under way", async (read) => {
        const store = await open();
        const late = () => {
            store.rename("Mine");
            return Promise.resolve({ data: read === "owner" ? ownedResponse() : sharedResponse({ id: OWNED_ID }) });
        };
        requestById.mockImplementationOnce(read === "owner" ? late : () => Promise.resolve(notFound));
        requestSharedView.mockImplementationOnce(late);
        await store.refresh();
        expect((await model(store))?.title).toBe("Mine");
    });

    it("reads again after a write that finished while it was reading", async () => {
        const store = await open();
        requestById.mockImplementationOnce(async () => {
            store.rename("Mine");
            // Lets the write finish first.
            for (let tick = 0; tick < 5; tick++) await Promise.resolve();
            return { data: ownedResponse() };
        });
        requestById.mockResolvedValue({ data: ownedResponse({ title: "Stored" }) });
        update.mockResolvedValueOnce({});
        await store.refresh();
        expect((await model(store))?.title).toBe("Stored");
    });

    it("keeps the chat when the read only failed", async () => {
        const store = await open();
        requestById.mockResolvedValue({ error: { status: 500 } });
        requestSharedView.mockResolvedValue({ error: { status: 500 } });
        expect([await store.refresh(), (await model(store))?.title]).toEqual([true, "Owned"]);
    });
});

describe("Feature: saving a chat that was archived or pinned elsewhere since it was opened", () => {
    beforeEach(() => {
        requestById.mockReset();
        update.mockClear();
    });

    it("sends the server's pin, not the open copy's, and leaves the archive out", async () => {
        requestById.mockResolvedValue({ data: ownedResponse() });
        const context = new UaiConversationWorkspaceContext(createHost());
        await context.setConversationId(OWNED_ID);
        requestById.mockResolvedValue({ data: ownedResponse({ isArchived: true, isPinned: true }) });

        context.setAgentIdOrAlias("writer");

        await vi.waitFor(() => expect(update).toHaveBeenCalled());
        const request = (update.mock.calls[0] as unknown[])[1];
        expect(request).toMatchObject({ agentIdOrAlias: "writer", isPinned: true });
        // Sent, a value read a moment ago could undo an archive or restore made since.
        expect(request).not.toHaveProperty("isArchived");
    });
});

describe("Feature: saving when the chat can't be read first", () => {
    const peek = vi.fn();

    beforeEach(async () => {
        requestById.mockReset().mockResolvedValue({ data: ownedResponse() });
        update.mockClear();
        peek.mockClear();
        const host = createHost();
        new UmbContextProviderController(host, UMB_NOTIFICATION_CONTEXT, {
            getHostElement: () => host.getHostElement(),
            peek,
        } as never);
        const context = new UaiConversationWorkspaceContext(host);
        await context.setConversationId(OWNED_ID);
        requestById.mockResolvedValue({ error: new Error("offline") });

        context.setAgentIdOrAlias("writer");
        await vi.waitFor(() => expect(peek).toHaveBeenCalled());
    });

    // The open copy may be stale, and sending it could undo an archive made elsewhere.
    it("sends no update", () => {
        expect(update).not.toHaveBeenCalled();
    });

    it("tells the user", () => {
        expect(peek.mock.calls[0][0]).toBe("danger");
    });
});

describe("Feature: a shared view of a chat that is pinned or archived", () => {
    let conversation: unknown;

    beforeEach(async () => {
        requestById.mockReset().mockResolvedValue({ data: undefined });
        requestSharedView.mockReset().mockResolvedValue({
            data: sharedResponse({ isPinned: true, isArchived: true, isArchivedForEveryone: true }),
        });
        update.mockClear();
        const context = new UaiConversationWorkspaceContext(createHost());
        await context.setConversationId(SHARED_ID);
        conversation = await firstValueFrom(context.conversation$);
    });

    it("carries what the server says", () => {
        expect(conversation).toMatchObject({ isPinned: true, isArchived: true, isArchivedForEveryone: true });
    });

    it("stays read-only", () => {
        expect(conversation).toMatchObject({ readonly: true, isShared: true });
    });
});
