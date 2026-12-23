import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import type { ConversationResponseModel } from "../types.js";

const getById = vi.fn();
const update = vi.fn();

vi.mock("./conversation.server.data-source.js", () => ({
    UaiConversationServerDataSource: class {
        getById = getById;
        update = update;
    },
}));

vi.mock("@umbraco-cms/backoffice/repository", () => ({
    UmbRepositoryBase: class {},
}));

vi.mock("@umbraco-ai/core", () => ({
    UaiEntityActionEvent: { updated: vi.fn() },
    dispatchActionEvent: vi.fn(),
}));

const { UaiConversationRepository } = await import("./conversation.repository.js");

const resource = { id: "resource-1", resourceTypeId: "text", name: "Notes", sortOrder: 0, injectionMode: "Always" };

function response(overrides: Partial<ConversationResponseModel> = {}): ConversationResponseModel {
    return {
        id: "chat-1",
        projectId: null,
        title: "Old title",
        contextIds: [],
        contextAttributions: [],
        resources: [],
        startedByUserKey: "user-1",
        startedByName: "Jane",
        access: "Owner",
        isStandingIn: false,
        isPinned: false,
        isArchived: false,
        isArchivedForEveryone: false,
        hasActiveShares: false,
        dateCreated: "2026-12-01T00:00:00Z",
        dateModified: "2026-12-01T00:00:00Z",
        ...overrides,
    };
}

/** The row as the sidebar list returns it: no resources, and possibly out of date. */
const listed = response();

const changes = [
    ["pin", (r: InstanceType<typeof UaiConversationRepository>) => r.setPinned(listed, true), { isPinned: true }],
    ["rename", (r: InstanceType<typeof UaiConversationRepository>) => r.rename(listed, "New"), { title: "New" }],
    [
        "move",
        (r: InstanceType<typeof UaiConversationRepository>) => r.moveToProject(listed, "project-1"),
        { projectId: "project-1" },
    ],
] as const;

describe.each(changes)("UaiConversationRepository %s from a list row", (_name, change, expected) => {
    let repository: InstanceType<typeof UaiConversationRepository>;

    beforeEach(() => {
        getById.mockResolvedValue({ data: response({ resources: [resource], isArchived: true }) });
        update.mockResolvedValue({});
        repository = new UaiConversationRepository({} as UmbControllerHost);
    });

    afterEach(() => vi.clearAllMocks());

    it("keeps the chat's saved resources", async () => {
        await change(repository);

        expect(update.mock.calls[0][1].resources).toEqual([resource]);
    });

    it("sends the chat's current archived value", async () => {
        await change(repository);

        expect(update.mock.calls[0][1].isArchived).toBe(true);
    });

    it("applies the change", async () => {
        await change(repository);

        expect(update.mock.calls[0][1]).toMatchObject(expected);
    });

    it("writes nothing when the chat can't be read", async () => {
        getById.mockResolvedValue({ error: new Error("Not found") });

        await change(repository);

        expect(update).not.toHaveBeenCalled();
    });
});

describe("UaiConversationRepository restore", () => {
    afterEach(() => vi.clearAllMocks());

    it("sends isArchived false", async () => {
        getById.mockResolvedValue({ data: response({ isArchived: true }) });
        update.mockResolvedValue({});

        await new UaiConversationRepository({} as UmbControllerHost).setArchived(listed, false);

        expect(update.mock.calls[0][1].isArchived).toBe(false);
    });
});
