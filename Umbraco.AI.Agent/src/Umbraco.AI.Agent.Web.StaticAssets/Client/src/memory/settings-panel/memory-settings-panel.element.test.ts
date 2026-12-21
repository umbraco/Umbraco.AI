// MEM-02 (AC1, AC2, AC7): the Agent Memory box on the AI Settings screen
import { afterEach, beforeAll, describe, expect, it, vi } from "vitest";
import { UmbControllerBase } from "@umbraco-cms/backoffice/class-api";
import { UmbElementControllerHost } from "../../testing/element-controller-host.js";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbObjectState } from "@umbraco-cms/backoffice/observable-api";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import { umbLocalizationRegistry } from "@umbraco-cms/backoffice/localization";
import { UAI_SETTINGS_WORKSPACE_CONTEXT } from "@umbraco-ai/core";
import { manifests as localizations } from "../../lang/manifests.js";
import "./memory-settings-panel.element.js";
import type { UaiMemorySettingsPanelElement } from "./memory-settings-panel.element.js";

beforeAll(async () => {
    if (!HTMLElement.prototype.attachInternals) {
        HTMLElement.prototype.attachInternals = function () {
            return { setValidity: vi.fn(), setFormValue: vi.fn(), form: null } as unknown as ElementInternals;
        };
    }
    umbExtensionsRegistry.registerMany(localizations);
    await umbLocalizationRegistry.loadLanguage("en");
});

afterEach(() => {
    document.body.innerHTML = "";
});

type Select = HTMLElement & {
    options: { value: string; name: string; selected?: boolean }[];
    value: string;
    disabled: boolean;
};
type Toggle = HTMLElement & { checked: boolean };

async function renderPanel(additional: Record<string, unknown>) {
    const setAdditionalValue = vi.fn();
    const wrapper = document.createElement("div");
    document.body.appendChild(wrapper);
    const host = new UmbElementControllerHost(wrapper);
    host.hostConnected();
    class FakeSettingsContext extends UmbControllerBase {
        IS_SETTINGS_WORKSPACE_CONTEXT = true;
        model = new UmbObjectState({ additional }).asObservable();
        getAdditionalValue = (key: string) => additional[key];
        setAdditionalValue = setAdditionalValue;
        constructor(providerHost: UmbControllerHost) {
            super(providerHost);
            this.provideContext(UAI_SETTINGS_WORKSPACE_CONTEXT, this as never);
        }
    }
    new FakeSettingsContext(host);
    const el = document.createElement("uai-memory-settings-panel") as UaiMemorySettingsPanelElement;
    wrapper.appendChild(el);
    await vi.waitFor(() => expect(select(el)).not.toBeNull());
    // The context arrives after the first render; wait until its saved values show.
    if (additional["Agent.Memory.Enabled"] === false) await vi.waitFor(() => expect(select(el)!.disabled).toBe(true));
    if (additional["Agent.Memory.PersonalMemory"]) {
        await vi.waitFor(() => expect(select(el)!.options.find((o) => o.selected)!.value).not.toBe("Allowed"));
    }
    await el.updateComplete;
    return { el, setAdditionalValue };
}

const select = (el: HTMLElement) =>
    el.shadowRoot!.querySelector(`uui-select[label="Personal Memory"]`) as Select | null;
const toggle = (el: HTMLElement) => el.shadowRoot!.querySelector(`uui-toggle[label="Agent Memory"]`) as Toggle;

describe("Feature: the Agent Memory settings box", () => {
    describe("Scenario: nothing saved yet", () => {
        it("AC1: shows the Agent Memory toggle on", async () => {
            const { el } = await renderPanel({});
            expect(toggle(el).checked).toBe(true);
        });

        it("AC2: shows Personal Memory as Allowed", async () => {
            const { el } = await renderPanel({});
            expect(select(el)!.options.find((o) => o.selected)!.value).toBe("Allowed");
        });

        it("offers Allowed, Opt-in and Not allowed with localized names", async () => {
            const { el } = await renderPanel({});
            expect(select(el)!.options.map((o) => o.name)).toEqual([
                "Allowed - On for everyone; each user can turn it off",
                "Opt-in - Off until each user turns it on",
                "Not allowed - Agents never remember things about people",
            ]);
        });

        it("keeps the dropdown enabled", async () => {
            const { el } = await renderPanel({});
            expect(select(el)!.disabled).toBe(false);
        });
    });

    describe("Scenario: memory is saved off", () => {
        it("AC7: disables the Personal Memory dropdown", async () => {
            const { el } = await renderPanel({ "Agent.Memory.Enabled": false });
            expect(select(el)!.disabled).toBe(true);
        });
    });

    describe("Scenario: a saved policy", () => {
        it("selects Opt-in", async () => {
            const { el } = await renderPanel({ "Agent.Memory.PersonalMemory": "OptIn" });
            expect(select(el)!.options.find((o) => o.selected)!.value).toBe("OptIn");
        });

        it("reads a camelCased name from the server", async () => {
            const { el } = await renderPanel({ "Agent.Memory.PersonalMemory": "notAllowed" });
            expect(select(el)!.options.find((o) => o.selected)!.value).toBe("NotAllowed");
        });
    });

    describe("Scenario: the admin changes a value", () => {
        it("writes the toggle through setAdditionalValue", async () => {
            const { el, setAdditionalValue } = await renderPanel({});
            toggle(el).checked = false;
            toggle(el).dispatchEvent(new UmbChangeEvent());
            expect(setAdditionalValue).toHaveBeenCalledWith("Agent.Memory.Enabled", false);
        });

        it("writes the policy through setAdditionalValue", async () => {
            const { el, setAdditionalValue } = await renderPanel({});
            select(el)!.value = "NotAllowed";
            select(el)!.dispatchEvent(new UmbChangeEvent());
            expect(setAdditionalValue).toHaveBeenCalledWith("Agent.Memory.PersonalMemory", "NotAllowed");
        });
    });
});
