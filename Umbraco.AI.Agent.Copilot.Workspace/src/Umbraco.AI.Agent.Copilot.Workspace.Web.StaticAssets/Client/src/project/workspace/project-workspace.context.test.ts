// T20: saving a project's attachments, for members and owners, and what a refusal leaves behind.
import { beforeEach, describe, expect, it, vi } from "vitest";
import { UmbControllerHostElementMixin } from "@umbraco-cms/backoffice/controller-api";
import { UmbContextProviderController } from "@umbraco-cms/backoffice/context-api";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import { UaiPartialUpdateCommand } from "@umbraco-ai/core";

const requestById = vi.fn();
const create = vi.fn();
const update = vi.fn();
const updateAttachments = vi.fn();
vi.mock("../repository/project.repository.js", () => ({
    UaiProjectRepository: class {
        requestById = (...args: unknown[]) => requestById(...args);
        create = (...args: unknown[]) => create(...args);
        update = (...args: unknown[]) => update(...args);
        updateAttachments = (...args: unknown[]) => updateAttachments(...args);
    },
}));
vi.mock("./project-memory.manager.js", () => ({
    UaiProjectMemoryManager: class {
        load = () => Promise.resolve();
        clear = () => {};
    },
}));

import { UaiProjectWorkspaceContext } from "./project-workspace.context.js";
import type { UaiProjectDetailModel } from "../types.js";

const ID = "44444444-4444-4444-4444-444444444444";
const project = (overrides: object = {}) => ({
    data: {
        id: ID,
        name: "Spring",
        description: null,
        instructions: "Be brief",
        contextIds: ["a"],
        contextAttributions: [],
        resources: [],
        access: "Owner",
        ownerName: "Sam",
        ...overrides,
    },
});
const refused = { error: { problemDetails: { status: 403 } } };

class Host extends UmbControllerHostElementMixin(HTMLElement) {}
customElements.define("uai-test-project-host", Host);

const peek = vi.fn();

async function open(access = "Owner") {
    const host = document.createElement("uai-test-project-host") as Host;
    document.body.appendChild(host);
    new UmbContextProviderController(host, UMB_NOTIFICATION_CONTEXT, { getHostElement: () => host, peek } as never);
    const context = new UaiProjectWorkspaceContext(host);
    requestById.mockResolvedValue(project({ access }));
    await context.getContext(UMB_NOTIFICATION_CONTEXT);
    await context.load(ID);
    return context;
}
const change = (context: UaiProjectWorkspaceContext, part: Partial<UaiProjectDetailModel>) =>
    context.handleCommand(new UaiPartialUpdateCommand<UaiProjectDetailModel>(part, Object.keys(part)[0]));

beforeEach(() => {
    vi.clearAllMocks();
    update.mockResolvedValue({});
});

describe("Feature: a member saving a project", () => {
    it("saves only the attachments, keeping what others added meanwhile", async () => {
        const context = await open("Collaborator");
        requestById.mockResolvedValue(project({ access: "Collaborator", contextIds: ["a", "c"] }));
        updateAttachments.mockResolvedValue(project({ access: "Collaborator", contextIds: ["a", "c", "b"] }));

        change(context, { contextIds: ["a", "b"] });
        await context.submit();

        expect([updateAttachments.mock.calls[0][1].contextIds, update.mock.calls.length]).toEqual([["a", "c", "b"], 0]);
    });

    it("sends nothing when the attachments are unchanged", async () => {
        const context = await open("Collaborator");

        await context.submit();

        expect(updateAttachments.mock.calls.length + update.mock.calls.length).toBe(0);
    });
});

describe("Feature: an owner saving a project", () => {
    it("doesn't undo what a member attached while it was open", async () => {
        const context = await open();
        requestById.mockResolvedValue(project({ contextIds: ["a", "c"] }));

        change(context, { instructions: "Be thorough" });
        await context.submit();

        expect(update.mock.calls[0][1].contextIds).toEqual(["a", "c"]);
    });

    async function refuse() {
        const context = await open();
        updateAttachments.mockResolvedValueOnce(refused);
        change(context, { instructions: "Be thorough" });
        change(context, { contextIds: ["a", "forbidden"] });
        await context.submit().catch(() => {});
        return context;
    }

    it("says why a refused save failed", async () => {
        await refuse();

        expect(peek).toHaveBeenCalledWith("danger", {
            data: { message: expect.stringContaining("uaiCopilotWorkspace_attachmentsRefused") },
        });
    });

    it("rolls back the attachments and keeps the other edits", async () => {
        const model = (await refuse()).getData()!;

        expect([model.contextIds, model.instructions]).toEqual([["a"], "Be thorough"]);
    });

    it("saves the kept edits on the next save, without the refused item", async () => {
        const context = await refuse();

        await context.submit();

        expect(update.mock.calls[0][1]).toMatchObject({ instructions: "Be thorough", contextIds: ["a"] });
    });
});

describe("Feature: a save that fails without being refused", () => {
    it("keeps the attachment edits for the next save", async () => {
        const context = await open();
        updateAttachments.mockResolvedValue({ error: { problemDetails: { status: 500 } } });
        change(context, { contextIds: ["a", "b"] });

        await context.submit().catch(() => {});

        expect(context.getData()!.contextIds).toEqual(["a", "b"]);
    });
});

describe("Feature: editing attachments while a save is in flight", () => {
    const item = (id: string) => ({
        id,
        resourceTypeId: "text",
        name: id,
        sortOrder: 0,
        settings: {},
        injectionMode: "Always",
    });

    it("doesn't drop what someone else added on the next save", async () => {
        const context = await open();
        requestById.mockResolvedValue(project({ contextIds: ["a", "z"], resources: [item("theirs")] }));
        let answer!: (value: unknown) => void;
        updateAttachments.mockReturnValueOnce(new Promise((resolve) => (answer = resolve)));
        updateAttachments.mockResolvedValue(project({ contextIds: ["a", "z", "b", "c"] }));
        change(context, { contextIds: ["a", "b"] });
        const saving = context.submit();
        await vi.waitFor(() => expect(updateAttachments).toHaveBeenCalled());

        change(context, { contextIds: ["a", "b", "c"] });
        requestById.mockResolvedValue(project({ contextIds: ["a", "z", "b"], resources: [item("theirs")] }));
        answer(project({ contextIds: ["a", "z", "b"], resources: [item("theirs")] }));
        await saving;
        await context.submit();

        const sent = updateAttachments.mock.calls[1][1];
        expect([sent.contextIds, sent.resources.map((r: { id: string }) => r.id)]).toEqual([
            ["a", "z", "b", "c"],
            ["theirs"],
        ]);
    });

    it("keeps the baseline of a project opened meanwhile", async () => {
        const context = await open();
        let answer!: (value: unknown) => void;
        update.mockReturnValueOnce(new Promise((resolve) => (answer = resolve)));
        change(context, { instructions: "Be thorough" });
        const saving = context.submit();
        await vi.waitFor(() => expect(update).toHaveBeenCalled());

        requestById.mockResolvedValue(project({ id: "other", contextIds: ["x"] }));
        await context.load("other");
        answer({});
        await saving;
        await context.submit();

        expect(updateAttachments).not.toHaveBeenCalled();
    });
});

describe("Feature: a refused new project", () => {
    it("says why and stays unsaved", async () => {
        const context = await open();
        create.mockResolvedValue(refused);
        context.scaffold();

        await context.submit().catch(() => {});

        expect([peek.mock.calls[0][1].data.message, context.getIsNew()]).toEqual([
            expect.stringContaining("uaiCopilotWorkspace_projectCreateRefused"),
            true,
        ]);
    });
});
