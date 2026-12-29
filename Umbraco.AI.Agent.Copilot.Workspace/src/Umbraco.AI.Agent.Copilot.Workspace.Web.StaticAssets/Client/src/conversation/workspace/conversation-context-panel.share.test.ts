import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from "vitest";
import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import { umbLocalizationRegistry } from "@umbraco-cms/backoffice/localization";
import { UmbContextProviderController } from "@umbraco-cms/backoffice/context-api";
import { UmbControllerHostElementMixin } from "@umbraco-cms/backoffice/controller-api";
import { UmbBasicState } from "@umbraco-cms/backoffice/observable-api";
import { Subject } from "@umbraco-cms/backoffice/external/rxjs";
import { UMB_CURRENT_USER_CONTEXT } from "@umbraco-cms/backoffice/current-user";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import { manifests as localizations } from "../../lang/manifests.js";

// Stubs sit at the real boundaries: the shares API, the memory API and the confirm dialog.
const getShares = vi.fn();
const stopSharing = vi.fn();
const confirmModal = vi.fn();
const makeOwner = vi.fn();
const shareWith = vi.fn();
const peek = vi.fn();
const getBySpace = vi.fn();
const sharedWithMe = vi.fn();
vi.mock("@umbraco-ai/agent", async () => ({
    UAI_MEMORY_CHANGED_EVENT: "uai-memory-changed",
    escapeForLocalizedHtml: (text: string) => text,
    UaiMemoryRepository: class {
        getBySpace = (...args: unknown[]) => getBySpace(...args);
    },
}));
vi.mock("@umbraco-cms/backoffice/modal", async (importOriginal) => ({
    ...(await importOriginal<typeof import("@umbraco-cms/backoffice/modal")>()),
    umbConfirmModal: (...args: unknown[]) => confirmModal(...args),
}));
// The share picker is a routed modal; its callbacks are what a test can drive.
const picker: { setup?: () => unknown; submit?: (value: unknown) => Promise<void> | void } = {};
vi.mock("@umbraco-cms/backoffice/router", async (importOriginal) => ({
    ...(await importOriginal<typeof import("@umbraco-cms/backoffice/router")>()),
    UmbModalRouteRegistrationController: class {
        addAdditionalPath = () => this;
        onSetup = (setup: () => unknown) => ((picker.setup = setup), this);
        onSubmit = (submit: (value: unknown) => void) => ((picker.submit = submit), this);
        observeRouteBuilder = () => this;
    },
}));
vi.mock("../repository/conversation.repository.js", () => ({
    UaiConversationRepository: class {
        getShares = (...args: unknown[]) => getShares(...args);
        stopSharing = (...args: unknown[]) => stopSharing(...args);
        makeOwner = (...args: unknown[]) => makeOwner(...args);
        share = (...args: unknown[]) => shareWith(...args);
        requestById = async () => ({ error: {} });
        requestSharedWithMe = (...args: unknown[]) => sharedWithMe(...args);
        requestCollection = async () => ({ data: { items: [], total: 0 } });
    },
}));

import "./conversation-context-panel.element.js";
import { UAI_CONVERSATION_WORKSPACE_CONTEXT } from "./conversation-workspace.context.js";
import { UAI_COPILOT_WORKSPACE_HUB_CONTEXT } from "../../hub/copilot-workspace-hub.context.js";
import type { UaiConversationDetailModel } from "../types.js";

const CHAT = "22222222-2222-2222-2222-222222222222";

const share = {
    userKey: "jo",
    userName: "Jo Lindqvist",
    scopeMode: "Collaborative",
    dateShared: "2027-01-20T10:00:00Z",
};

const conversation = (overrides: Partial<UaiConversationDetailModel> = {}): UaiConversationDetailModel => ({
    id: CHAT,
    projectId: null,
    title: "Q1",
    agentIdOrAlias: null,
    profileId: null,
    contextIds: [],
    resources: [],
    isPinned: false,
    isArchived: false,
    isShared: false,
    readonly: false,
    access: "Owner",
    startedByName: "Sam Okafor",
    startedByUserKey: "sam",
    ...overrides,
});
const asMember = () => conversation({ access: "Collaborator" });

class Host extends UmbControllerHostElementMixin(HTMLElement) {}
customElements.define("uai-test-share-panel-host", Host);

let events$: Subject<unknown>;
let connected$: UmbBasicState<boolean>;

async function mount(model: UaiConversationDetailModel, currentUser = "sam", project?: object) {
    const host = document.createElement("uai-test-share-panel-host") as Host;
    document.body.appendChild(host);
    const model$ = new UmbBasicState<UaiConversationDetailModel | undefined>(model);
    const store = {
        getHostElement: () => host,
        conversation$: model$.asObservable(),
        project$: new UmbBasicState(project).asObservable(),
        isResolved$: new UmbBasicState(true).asObservable(),
    };
    new UmbContextProviderController(host, UAI_CONVERSATION_WORKSPACE_CONTEXT, store as never);
    events$ = new Subject();
    connected$ = new UmbBasicState(true);
    new UmbContextProviderController(host, UMB_NOTIFICATION_CONTEXT, {
        getHostElement: () => host,
        peek: (...args: unknown[]) => peek(...args),
    } as never);
    new UmbContextProviderController(host, UAI_COPILOT_WORKSPACE_HUB_CONTEXT, {
        getHostElement: () => host,
        connection: { events$: events$.asObservable(), connected$: connected$.asObservable() },
    } as never);
    new UmbContextProviderController(host, UMB_CURRENT_USER_CONTEXT, {
        getHostElement: () => host,
        unique: new UmbBasicState(currentUser).asObservable(),
    } as never);
    const panel = document.createElement("uai-copilot-workspace-conversation-context-panel");
    host.appendChild(panel);
    await vi.waitFor(() => expect(getShares).toHaveBeenCalled());
    await vi.waitFor(() => expect(list(panel)).toBeTruthy());
    await (panel as unknown as { updateComplete: Promise<unknown> }).updateComplete;
    return { panel, model$ };
}

/** A shared view reads no share list, so there is nothing to wait for but the panel itself. */
async function mountShared(model: UaiConversationDetailModel) {
    const host = document.createElement("uai-test-share-panel-host") as Host;
    document.body.appendChild(host);
    new UmbContextProviderController(host, UAI_CONVERSATION_WORKSPACE_CONTEXT, {
        getHostElement: () => host,
        conversation$: new UmbBasicState(model).asObservable(),
        project$: new UmbBasicState(undefined).asObservable(),
        isResolved$: new UmbBasicState(true).asObservable(),
    } as never);
    const panel = document.createElement("uai-copilot-workspace-conversation-context-panel");
    host.appendChild(panel);
    await (panel as unknown as { updateComplete: Promise<unknown> }).updateComplete;
    return panel;
}

const list = (panel: Element) => panel.shadowRoot!.querySelector("uai-share-list");
const choose = (panel: Element) => panel.shadowRoot!.querySelector("#share-choose");
const stop = (panel: Element) => panel.shadowRoot!.querySelector<HTMLElement>("#stop-sharing");
const listProps = (panel: Element) =>
    list(panel) as unknown as {
        shares: unknown[];
        ownerName?: string;
        currentUserKey?: string;
        target?: { isOwner: boolean; canHandOver: boolean; makeOwner(userKey: string): Promise<void> };
    };

beforeAll(async () => {
    // happy-dom lacks it, and the backoffice router asks about it on every click.
    vi.stubGlobal("SVGAElement", class {});
    vi.stubGlobal("fetch", () => Promise.resolve(new Response("", { status: 404 })));
    if (!HTMLElement.prototype.attachInternals) {
        HTMLElement.prototype.attachInternals = function () {
            return { setValidity: vi.fn(), setFormValue: vi.fn(), form: null } as unknown as ElementInternals;
        };
    }
    umbExtensionsRegistry.registerMany(localizations);
    await umbLocalizationRegistry.loadLanguage("en");
});

beforeEach(() => {
    getShares.mockReset().mockResolvedValue({ data: [share] });
    stopSharing.mockReset().mockResolvedValue({});
    confirmModal.mockReset().mockResolvedValue(undefined);
    makeOwner.mockReset().mockResolvedValue({});
    shareWith.mockReset().mockResolvedValue({});
    peek.mockReset();
    getBySpace.mockReset().mockResolvedValue({ data: undefined });
});

afterEach(() => {
    document.body.innerHTML = "";
});

describe("Feature: the Shared with section", () => {
    describe("Scenario: the owner", () => {
        it("can choose people and stop sharing", async () => {
            const { panel } = await mount(conversation());
            await vi.waitFor(() => expect(stop(panel)).toBeTruthy());
            expect(choose(panel)).toBeTruthy();
        });

        it("has no owner row for themselves", async () => {
            const { panel } = await mount(conversation());
            expect(listProps(panel).ownerName).toBeUndefined();
        });

        it("has no Stop sharing with nobody to stop", async () => {
            getShares.mockResolvedValue({ data: [] });
            const { panel } = await mount(conversation());
            expect(stop(panel)).toBeNull();
        });

        it("stops sharing once confirmed", async () => {
            const { panel } = await mount(conversation());
            await vi.waitFor(() => expect(stop(panel)).toBeTruthy());
            stop(panel)!.click();
            await vi.waitFor(() => expect(stopSharing).toHaveBeenCalledWith(CHAT));
            await vi.waitFor(() => expect(listProps(panel).shares).toEqual([]));
        });

        it("keeps sharing when the confirm is cancelled", async () => {
            confirmModal.mockRejectedValue(new Error("cancelled"));
            const { panel } = await mount(conversation());
            await vi.waitFor(() => expect(stop(panel)).toBeTruthy());
            stop(panel)!.click();
            await vi.waitFor(() => expect(confirmModal).toHaveBeenCalled());
            await (confirmModal.mock.results[0].value as Promise<void>).catch(() => {});
            expect(stopSharing).not.toHaveBeenCalled();
        });
    });

    describe("Scenario: the project owner standing in", () => {
        const standingIn = () => conversation({ isStandingIn: true, startedByUserKey: "lee", startedByName: "Lee" });

        it("has the owner's controls but can't hand over", async () => {
            const { panel } = await mount(standingIn());
            await vi.waitFor(() => expect(stop(panel)).toBeTruthy());
            expect([listProps(panel).target?.isOwner, listProps(panel).target?.canHandOver]).toEqual([true, false]);
        });

        it("sees the starter as the owner", async () => {
            const { panel } = await mount(standingIn());
            expect(listProps(panel).ownerName).toBe("Lee");
        });
    });

    describe("Scenario: a member", () => {
        it("sees no Choose or Stop sharing", async () => {
            const { panel } = await mount(asMember(), "jo");
            await vi.waitFor(() => expect(listProps(panel).shares).toHaveLength(1));
            expect([choose(panel), stop(panel)]).toEqual([null, null]);
        });

        it("sees who the owner is", async () => {
            const { panel } = await mount(asMember(), "jo");
            expect(listProps(panel).ownerName).toBe("Sam Okafor");
        });

        it("loses the owner's controls when they hand the chat over", async () => {
            const { panel, model$ } = await mount(conversation());
            await vi.waitFor(() => expect(stop(panel)).toBeTruthy());
            model$.setValue(conversation({ access: "Collaborator", startedByUserKey: "jo", startedByName: "Jo" }));
            await vi.waitFor(() => expect([choose(panel), stop(panel)]).toEqual([null, null]));
        });
    });

    describe("Scenario: someone else changes who is on the chat", () => {
        it("reads the list again", async () => {
            const { panel } = await mount(asMember(), "jo");
            getShares.mockResolvedValue({ data: [] });
            events$.next({ type: "conversationChanged", conversationId: CHAT, change: "members" });
            await vi.waitFor(() => expect(listProps(panel).shares).toEqual([]));
        });

        it("ignores another chat's change", async () => {
            await mount(conversation());
            getShares.mockClear();
            events$.next({ type: "conversationChanged", conversationId: "other", change: "members" });
            events$.next({ type: "conversationChanged", conversationId: CHAT, change: "members" });
            expect(getShares.mock.calls).toEqual([[CHAT]]);
        });
    });

    describe("Scenario: a chat in a project with nobody on the chat itself", () => {
        const empty = async (model: UaiConversationDetailModel, project: object) => {
            getShares.mockResolvedValue({ data: [] });
            const { panel } = await mount(model, "sam", { id: "p1", contextIds: [], resources: [], ...project });
            return panel.shadowRoot!.textContent!;
        };
        const inProject = () => conversation({ projectId: "p1" });

        it("says project members can see it when the owner's project is shared", async () => {
            expect(await empty(inProject(), { access: "Owner", hasActiveShares: true })).toContain(
                "Everyone in this project can see it.",
            );
        });

        it("says so to a member who started the chat", async () => {
            expect(await empty(inProject(), { access: "Collaborator", hasActiveShares: false })).toContain(
                "Everyone in this project can see it.",
            );
        });

        it("says nobody has it when the project isn't shared", async () => {
            expect(await empty(inProject(), { access: "Owner", hasActiveShares: false })).toContain(
                "Not shared with anyone yet.",
            );
        });
    });

    describe("Scenario: handing over is refused", () => {
        const refuse = async (model: UaiConversationDetailModel, error: unknown) => {
            makeOwner.mockResolvedValue({ error });
            const { panel } = await mount(model);
            await listProps(panel).target!.makeOwner("jo");
            return (peek.mock.calls[0][1] as { data: { message: string } }).data.message;
        };
        const refused = { problemDetails: { status: 400, detail: "User '123' is not a collaborator" } };

        it("names the project rule for a chat in a project", async () => {
            expect(await refuse(conversation({ projectId: "p1" }), refused)).toBe(
                "They need to be a collaborator on this chat's project first, and able to use the backoffice.",
            );
        });

        it("says why for a chat outside a project", async () => {
            expect(await refuse(conversation(), refused)).toBe(
                "They can't be made owner. They need to be a collaborator who can use the backoffice.",
            );
        });

        it("claims no reason for any other failure", async () => {
            expect(await refuse(conversation({ projectId: "p1" }), { problemDetails: { status: 500 } })).toBe(
                "They couldn't be made owner. Try again.",
            );
        });
    });

    describe("Scenario: what Stop sharing says it does", () => {
        const asked = async (model: UaiConversationDetailModel) => {
            confirmModal.mockRejectedValue(new Error("cancelled"));
            const { panel } = await mount(model);
            await vi.waitFor(() => expect(stop(panel)).toBeTruthy());
            stop(panel)!.click();
            await vi.waitFor(() => expect(confirmModal).toHaveBeenCalled());
            return (confirmModal.mock.calls[0][1] as { content: string }).content;
        };

        it("tells the owner they stay the owner", async () => {
            expect(await asked(conversation())).toContain("You stay its owner");
        });

        it("tells a stand-in who keeps access, without calling them the owner", async () => {
            expect(await asked(conversation({ isStandingIn: true, startedByUserKey: "lee" }))).toBe(
                "Everyone this chat is shared with on its own loses that access. People in its project still have it.",
            );
        });
    });

    describe("Scenario: leaving", () => {
        const leave = (panel: Element) => panel.shadowRoot!.querySelector("#leave");
        const listed = async (model: UaiConversationDetailModel, shares = [share]) => {
            getShares.mockResolvedValue({ data: shares });
            const { panel } = await mount(model, model.access === "Owner" ? "sam" : "jo");
            await vi.waitFor(() => expect(listProps(panel).shares).toHaveLength(shares.length));
            await (panel as unknown as { updateComplete: Promise<unknown> }).updateComplete;
            return panel;
        };

        it("is offered to a member", async () => {
            expect(leave(await listed(asMember()))).toBeTruthy();
        });

        it("is offered to an owner with a collaborator", async () => {
            expect(leave(await listed(conversation()))).toBeTruthy();
        });

        it("is not offered to an owner who has only viewers", async () => {
            expect(leave(await listed(conversation(), [{ ...share, scopeMode: "Live" }]))).toBeNull();
        });

        it("is not offered on a chat in a project", async () => {
            expect(leave(await listed(conversation({ access: "Collaborator", projectId: "p1" })))).toBeNull();
        });

        it("is not offered to a project owner standing in", async () => {
            expect(leave(await listed(conversation({ isStandingIn: true, startedByUserKey: "lee" })))).toBeNull();
        });
    });

    describe("Scenario: keeping the list current", () => {
        it("keeps the list when reading it again fails", async () => {
            const { panel } = await mount(conversation());
            await vi.waitFor(() => expect(listProps(panel).shares).toHaveLength(1));
            getShares.mockResolvedValue({ error: new Error("offline") });
            events$.next({ type: "conversationChanged", conversationId: CHAT, change: "members" });
            await vi.waitFor(() => expect(getShares).toHaveBeenCalledTimes(2));
            await getShares.mock.results[1].value;
            expect(listProps(panel).shares).toHaveLength(1);
        });

        it("reads nothing for a change that isn't about members", async () => {
            await mount(conversation());
            events$.next({ type: "conversationChanged", conversationId: CHAT, change: "title" });
            expect(getShares).toHaveBeenCalledTimes(1);
        });

        it("reads again when the hub reconnects", async () => {
            await mount(conversation());
            connected$.setValue(false);
            expect(getShares).toHaveBeenCalledTimes(1);
            connected$.setValue(true);
            expect(getShares).toHaveBeenCalledTimes(2);
        });

        it("leaves the next chat alone when a share finishes after switching", async () => {
            const { model$ } = await mount(conversation());
            let saved!: (value: unknown) => void;
            shareWith.mockReturnValue(new Promise((resolve) => (saved = resolve)));
            picker.setup!();
            const done = picker.submit!({ recipientUserKey: "priya", scopeMode: "Live" });
            model$.setValue(conversation({ id: "other-chat" }));
            await vi.waitFor(() => expect(getShares).toHaveBeenLastCalledWith("other-chat"));
            getShares.mockClear();
            getBySpace.mockClear();
            saved({});
            await done;
            // The handler isn't awaited by the modal, so wait out what it does after the save.
            await vi.waitFor(() => expect(shareWith).toHaveReturned());
            expect([getShares.mock.calls, getBySpace.mock.calls]).toEqual([[], []]);
        });
    });
});

// T31: a project alone also gives a shared view, and then there is nothing to leave.
describe("Feature: Leave on a chat read through its shared view", () => {
    const viewer = () =>
        conversation({ access: "Viewer", isShared: true, readonly: true, startedByUserKey: undefined });
    const mountWith = async (shares: Array<{ conversationId: string }>) => {
        sharedWithMe.mockReset().mockResolvedValue({ data: { items: shares, total: shares.length } });
        return mountShared(viewer());
    };

    it("is offered to someone the chat is shared with", async () => {
        const panel = await mountWith([{ conversationId: CHAT }]);

        await vi.waitFor(() => expect(panel.shadowRoot!.querySelector("#leave")).toBeTruthy());
    });

    it("is not offered to a project viewer with no share of their own", async () => {
        const panel = await mountWith([]);
        await vi.waitFor(() => expect(sharedWithMe).toHaveBeenCalled());
        // Lets the answer reach the screen.
        await new Promise((done) => requestAnimationFrame(done));
        await (panel as unknown as { updateComplete: Promise<unknown> }).updateComplete;

        expect(panel.shadowRoot!.querySelector("#leave")).toBeNull();
    });
});
