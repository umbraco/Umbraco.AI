import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from "vitest";
import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import { umbLocalizationRegistry } from "@umbraco-cms/backoffice/localization";
import { UmbEntityActionBase } from "@umbraco-cms/backoffice/entity-action";
import { manifests as localizations } from "../lang/manifests.js";

const confirmModal = vi.fn();
// The package's own entry resolves to its source barrel here, which leaves this helper out.
vi.mock("@umbraco-ai/agent", async () => {
    const format =
        await import("../../../../../../Umbraco.AI.Agent/src/Umbraco.AI.Agent.Web.StaticAssets/Client/src/memory/format.js");
    return { escapeForLocalizedHtml: format.escapeForLocalizedHtml };
});
vi.mock("@umbraco-cms/backoffice/modal", async (importOriginal) => ({
    ...(await importOriginal<typeof import("@umbraco-cms/backoffice/modal")>()),
    umbConfirmModal: (...args: unknown[]) => confirmModal(...args),
}));

import "./share-list.element.js";
// Loaded up front: the first transform of its imports outlasts a waitFor.
import "./entity-actions/make-owner.action.js";
import { shareManifests } from "./manifests.js";
import { UAI_SHARE_ENTITY_TYPE } from "../constants.js";
import type { UaiShareListElement } from "./share-list.element.js";
import type { UaiShareTarget } from "./share.entity.js";

const share = (userKey: string, userName: string, scopeMode: string) => ({
    userKey,
    userName,
    scopeMode,
    dateShared: "2027-01-20T10:00:00Z",
});

const SHARES = [share("jo", "Jo Lindqvist", "Collaborative"), share("anders", "Anders Kristensen", "Live")];

const remove = vi.fn();
const makeOwner = vi.fn();

const target = (overrides: Partial<UaiShareTarget> = {}): UaiShareTarget => ({
    parent: { entityType: "uai:copilot-workspace-conversation", unique: "chat-1" },
    isOwner: true,
    canHandOver: true,
    remove,
    makeOwner,
    ...overrides,
});

async function mount(props: Partial<UaiShareListElement>) {
    const list = document.createElement("uai-share-list") as UaiShareListElement;
    Object.assign(list, { shares: SHARES, ...props });
    document.body.appendChild(list);
    await list.updateComplete;
    return list;
}

const rows = (list: Element) => [...list.shadowRoot!.querySelectorAll("uai-share-row")];
const node = (row: Element) => row.shadowRoot!.querySelector("uui-ref-node")!;
const buttons = (row: Element) =>
    [...row.shadowRoot!.querySelectorAll("uui-button")].map((b) => b.getAttribute("title"));
const button = (row: Element, label: string) =>
    row.shadowRoot!.querySelector<HTMLElement>(`uui-button[title="${label}"]`)!;

/**
 * Waits for an owner's list mounted afterwards to get its buttons, so that the lists before it have had
 * their conditions and apis resolved too, and a missing button means refused rather than not there yet.
 */
async function laterOwnerListHasButtons() {
    const later = await mount({ target: target() });
    await vi.waitFor(() => expect(buttons(rows(later)[0])).toHaveLength(2));
}

beforeAll(async () => {
    // happy-dom lacks it, and the backoffice router asks about it on every click.
    vi.stubGlobal("SVGAElement", class {});
    vi.stubGlobal("fetch", () => Promise.resolve(new Response("", { status: 404 })));
    if (!HTMLElement.prototype.attachInternals) {
        HTMLElement.prototype.attachInternals = function () {
            return { setValidity: vi.fn(), setFormValue: vi.fn(), form: null } as unknown as ElementInternals;
        };
    }
    umbExtensionsRegistry.registerMany([
        ...localizations,
        ...shareManifests,
        {
            type: "localization",
            alias: "Test.Localization.En",
            name: "English",
            meta: { culture: "en", localizations: { general: { remove: "Remove" } } },
        } as never,
    ]);
    await umbLocalizationRegistry.loadLanguage("en");
    await vi.waitFor(() => {
        const en = umbLocalizationRegistry.localizations.get("en") as unknown as Record<string, unknown> | undefined;
        expect(en?.["uaiCopilotWorkspace_shareMakeOwner"]).toBeDefined();
    });
});

beforeEach(() => {
    confirmModal.mockReset().mockResolvedValue(undefined);
    remove.mockReset();
    makeOwner.mockReset();
});

afterEach(() => {
    document.body.innerHTML = "";
});

describe("Feature: the Shared with list", () => {
    describe("Scenario: the owner looks at the list", () => {
        it("shows each person with their role", async () => {
            const list = await mount({ target: target() });
            expect(rows(list).map((r) => [node(r).getAttribute("name"), node(r).getAttribute("detail")])).toEqual([
                ["Jo Lindqvist", "Collaborator"],
                ["Anders Kristensen", "Viewer"],
            ]);
        });

        it("gives a Collaborator row Make owner and Remove", async () => {
            const list = await mount({ target: target() });
            await vi.waitFor(() => expect(buttons(rows(list)[0])).toEqual(["Make owner", "Remove"]));
        });

        it("gives a Viewer row Remove only", async () => {
            const list = await mount({ target: target() });
            await laterOwnerListHasButtons();
            expect(buttons(rows(list)[1])).toEqual(["Remove"]);
        });
    });

    describe("Scenario: the project owner standing in", () => {
        it("can remove but not hand over", async () => {
            const list = await mount({ target: target({ canHandOver: false }) });
            await laterOwnerListHasButtons();
            expect(buttons(rows(list)[0])).toEqual(["Remove"]);
        });
    });

    describe("Scenario: a member looks at the list", () => {
        it("has no row buttons", async () => {
            const list = await mount({ target: target({ isOwner: false, canHandOver: false }) });
            await laterOwnerListHasButtons();
            expect(rows(list).flatMap(buttons)).toEqual([]);
        });

        it("shows the owner first and marks their own row", async () => {
            const list = await mount({
                target: target({ isOwner: false, canHandOver: false }),
                ownerName: "Sam Okafor",
                currentUserKey: "JO",
            });
            const own = list.shadowRoot!.querySelector("uui-ref-node.owner")!;
            expect([own.getAttribute("name"), own.getAttribute("detail")]).toEqual(["Sam Okafor", "Owner"]);
            expect(node(rows(list)[0]).getAttribute("name")).toBe("Jo Lindqvist (you)");
        });
    });

    describe("Scenario: access changes while the list is open", () => {
        it("takes the owner's buttons away", async () => {
            const list = await mount({ target: target() });
            await vi.waitFor(() => expect(buttons(rows(list)[0])).toHaveLength(2));
            list.target = target({ isOwner: false, canHandOver: false });
            await vi.waitFor(() => expect(buttons(rows(list)[0])).toEqual([]));
        });
    });

    describe("Scenario: using a row button", () => {
        it("removes that person", async () => {
            const list = await mount({ target: target() });
            await vi.waitFor(() => expect(buttons(rows(list)[0])).toHaveLength(2));
            button(rows(list)[0], "Remove").click();
            await vi.waitFor(() => expect(remove).toHaveBeenCalledWith("jo"));
        });

        it("asks before making them the owner", async () => {
            const list = await mount({ target: target() });
            await vi.waitFor(() => expect(buttons(rows(list)[0])).toHaveLength(2));
            button(rows(list)[0], "Make owner").click();
            await vi.waitFor(() => expect(makeOwner).toHaveBeenCalledWith("jo"));
            expect((confirmModal.mock.calls[0][1] as { content: string }).content).toBe(
                "Make Jo Lindqvist the owner? You'll stay as a collaborator.",
            );
        });

        it("changes nothing when the confirm is cancelled", async () => {
            confirmModal.mockRejectedValue(new Error("cancelled"));
            const list = await mount({ target: target() });
            await vi.waitFor(() => expect(buttons(rows(list)[0])).toHaveLength(2));
            button(rows(list)[0], "Make owner").click();
            await vi.waitFor(() => expect(confirmModal).toHaveBeenCalled());
            // Registered after the action's own await, so this runs once it has handled the cancel.
            await (confirmModal.mock.results[0].value as Promise<void>).catch(() => {});
            expect(makeOwner).not.toHaveBeenCalled();
        });
    });

    describe("Scenario: a screen reader reaches a row button", () => {
        it("hears whose it is", async () => {
            const list = await mount({ target: target() });
            await vi.waitFor(() => expect(buttons(rows(list)[1])).toEqual(["Remove"]));
            expect(button(rows(list)[1], "Remove").getAttribute("label")).toBe("Remove: Anders Kristensen");
        });
    });

    describe("Scenario: another package's button misbehaves", () => {
        const ran = vi.fn();
        class FailingAction extends UmbEntityActionBase<never> {
            override async execute() {
                ran();
                throw new Error("boom");
            }
        }
        const register = () =>
            umbExtensionsRegistry.register({
                type: "entityAction",
                alias: "Test.Share.Failing",
                name: "Failing action",
                api: FailingAction,
                forEntityTypes: [UAI_SHARE_ENTITY_TYPE],
            } as never);
        afterEach(() => umbExtensionsRegistry.unregister("Test.Share.Failing"));

        it("names a button with no meta after its manifest", async () => {
            register();
            const list = await mount({ target: target() });
            await vi.waitFor(() => expect(buttons(rows(list)[1])).toContain("Failing action"));
        });

        it("keeps its failure to itself", async () => {
            register();
            const logged = vi.spyOn(console, "error").mockImplementation(() => {});
            const list = await mount({ target: target() });
            await vi.waitFor(() => expect(buttons(rows(list)[1])).toContain("Failing action"));
            button(rows(list)[1], "Failing action").click();
            await vi.waitFor(() => expect(logged).toHaveBeenCalled());
            logged.mockRestore();
        });
    });

    describe("Scenario: another package adds a row button", () => {
        const executed = vi.fn();
        class OtherAction extends UmbEntityActionBase<never> {
            override async execute() {
                executed(this.args.unique);
            }
        }

        it("renders and runs it", async () => {
            umbExtensionsRegistry.register({
                type: "entityAction",
                alias: "Test.Share.Other",
                name: "Other",
                api: OtherAction,
                forEntityTypes: [UAI_SHARE_ENTITY_TYPE],
                meta: { icon: "icon-message", label: "Say hello" },
            } as never);
            const list = await mount({ target: target() });
            await vi.waitFor(() => expect(buttons(rows(list)[1])).toContain("Say hello"));
            button(rows(list)[1], "Say hello").click();
            await vi.waitFor(() => expect(executed).toHaveBeenCalledWith("anders"));
            umbExtensionsRegistry.unregister("Test.Share.Other");
        });
    });
});
