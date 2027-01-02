// MEM-14 — Project memory (AC3-AC7, AC12)
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from "vitest";
import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import { umbLocalizationRegistry } from "@umbraco-cms/backoffice/localization";
import { UmbApiError } from "@umbraco-cms/backoffice/resources";
import type { UaiMemoryModel } from "@umbraco-ai/agent";
import { manifests as localizations } from "../../../lang/manifests.js";

// Stub at the real boundary: the memory API the repository calls. The Agent package's barrel pulls in
// its whole frontend, so the pieces under test come from their own files.
const getBySpace = vi.fn();
const keep = vi.fn();
vi.mock("@umbraco-ai/agent", async () => {
    const format =
        await import("../../../../../../../../Umbraco.AI.Agent/src/Umbraco.AI.Agent.Web.StaticAssets/Client/src/memory/format.js");
    return {
        UAI_MEMORY_CHANGED_EVENT: "uai-memory-changed",
        isMemoryLayerFull: format.isMemoryLayerFull,
        UaiMemoryRepository: class {
            getBySpace = (...args: unknown[]) => getBySpace(...args);
        },
    };
});
vi.mock(
    "../../../../../../../../Umbraco.AI.Agent/src/Umbraco.AI.Agent.Web.StaticAssets/Client/src/memory/repository/memory.repository.js",
    () => ({
        UaiMemoryRepository: class {
            keep = (...args: unknown[]) => keep(...args);
            delete = vi.fn();
        },
    }),
);

import "@umbraco-cms/backoffice/modal";
import "../../../../../../../../Umbraco.AI.Agent/src/Umbraco.AI.Agent.Web.StaticAssets/Client/src/memory/components/memory-list.element.js";
import "./project-memory-workspace-view.element.js";
import { UaiProjectMemoryManager } from "../project-memory.manager.js";
import { uaiKeepFailedMessageKey, uaiProjectMemoryGroups } from "../project-memory.helpers.js";
import { UAI_PROJECT_MEMORY_VIEW_ALIAS } from "../../../constants.js";
import type { UaiCopilotWorkspaceProjectMemoryViewElement } from "./project-memory-workspace-view.element.js";
import { UmbControllerHostElementMixin } from "@umbraco-cms/backoffice/controller-api";
import { UmbHintController } from "@umbraco-cms/backoffice/hint";
import { UmbObjectState } from "@umbraco-cms/backoffice/observable-api";
import { UAI_PROJECT_WORKSPACE_CONTEXT } from "../project-workspace.context-token.js";
import { UmbContextProviderController } from "@umbraco-cms/backoffice/context-api";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";

// Deep relative imports below reach into the Agent package on purpose: its barrel pulls in the whole frontend.
const PROJECT = "11111111-1111-1111-1111-111111111111";

const memory = (overrides: Partial<UaiMemoryModel> = {}): UaiMemoryModel => ({
    id: crypto.randomUUID(),
    text: "The rebrand launches in March",
    spaceType: "project",
    spaceKey: PROJECT,
    agentId: null,
    kind: "Fact",
    status: "Active",
    expiresAt: null,
    holdReason: null,
    savedBy: { key: "u1", name: "Anna Holm" },
    dateCreated: "2026-11-24T10:00:00Z",
    dateModified: "2026-11-24T10:00:00Z",
    canEdit: true,
    ...overrides,
});

class Host extends UmbControllerHostElementMixin(HTMLElement) {}
customElements.define("uai-test-memory-host", Host);

const peek = vi.fn();
let hints: UmbHintController;
let manager: UaiProjectMemoryManager;
let view: UaiCopilotWorkspaceProjectMemoryViewElement;
/** The reader's role on the project of the next mount. */
let access = "Owner";

/** Mounts the real view inside a host that provides the workspace's memory manager, as the editor does. */
async function mount() {
    const host = document.createElement("uai-test-memory-host") as Host;
    document.body.appendChild(host);
    hints = new UmbHintController(host, { viewAlias: null });
    manager = new UaiProjectMemoryManager(host, hints);
    const workspace = {
        getHostElement: () => host,
        getEntityType: () => "uai:copilot-workspace-project",
        memory: manager,
        model: new UmbObjectState({ unique: PROJECT, name: "Spring rebrand", access }).asObservable(),
    };
    new UmbContextProviderController(host, UAI_PROJECT_WORKSPACE_CONTEXT, workspace as never);
    new UmbContextProviderController(host, UMB_NOTIFICATION_CONTEXT, { getHostElement: () => host, peek } as never);
    view = document.createElement(
        "uai-copilot-workspace-project-memory-view",
    ) as UaiCopilotWorkspaceProjectMemoryViewElement;
    host.appendChild(view);
    await manager.load(PROJECT);
    await view.updateComplete;
    await vi.waitFor(() => expect(view.shadowRoot!.querySelector("uai-memory-list, #empty")).not.toBeNull());
    return view;
}

const list = () => view.shadowRoot!.querySelector("uai-memory-list")!;
const rows = () => [...list().shadowRoot!.querySelectorAll("tbody tr")];
const headers = () => [...list().shadowRoot!.querySelectorAll("thead th")].map((th) => th.textContent?.trim());
const badge = () => hints.getAll().find((h) => h.path[0] === UAI_PROJECT_MEMORY_VIEW_ALIAS)?.text;

beforeAll(async () => {
    if (!HTMLElement.prototype.attachInternals) {
        HTMLElement.prototype.attachInternals = function () {
            return { setValidity: vi.fn(), setFormValue: vi.fn(), form: null } as unknown as ElementInternals;
        };
    }
    // The Agent package's own dictionary (the shared list's labels) plus the CMS terms the list uses.
    const agentEn = (
        await import("../../../../../../../../Umbraco.AI.Agent/src/Umbraco.AI.Agent.Web.StaticAssets/Client/src/lang/en.js")
    ).default;
    umbExtensionsRegistry.registerMany([
        ...localizations,
        {
            type: "localization",
            alias: "Test.Localization.En",
            name: "English",
            meta: {
                culture: "en",
                localizations: {
                    ...agentEn,
                    general: { status: "Status", discard: "Discard", edit: "Edit", delete: "Delete" },
                },
            },
        } as never,
    ]);
    await umbLocalizationRegistry.loadLanguage("en");
    // The registry loads dictionaries asynchronously after loadLanguage resolves.
    await vi.waitFor(() => {
        const en = umbLocalizationRegistry.localizations.get("en") as unknown as Record<string, unknown> | undefined;
        expect(en?.["uaiCopilotWorkspace_projectMemoryHeadline"]).toBeDefined();
        expect(en?.["general_discard"]).toBeDefined();
    });
});

beforeEach(() => {
    getBySpace.mockReset();
    keep.mockReset();
    peek.mockReset();
    access = "Owner";
});

afterEach(() => {
    document.body.innerHTML = "";
});

describe("Feature: project memory tab", () => {
    describe("Scenario: a project with memories", () => {
        beforeEach(async () => {
            getBySpace.mockResolvedValue({ data: [memory(), memory({ text: "Use short titles" }), memory()] });
            await mount();
        });

        // AC3
        // Status shows only when a memory is held, to explain Keep and Discard.
        it("lists them with Kind, Until, Saved by and Saved columns", () => {
            expect(headers()).toEqual(["Memory", "Kind", "Until", "Saved by", "Saved", ""]);
        });

        it("asks for the project's own space", () => {
            expect(getBySpace).toHaveBeenCalledWith("project", PROJECT);
        });
    });

    describe("Scenario: a project with one held memory and five active ones", () => {
        beforeEach(async () => {
            const active = Array.from({ length: 5 }, (_, i) => memory({ text: `Active ${i}` }));
            getBySpace.mockResolvedValue({ data: [...active, memory({ text: "Pinned fact", status: "Held" })] });
            await mount();
        });

        // AC4
        it("lists the held row first", () => {
            expect(rows()[0].textContent).toContain("Pinned fact");
        });

        // AC5
        it("badges the tab with 1", () => {
            expect(badge()).toBe("1");
        });
    });

    describe("Scenario: a project with only active memories", () => {
        // AC5
        it("shows no badge", async () => {
            getBySpace.mockResolvedValue({ data: [memory()] });
            await mount();
            expect(badge()).toBeUndefined();
        });
    });

    describe("Scenario: a project memory saved by a deleted user", () => {
        // AC6
        it("shows Saved by as A deleted user", async () => {
            getBySpace.mockResolvedValue({ data: [memory({ savedBy: null })] });
            await mount();
            expect(rows()[0].textContent).toContain("A deleted user");
        });
    });

    describe("Scenario: a project with no memories", () => {
        // AC7
        it("shows the empty state about saving facts about the project as you chat", async () => {
            getBySpace.mockResolvedValue({ data: [] });
            await mount();
            expect(view.shadowRoot!.querySelector("#empty")!.textContent).toContain(
                "saves facts about the project as you chat",
            );
        });
    });

    describe("Scenario: the server won't show the project's memory", () => {
        it("shows a load failure note instead of the table", async () => {
            getBySpace.mockResolvedValue({ error: new Error("404") });
            await mount().catch(() => undefined);
            await vi.waitFor(() => expect(view.shadowRoot!.textContent).toContain("couldn't be loaded"));
        });
    });

    describe("Scenario: Keep on a held row in a full project", () => {
        const heldMemory = memory({ text: "Pinned fact", status: "Held" });
        const fullError = new UmbApiError("full", 400, undefined, { title: "Layer full", status: 400, type: "Error" });

        beforeEach(async () => {
            getBySpace.mockResolvedValue({
                data: [...Array.from({ length: 50 }, () => memory()), heldMemory],
            });
            keep.mockResolvedValue({ error: fullError });
            await mount();
            [...list().shadowRoot!.querySelectorAll("uui-button")]
                .find((b) => b.textContent?.trim() === "Keep")!
                .dispatchEvent(new Event("click"));
            await vi.waitFor(() => expect(peek).toHaveBeenCalled());
        });

        // AC12
        it("shows the toast Project memory is full: delete or edit a memory first", () => {
            expect(peek.mock.calls[0][1].data.message).toBe("Project memory is full: delete or edit a memory first");
        });

        // AC12
        it("shows only the project's toast, not the list's general one", () => {
            expect(peek).toHaveBeenCalledTimes(1);
        });

        // AC12
        it("leaves the row held", () => {
            const keepButton = [...rows()[0].querySelectorAll("uui-button")].find(
                (b) => b.textContent?.trim() === "Keep",
            );
            expect([rows()[0].textContent, keepButton !== undefined]).toEqual([
                expect.stringContaining("Pinned fact"),
                true,
            ]);
        });
    });
});

describe("Feature: the project memory tab by role", () => {
    const buttons = () => list().shadowRoot!.querySelectorAll("uui-button, uui-action-bar").length;

    it("gives a collaborator the owner's actions", async () => {
        access = "Collaborator";
        getBySpace.mockResolvedValue({ data: [memory(), memory({ status: "Held" })] });
        await mount();
        expect(
            [...list().shadowRoot!.querySelectorAll("uui-button")].map((b) => b.getAttribute("label")?.split(":")[0]),
        ).toEqual(["Keep", "Discard", "Edit", "Delete"]);
    });

    it("gives a viewer the same list with no actions", async () => {
        access = "Viewer";
        getBySpace.mockResolvedValue({ data: [memory({ canEdit: false }), memory({ canEdit: false })] });
        await mount();
        expect([rows().length, buttons()]).toEqual([2, 0]);
    });

    it("offers a viewer nothing on a list read before they were lowered", async () => {
        access = "Viewer";
        getBySpace.mockResolvedValue({ data: [memory()] });
        await mount();
        expect(buttons()).toBe(0);
    });

    it("drops the old rows and the held badge as soon as it reads again", async () => {
        getBySpace.mockResolvedValue({ data: [memory({ status: "Held" })] });
        await mount();
        getBySpace.mockReturnValue(new Promise(() => {}));

        void manager.load(PROJECT);
        await view.updateComplete;

        expect([badge(), view.shadowRoot!.querySelector("uai-memory-list")]).toEqual([undefined, null]);
    });
});

describe("Feature: project memory helpers", () => {
    it("puts held rows first in the list's group", () => {
        const groups = uaiProjectMemoryGroups([memory({ text: "a" }), memory({ text: "b", status: "Held" })]);
        expect(groups[0].memories.map((m) => m.text)).toEqual(["b", "a"]);
    });

    it("names the general failure for a Keep that failed for another reason", () => {
        expect(uaiKeepFailedMessageKey(new Error("offline"))).toBe("uaiCopilotWorkspace_projectMemoryKeepFailed");
    });
});
