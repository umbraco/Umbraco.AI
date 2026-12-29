import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import type { ConversationResponseModel } from "../types.js";

const getById = vi.fn();
const setPinned = vi.fn();
const setArchived = vi.fn();
const update = vi.fn();
const stopSharing = vi.fn();
const transferOwner = vi.fn();
const dispatch = vi.fn();

vi.mock("./conversation.server.data-source.js", () => ({
    UaiConversationServerDataSource: class {
        getById = getById;
        update = update;
        setPinned = setPinned;
        setArchived = setArchived;
        stopSharing = stopSharing;
        transferOwner = transferOwner;
    },
}));

vi.mock("@umbraco-cms/backoffice/repository", () => ({
    UmbRepositoryBase: class {},
}));

vi.mock("@umbraco-ai/core", () => ({
    UaiEntityActionEvent: { updated: vi.fn() },
    dispatchActionEvent: (...args: unknown[]) => dispatch(...args),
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

    it("leaves the archive out, so it can't undo an archive or restore made meanwhile", async () => {
        await change(repository);

        expect(update.mock.calls[0][1]).not.toHaveProperty("isArchived");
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

// Members archive chats they can't update, so an archive never goes through the owner's update.
describe.each([
    [true, false],
    [true, true],
    [false, false],
    [false, true],
])("UaiConversationRepository setArchived %s, for everyone %s", (isArchived, forEveryone) => {
    afterEach(() => vi.clearAllMocks());

    it("uses the archive route, without saving the chat", async () => {
        setArchived.mockResolvedValue({});

        await new UaiConversationRepository({} as UmbControllerHost).setArchived("chat-1", isArchived, forEveryone);

        expect([setArchived.mock.calls[0], update.mock.calls.length]).toEqual([["chat-1", isArchived, forEveryone], 0]);
    });
});

describe.each([
    ["stopSharing", stopSharing, (r: InstanceType<typeof UaiConversationRepository>) => r.stopSharing("chat-1")],
    ["makeOwner", transferOwner, (r: InstanceType<typeof UaiConversationRepository>) => r.makeOwner("chat-1", "jo")],
] as const)("UaiConversationRepository %s", (_name, call, run) => {
    const repository = () => new UaiConversationRepository({} as UmbControllerHost);

    afterEach(() => vi.clearAllMocks());

    it("has the open chat read again once it is done", async () => {
        call.mockResolvedValue({});

        await run(repository());

        expect(dispatch).toHaveBeenCalledTimes(1);
    });

    it("changes nothing on screen when refused", async () => {
        call.mockResolvedValue({ error: new Error("no") });

        await run(repository());

        expect(dispatch).not.toHaveBeenCalled();
    });
});

describe("UaiConversationRepository setPinned", () => {
    // Members pin chats they can't update, so a pin never goes through the owner's update.
    it("pins for the user alone, without saving the chat", async () => {
        getById.mockClear();
        setPinned.mockResolvedValue({});

        await new UaiConversationRepository({} as UmbControllerHost).setPinned("chat-1", true);

        expect([setPinned.mock.calls.at(-1), update.mock.calls.length, getById.mock.calls.length]).toEqual([
            ["chat-1", true],
            0,
            0,
        ]);
    });
});
