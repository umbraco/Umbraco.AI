// MEM-20 (AC5, AC8): the Include Personal Context toggle on the prompt editor's Settings view
import { afterEach, beforeAll, describe, expect, it, vi } from "vitest";
import { UmbControllerBase } from "@umbraco-cms/backoffice/class-api";
import { UmbElementControllerHost } from "../../../../testing/element-controller-host.js";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbObjectState } from "@umbraco-cms/backoffice/observable-api";

// The view's markdown editor starts Monaco, which needs a canvas happy-dom doesn't have.
vi.mock("@umbraco-cms/backoffice/markdown-editor", () => ({}));

import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import { umbLocalizationRegistry } from "@umbraco-cms/backoffice/localization";
import { manifests as localizations } from "../../../../lang/manifests.js";
import { UAI_PROMPT_WORKSPACE_CONTEXT } from "../prompt-workspace.context-token.js";
import type { UaiPromptDetailModel } from "../../../types.js";
import { UaiPromptDetailServerDataSource } from "../../../repository/detail/prompt-detail.server.data-source.js";
import "./prompt-details-workspace-view.element.js";
import type { UaiPromptDetailsWorkspaceViewElement } from "./prompt-details-workspace-view.element.js";

beforeAll(async () => {
    if (!HTMLElement.prototype.attachInternals) {
        HTMLElement.prototype.attachInternals = function () {
            return { setValidity: vi.fn(), setFormValue: vi.fn(), form: null } as unknown as ElementInternals;
        };
    }
    umbExtensionsRegistry.registerMany(localizations);
    await umbLocalizationRegistry.loadLanguage("en");
});

async function newPrompt(): Promise<UaiPromptDetailModel> {
    const { data } = await new UaiPromptDetailServerDataSource({} as never).createScaffold();
    return data!;
}

async function renderView(model: UaiPromptDetailModel) {
    const handleCommand = vi.fn();
    const wrapper = document.createElement("div");
    document.body.appendChild(wrapper);
    const host = new UmbElementControllerHost(wrapper);
    host.hostConnected();
    class FakePromptWorkspaceContext extends UmbControllerBase {
        IS_PROMPT_WORKSPACE_CONTEXT = true;
        model = new UmbObjectState<UaiPromptDetailModel | undefined>(model).asObservable();
        handleCommand = handleCommand;
        constructor(providerHost: UmbControllerHost) {
            super(providerHost);
            this.provideContext(UAI_PROMPT_WORKSPACE_CONTEXT, this as never);
        }
    }
    new FakePromptWorkspaceContext(host);
    const el = document.createElement("uai-prompt-details-workspace-view") as UaiPromptDetailsWorkspaceViewElement;
    wrapper.appendChild(el);
    // Wait for the toggle by its translated label: the first render can still show the raw key.
    await vi.waitFor(() =>
        expect(el.shadowRoot!.querySelector(`uui-toggle[label="Include Personal Context"]`)).not.toBeNull(),
    );
    // CMS 17 resolves the localized label a tick later than CMS 18, so wait for the labelled toggle.
    await vi.waitFor(() => expect(personalToggle(el)).not.toBeNull());
    await el.updateComplete;
    return { el, handleCommand };
}

type Toggle = HTMLElement & { checked: boolean };
const layouts = (el: HTMLElement) => [...el.shadowRoot!.querySelectorAll("umb-property-layout")];
const personalToggle = (el: HTMLElement) =>
    el.shadowRoot!.querySelector(`uui-toggle[label="Include Personal Context"]`) as Toggle | null;

describe("Feature: the prompt's Include Personal Context setting", () => {
    afterEach(() => {
        document.body.innerHTML = "";
    });

    describe("Scenario: a new prompt", () => {
        it("shows the toggle switched off", async () => {
            const { el } = await renderView(await newPrompt());
            expect(personalToggle(el)!.checked).toBe(false);
        });

        it("shows the toggle after Include Entity Context", async () => {
            const { el } = await renderView(await newPrompt());
            const all = layouts(el);
            const entity = all.findIndex((l) => l.getAttribute("label") === "Include Entity Context");
            const personal = all.findIndex((l) => l.getAttribute("label") === "Include Personal Context");
            expect(entity).toBeGreaterThan(-1);
            expect(personal).toBe(entity + 1);
        });
    });

    describe("Scenario: an admin switches it on", () => {
        it("puts includePersonalContext true in the prompt", async () => {
            const { el, handleCommand } = await renderView(await newPrompt());
            const toggle = personalToggle(el)!;
            toggle.checked = true;
            toggle.dispatchEvent(new Event("change"));
            const receiver = await newPrompt();
            handleCommand.mock.calls[0][0].execute(receiver);
            expect(receiver.includePersonalContext).toBe(true);
        });
    });
});
