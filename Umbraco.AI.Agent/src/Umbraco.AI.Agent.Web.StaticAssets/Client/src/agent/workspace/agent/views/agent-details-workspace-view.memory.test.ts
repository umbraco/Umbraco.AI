// MEM-03 (AC1, AC2), MEM-02 (AC8): the Memory dropdown on the agent editor's Settings view
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from "vitest";
import { UmbControllerBase } from "@umbraco-cms/backoffice/class-api";
import { UmbElementControllerHost } from "@umbraco-cms/backoffice/controller-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbObjectState } from "@umbraco-cms/backoffice/observable-api";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";

// Stub at the real boundary: the call that reads the site's memory switch.
const getSiteMemoryEnabled = vi.fn();
vi.mock("../../../../memory/site-memory.server.data-source.js", () => ({
    UaiSiteMemoryServerDataSource: class {
        getSiteMemoryEnabled = getSiteMemoryEnabled;
    },
}));

// The view's markdown and code editors start Monaco, which needs a canvas happy-dom doesn't have.
// This spec is about the Memory setting, so those editors are never loaded.
vi.mock("@umbraco-cms/backoffice/markdown-editor", () => ({}));
vi.mock("@umbraco-cms/backoffice/code-editor", () => ({}));

import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import { umbLocalizationRegistry } from "@umbraco-cms/backoffice/localization";
import { UAI_AGENT_WORKSPACE_CONTEXT } from "../agent-workspace.context-token.js";
import type { UaiAgentDetailModel, UaiAgentMemoryMode, UaiStandardAgentConfig } from "../../../types.js";
import { UAI_AGENT_ENTITY_TYPE } from "../../../constants.js";
import { manifests as localizations } from "../../../../lang/manifests.js";
import "./agent-details-workspace-view.element.js";
import type { UaiAgentDetailsWorkspaceViewElement } from "./agent-details-workspace-view.element.js";

// happy-dom doesn't implement ElementInternals.
beforeAll(async () => {
    if (!HTMLElement.prototype.attachInternals) {
        HTMLElement.prototype.attachInternals = function () {
            return { setValidity: vi.fn(), setFormValue: vi.fn(), form: null } as unknown as ElementInternals;
        };
    }
    umbExtensionsRegistry.registerMany(localizations);
    await umbLocalizationRegistry.loadLanguage("en");
});

function agent(memoryMode: UaiAgentMemoryMode): UaiAgentDetailModel {
    return {
        unique: "a1",
        entityType: UAI_AGENT_ENTITY_TYPE,
        alias: "writer",
        name: "Writer",
        description: null,
        agentType: "standard",
        profileId: null,
        surfaceIds: [],
        allowedUserGroupIds: [],
        scope: null,
        config: {
            $type: "standard",
            contextIds: [],
            knowledgeSetIds: [],
            instructions: "Be helpful",
            allowedToolIds: [],
            allowedToolScopeIds: [],
            outputSchema: null,
            memoryMode,
            includePersonalContext: true,
            userGroupPermissions: {},
        },
        guardrailIds: [],
        starterPrompts: [],
        isActive: true,
        dateCreated: null,
        dateModified: null,
        version: 1,
    };
}

async function renderView(model: UaiAgentDetailModel, siteMemoryEnabled = true) {
    getSiteMemoryEnabled.mockResolvedValue({ data: siteMemoryEnabled });
    const handleCommand = vi.fn();
    const wrapper = document.createElement("div");
    document.body.appendChild(wrapper);
    const host = new UmbElementControllerHost(wrapper);
    host.hostConnected();
    class FakeAgentWorkspaceContext extends UmbControllerBase {
        IS_AGENT_WORKSPACE_CONTEXT = true;
        model = new UmbObjectState<UaiAgentDetailModel | undefined>(model).asObservable();
        handleCommand = handleCommand;
        constructor(providerHost: UmbControllerHost) {
            super(providerHost);
            this.provideContext(UAI_AGENT_WORKSPACE_CONTEXT, this as never);
        }
    }
    new FakeAgentWorkspaceContext(host);
    const el = document.createElement("uai-agent-details-workspace-view") as UaiAgentDetailsWorkspaceViewElement;
    wrapper.appendChild(el);
    await vi.waitFor(() => expect(memorySelect(el)).not.toBeNull());
    await getSiteMemoryEnabled.mock.results[0].value;
    await el.updateComplete;
    return { el, handleCommand };
}

type MemorySelect = HTMLElement & { options: { value: string; name: string; selected?: boolean }[]; value: string };
const memorySelect = (el: HTMLElement) =>
    el.shadowRoot!.querySelector(`uui-select[label="Memory"]`) as MemorySelect | null;
const personalContextToggle = (el: HTMLElement) =>
    el.shadowRoot!.querySelector(`uui-toggle[label="Include Personal Context"]`) as
        | (HTMLElement & { checked: boolean })
        | null;
const siteOffTag = (el: HTMLElement) => el.shadowRoot!.querySelector(".memory-site-off");

describe("Feature: the agent's Memory setting", () => {
    beforeEach(() => getSiteMemoryEnabled.mockReset());
    afterEach(() => {
        document.body.innerHTML = "";
    });

    describe("Scenario: a new agent", () => {
        it("shows Off as the selected mode", async () => {
            const { el } = await renderView(agent("off"));
            expect(memorySelect(el)!.options.find((o) => o.selected)!.value).toBe("off");
        });

        it("offers Off, Work only and Work and person", async () => {
            const { el } = await renderView(agent("off"));
            expect(memorySelect(el)!.options.map((o) => o.value)).toEqual(["off", "work", "workAndPerson"]);
        });

        it("labels the options with localized text, not keys", async () => {
            const { el } = await renderView(agent("off"));
            expect(memorySelect(el)!.options[0].name).toBe("Off");
        });
    });

    describe("Scenario: an admin picks Work only", () => {
        it("puts memoryMode 'work' in the agent's config", async () => {
            const { el, handleCommand } = await renderView(agent("off"));
            const select = memorySelect(el)!;
            select.value = "work";
            select.dispatchEvent(new UmbChangeEvent());
            const receiver = agent("off");
            handleCommand.mock.calls[0][0].execute(receiver);
            expect((receiver.config as UaiStandardAgentConfig).memoryMode).toBe("work");
        });
    });

    describe("Scenario: the site's memory switch is off", () => {
        it("shows the note", async () => {
            const { el } = await renderView(agent("work"), false);
            expect(siteOffTag(el)!.textContent).toContain("Memory is turned off for all agents in AI Settings");
        });

        it("keeps the saved mode selected", async () => {
            const { el } = await renderView(agent("work"), false);
            expect(memorySelect(el)!.options.find((o) => o.selected)!.value).toBe("work");
        });
    });

    describe("Scenario: the site's memory switch is on", () => {
        it("shows no note", async () => {
            const { el } = await renderView(agent("work"), true);
            expect(siteOffTag(el)).toBeNull();
        });
    });
});

// MEM-20 (AC4): the Include Personal Context toggle in "Agent Behavior"
describe("Feature: the agent's Include Personal Context setting", () => {
    beforeEach(() => getSiteMemoryEnabled.mockReset());
    afterEach(() => {
        document.body.innerHTML = "";
    });

    describe("Scenario: a new agent", () => {
        it("shows the toggle switched on", async () => {
            const { el } = await renderView(agent("off"));
            expect(personalContextToggle(el)!.checked).toBe(true);
        });

        it("shows the toggle after the Memory dropdown", async () => {
            const { el } = await renderView(agent("off"));
            const layouts = [...el.shadowRoot!.querySelectorAll("umb-property-layout")];
            const memory = layouts.findIndex((l) => l.querySelector(`uui-select[label="Memory"]`));
            const toggle = layouts.findIndex((l) => l.querySelector("uui-toggle[label='Include Personal Context']"));
            expect(toggle).toBe(memory + 1);
        });
    });

    describe("Scenario: an admin switches it off", () => {
        it("puts includePersonalContext false in the agent's config", async () => {
            const { el, handleCommand } = await renderView(agent("off"));
            const toggle = personalContextToggle(el)!;
            toggle.checked = false;
            toggle.dispatchEvent(new Event("change"));
            const receiver = agent("off");
            handleCommand.mock.calls[0][0].execute(receiver);
            expect((receiver.config as UaiStandardAgentConfig).includePersonalContext).toBe(false);
        });
    });
});
