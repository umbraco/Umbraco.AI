// MEM-01 — Add-on settings on the AI Settings screen (AC5, AC6)
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from "vitest";
import { UmbControllerBase } from "@umbraco-cms/backoffice/class-api";
import { UmbElementControllerHost } from "../../../testing/element-controller-host.js";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbBooleanState, UmbObjectState } from "@umbraco-cms/backoffice/observable-api";
import { firstValueFrom } from "rxjs";
import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import "@umbraco-cms/backoffice/extension-registry";
import "@umbraco-cms/backoffice/extension-api";

// Stub at the real boundary: the shared enabled-capabilities repository.
vi.mock("../../../capability/repository/enabled-capabilities.repository.js", () => ({
    UaiEnabledCapabilitiesRepository: class {
        getEnabledCapabilities = vi.fn().mockResolvedValue({ data: ["Chat"] });
    },
}));

// Stub at the real boundary: the settings API.
const getSettings = vi.fn();
const updateSettings = vi.fn();
vi.mock("../../../api/sdk.gen.js", () => ({
    SettingsService: {
        getSettings: (...args: unknown[]) => getSettings(...args),
        updateSettings: (...args: unknown[]) => updateSettings(...args),
    },
}));

import { UAI_SETTINGS_WORKSPACE_CONTEXT } from "./settings-workspace.context-token.js";
import { UaiSettingsWorkspaceContext } from "./settings-workspace.context.js";
import "./settings-editor.element.js";
import type { UaiSettingsEditorElement } from "./settings-editor.element.js";

beforeAll(() => {
    if (!HTMLElement.prototype.attachInternals) {
        HTMLElement.prototype.attachInternals = function () {
            return { setValidity: vi.fn(), setFormValue: vi.fn(), form: null } as unknown as ElementInternals;
        };
    }
});

const PANEL_ALIAS = "Test.SettingsPanel";

/** A minimal add-on panel element; AC6 drives the workspace context directly. */
class TestSettingsPanelElement extends HTMLElement {
    connectedCallback() {
        this.textContent = "panel";
    }
}
if (!customElements.get("test-settings-panel")) customElements.define("test-settings-panel", TestSettingsPanelElement);

function registerPanel() {
    umbExtensionsRegistry.register({
        type: "uaiSettingsPanel",
        alias: PANEL_ALIAS,
        name: "Test panel",
        weight: 10,
        element: TestSettingsPanelElement as never,
        meta: { headline: "Test panel" },
    } as never);
}

async function renderEditor(contextFactory: (host: UmbControllerHost) => void) {
    const wrapper = document.createElement("div");
    document.body.appendChild(wrapper);
    const host = new UmbElementControllerHost(wrapper);
    host.hostConnected();
    contextFactory(host);
    const el = document.createElement("uai-settings-editor") as UaiSettingsEditorElement;
    wrapper.appendChild(el);
    await vi.waitFor(() => expect(el.shadowRoot!.querySelector("umb-extension-slot")).not.toBeNull());
    return el;
}

function boxHeadlines(el: HTMLElement): string[] {
    const own = Array.from(el.shadowRoot!.querySelectorAll("uui-box")).map((b) => b.getAttribute("headline")!);
    const slot = el.shadowRoot!.querySelector("umb-extension-slot");
    const slotted = Array.from(slot?.shadowRoot?.querySelectorAll("uui-box") ?? []).map(
        (b) => b.getAttribute("headline")!,
    );
    return [...own, ...slotted];
}

describe("Feature: add-on settings panels on the AI Settings screen", () => {
    afterEach(() => {
        document.body.innerHTML = "";
        umbExtensionsRegistry.unregister(PANEL_ALIAS);
    });

    describe("Scenario: an add-on registered a settings panel", () => {
        let el: UaiSettingsEditorElement;

        beforeEach(async () => {
            registerPanel();
            el = await renderEditor((host) => {
                class FakeContext extends UmbControllerBase {
                    IS_SETTINGS_WORKSPACE_CONTEXT = true;
                    model = new UmbObjectState({
                        disclosureNoticeMode: "Always",
                        personalContextEnabled: true,
                        additional: {},
                    }).asObservable();
                    loading = new UmbBooleanState(false).asObservable();
                    handleCommand = vi.fn();
                    constructor(h: UmbControllerHost) {
                        super(h);
                        this.provideContext(UAI_SETTINGS_WORKSPACE_CONTEXT, this as never);
                    }
                }
                new FakeContext(host);
            });
        });

        // AC5
        it("renders the panel's box after the Defaults, Transparency and Personal Context boxes", () => {
            return vi.waitFor(() =>
                expect(boxHeadlines(el)).toEqual([
                    "Defaults",
                    "Transparency",
                    "uaiSettings_personalContextLabel",
                    "Test panel",
                ]),
            );
        });
    });

    describe("Scenario: an admin switches personal context off", () => {
        it("sends personalContextEnabled false through the workspace context", async () => {
            const handleCommand = vi.fn();
            const el = await renderEditor((host) => {
                class FakeContext extends UmbControllerBase {
                    IS_SETTINGS_WORKSPACE_CONTEXT = true;
                    model = new UmbObjectState({
                        disclosureNoticeMode: "Always",
                        personalContextEnabled: true,
                        additional: {},
                    }).asObservable();
                    loading = new UmbBooleanState(false).asObservable();
                    handleCommand = handleCommand;
                    constructor(h: UmbControllerHost) {
                        super(h);
                        this.provideContext(UAI_SETTINGS_WORKSPACE_CONTEXT, this as never);
                    }
                }
                new FakeContext(host);
            });

            await vi.waitFor(() =>
                expect(
                    el.shadowRoot!.querySelector('uui-toggle[label="uaiSettings_personalContextLabel"]'),
                ).not.toBeNull(),
            );
            const toggle = el.shadowRoot!.querySelector(
                'uui-toggle[label="uaiSettings_personalContextLabel"]',
            ) as HTMLElement & {
                checked: boolean;
            };
            toggle.checked = false;
            toggle.dispatchEvent(new Event("change"));

            expect(handleCommand).toHaveBeenCalledTimes(1);
            const receiver = { personalContextEnabled: true };
            handleCommand.mock.calls[0][0].execute(receiver);
            expect(receiver.personalContextEnabled).toBe(false);
        });
    });

    describe("Scenario: an admin changed a value in an add-on panel and clicks Save", () => {
        beforeEach(async () => {
            getSettings.mockResolvedValue({
                data: {
                    defaultChatProfileId: "chat-1",
                    disclosureNoticeMode: "Always",
                    additional: { "Test.Flag": true },
                },
            });
            updateSettings.mockResolvedValue({
                data: {
                    disclosureNoticeMode: "Always",
                    personalContextEnabled: true,
                    additional: { "Test.Flag": false },
                },
            });

            const wrapper = document.createElement("div");
            document.body.appendChild(wrapper);
            const host = new UmbElementControllerHost(wrapper);
            host.hostConnected();
            const context = new UaiSettingsWorkspaceContext(host);
            await vi.waitFor(() => expect(getSettings).toHaveBeenCalled());
            await vi.waitFor(async () => expect(await firstValueFrom(context.loading)).toBe(false));
            // What an add-on panel does when the admin flips its switch.
            context.setAdditionalValue("Test.Flag", false);
            await context.submit();
        });

        // AC6
        it("sends the add-on value in the same save request as the built-in settings", () => {
            expect(updateSettings).toHaveBeenCalledTimes(1);
            expect(updateSettings.mock.calls[0][0].body).toMatchObject({
                defaultChatProfileId: "chat-1",
                additional: { "Test.Flag": false },
            });
        });
    });
});
