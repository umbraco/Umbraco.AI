import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { UmbContextProviderController } from "@umbraco-cms/backoffice/context-api";
import { UmbControllerHostElementMixin } from "@umbraco-cms/backoffice/controller-api";
import { UmbEntityContext } from "@umbraco-cms/backoffice/entity";
import { UMB_ACTION_EVENT_CONTEXT } from "@umbraco-cms/backoffice/action";

const resolveChat = vi.fn();
const resolveProject = vi.fn();
const getProject = vi.fn();
vi.mock("./leave.flows.js", () => ({
    uaiResolveConversationLeave: (...args: unknown[]) => resolveChat(...args),
    uaiResolveProjectLeave: (...args: unknown[]) => resolveProject(...args),
}));
vi.mock("../../project/repository/project.repository.js", () => ({
    UaiProjectRepository: class {
        requestById = (...args: unknown[]) => getProject(...args);
    },
}));
vi.mock("@umbraco-ai/core", () => ({ UaiEntityActionEvent: { UPDATED: "updated" } }));

const { UAI_COPILOT_WORKSPACE_HUB_CONTEXT } = await import("../../hub/copilot-workspace-hub.context.js");
const { FakeHub } = await import("../../hub/fake-hub.js");
const { UAI_CONVERSATION_ENTITY_TYPE, UAI_PROJECT_ENTITY_TYPE } = await import("../../constants.js");
const { UaiConversationLeaveCondition, UaiProjectAccessCondition } = await import("./leave.conditions.js");
const { UaiConversationEntityContext } = await import("../../conversation/entity/conversation-entity.context.js");
const { UaiConversationStateCondition } = await import("../../conversation/entity/conversation-state.conditions.js");

class Host extends UmbControllerHostElementMixin(HTMLElement) {}
customElements.define("uai-test-leave-condition-host", Host);

const host = () => {
    const element = document.createElement("uai-test-leave-condition-host") as Host;
    document.body.appendChild(element);
    return element;
};
const args = (config: object) => ({ host: undefined, config: { alias: "c", ...config }, onChange: () => {} }) as never;

beforeEach(() => {
    resolveChat.mockReset();
    resolveProject.mockReset();
    getProject.mockReset();
});
afterEach(() => {
    document.body.innerHTML = "";
});

describe("conversation owner conditions", () => {
    const allowed = { access: "Owner", isStandingIn: false };

    it.each([
        ["owner", { access: "Owner", isStandingIn: false }, true],
        ["owner", { access: "Owner", isStandingIn: true }, true],
        ["owner", { access: "Collaborator", isStandingIn: false }, false],
        ["owner", undefined, false],
        ["canMove", { access: "Owner", isStandingIn: false }, true],
        ["canMove", { access: "Owner", isStandingIn: true }, false],
    ])("%s with %o is %s", async (match, model, expected) => {
        const node = host();
        const context = new UaiConversationEntityContext(node);
        context.setModel(allowed as never);
        const condition = new UaiConversationStateCondition(node, args({ match }));
        // Permitted first, so a "false" below is the condition's answer and not its starting value.
        await vi.waitFor(() => expect(condition.permitted).toBe(true));

        context.setModel(model as never);

        expect(condition.permitted).toBe(expected);
    });
});

/** Resolves once the read the condition made has answered and it has acted on it. */
const answered = async (read: typeof resolveChat) => {
    await vi.waitFor(() => expect(read).toHaveBeenCalled());
    await read.mock.results[0].value;
    await Promise.resolve();
    await Promise.resolve();
};

// "archived" was released, so a manifest outside this package may still ask for it.
describe("conversation archive conditions", () => {
    it.each([
        ["archived", "Owner", true],
        ["archived", "Collaborator", true],
        ["restorable", "Owner", true],
        ["restorable", "Collaborator", false],
    ])("%s for a %s on a chat archived for everyone is %s", async (match, access, expected) => {
        const node = host();
        const context = new UaiConversationEntityContext(node);
        context.setModel({ access, isArchived: true, isArchivedForEveryone: true } as never);

        const condition = new UaiConversationStateCondition(node, args({ match }));

        await vi.waitFor(() => expect(condition.permitted).toBe(expected));
    });
});

describe("UaiConversationLeaveCondition", () => {
    const permitted = async () => {
        const node = host();
        new UaiConversationEntityContext(node).setSharedRow({ id: "c1", title: "T", ownerName: "Sam" });
        const condition = new UaiConversationLeaveCondition(node, args({}));
        await answered(resolveChat);
        return condition.permitted;
    };

    it("permits when there is a leave to take", async () => {
        resolveChat.mockResolvedValue({ mode: "member" });
        expect(await permitted()).toBe(true);
    });

    it("refuses when there isn't", async () => {
        resolveChat.mockResolvedValue(undefined);
        expect(await permitted()).toBe(false);
    });
});

describe("UaiProjectAccessCondition", () => {
    const permitted = async (match: string, read: typeof resolveChat) => {
        const node = host();
        const entity = new UmbEntityContext(node);
        entity.setEntityType("project");
        entity.setUnique("p1");
        const condition = new UaiProjectAccessCondition(node, args({ match }));
        await answered(read);
        return condition.permitted;
    };

    it.each([
        ["owner", "Owner", true],
        ["owner", "Collaborator", false],
        ["writer", "Collaborator", true],
        ["writer", "Viewer", false],
    ])("%s for a %s is %s", async (match, access, expected) => {
        getProject.mockResolvedValue({ data: { access } });
        expect(await permitted(match, getProject)).toBe(expected);
    });

    it.each([
        [undefined, false],
        [{ mode: "member" }, true],
    ])("leave with %o to take is %s", async (target, expected) => {
        resolveProject.mockResolvedValue(target);
        expect(await permitted("leave", resolveProject)).toBe(expected);
    });
});

describe("when who has access changes after the first answer", () => {
    /** A host with the hub and the action events around it. */
    const surroundings = () => {
        const node = host();
        const hub = new FakeHub();
        const actions = Object.assign(new EventTarget(), { getHostElement: () => undefined });
        new UmbContextProviderController(node, UMB_ACTION_EVENT_CONTEXT, actions as never);
        new UmbContextProviderController(node, UAI_COPILOT_WORKSPACE_HUB_CONTEXT, {
            connection: hub,
            getHostElement: () => undefined,
        } as never);
        const updated = (entityType: string, unique: string) =>
            actions.dispatchEvent(
                Object.assign(new Event("updated"), { getEntityType: () => entityType, getUnique: () => unique }),
            );
        return { node, hub, updated };
    };

    const chat = async () => {
        const around = surroundings();
        new UaiConversationEntityContext(around.node).setSharedRow({ id: "c1", title: "T", ownerName: "Sam" });
        const condition = new UaiConversationLeaveCondition(around.node, args({}));
        await answered(resolveChat);
        return { ...around, condition };
    };

    const project = async (match: string, read: typeof resolveChat) => {
        const around = surroundings();
        const entity = new UmbEntityContext(around.node);
        entity.setEntityType(UAI_PROJECT_ENTITY_TYPE);
        entity.setUnique("p1");
        const condition = new UaiProjectAccessCondition(around.node, args({ match }));
        await answered(read);
        return { ...around, condition };
    };

    it("asks again about a chat that was updated", async () => {
        resolveChat.mockResolvedValue(undefined);
        const { condition, updated } = await chat();
        resolveChat.mockResolvedValue({ mode: "member" });

        updated(UAI_CONVERSATION_ENTITY_TYPE, "c1");

        await vi.waitFor(() => expect(condition.permitted).toBe(true));
    });

    it("asks again about a Viewer's row with the row's chat, as they can't read it by id", async () => {
        const model = { id: "c1", access: "Viewer", projectId: "p1" };
        const around = surroundings();
        new UaiConversationEntityContext(around.node).setModel(model as never);
        new UaiConversationLeaveCondition(around.node, args({}));
        await answered(resolveChat);
        resolveChat.mockClear();

        around.updated(UAI_CONVERSATION_ENTITY_TYPE, "c1");

        await vi.waitFor(() => expect(resolveChat).toHaveBeenCalled());
        expect(resolveChat.mock.calls[0][2]).toMatchObject({ model });
    });

    it.each(["members", "project"])("asks again when the hub says a chat's %s changed", async (change) => {
        resolveChat.mockResolvedValue({ mode: "member" });
        const { condition, hub } = await chat();
        resolveChat.mockResolvedValue(undefined);

        hub.events.next({ type: "conversationChanged", conversationId: "c1", change });

        await vi.waitFor(() => expect(condition.permitted).toBe(false));
    });

    it("asks again about a project that was updated", async () => {
        getProject.mockResolvedValue({ data: { access: "Owner" } });
        const { condition, updated } = await project("owner", getProject);
        getProject.mockResolvedValue({ data: { access: "Collaborator" } });

        updated(UAI_PROJECT_ENTITY_TYPE, "p1");

        await vi.waitFor(() => expect(condition.permitted).toBe(false));
    });

    it("asks again when the hub says a project's members changed", async () => {
        resolveProject.mockResolvedValue(undefined);
        const { condition, hub } = await project("leave", resolveProject);
        resolveProject.mockResolvedValue({ mode: "member" });

        hub.events.next({ type: "projectChanged", projectId: "p1", change: "members" });

        await vi.waitFor(() => expect(condition.permitted).toBe(true));
    });

    it("does not take the answer of a read started before the change", async () => {
        const answers: Array<(value: unknown) => void> = [];
        getProject.mockImplementation(() => new Promise((resolve) => answers.push(resolve)));
        const around = surroundings();
        const entity = new UmbEntityContext(around.node);
        entity.setEntityType(UAI_PROJECT_ENTITY_TYPE);
        entity.setUnique("p1");
        const condition = new UaiProjectAccessCondition(around.node, args({ match: "owner" }));
        await vi.waitFor(() => expect(answers).toHaveLength(1));

        around.updated(UAI_PROJECT_ENTITY_TYPE, "p1");
        answers[1]?.({ data: { access: "Owner" } });
        answers[0]({ data: { access: "Viewer" } });

        await vi.waitFor(() => expect(condition.permitted).toBe(true));
    });
});

describe("UaiProjectAccessCondition for a project that isn't saved yet", () => {
    it("permits its creator to write, without asking the server", async () => {
        const node = host();
        const entity = new UmbEntityContext(node);
        entity.setEntityType(UAI_PROJECT_ENTITY_TYPE);
        entity.setUnique("00000000-0000-0000-0000-000000000000");

        const condition = new UaiProjectAccessCondition(node, args({ match: "writer" }));

        await vi.waitFor(() => expect(condition.permitted).toBe(true));
        expect(getProject).not.toHaveBeenCalled();
    });
});
