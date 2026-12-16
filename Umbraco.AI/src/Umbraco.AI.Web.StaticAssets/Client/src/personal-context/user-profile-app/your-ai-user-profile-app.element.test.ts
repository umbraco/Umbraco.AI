// MEM-18 — Keep my own contexts and resources (AC2, AC7, AC8, AC11-AC14, AC17)
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from "vitest";
import { UmbControllerBase } from "@umbraco-cms/backoffice/class-api";
import { UmbElementControllerHost } from "../../testing/element-controller-host.js";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import "@umbraco-cms/backoffice/extension-registry";
import "@umbraco-cms/backoffice/extension-api";
import en from "../../lang/en.js";

// Real entry point: the "Your AI" user profile app element, rendered with a fake personal context
// repository (the API client behind it) and the real uai-context-picker and uai-resource-list.
// AC8 and AC13 register (or don't) a `uaiUserProfileProperty` manifest in umbExtensionsRegistry,
// standing in for the Agent package's memory switch.

// Stub at the real boundary: the personal context repository (the API client behind it).
const getPersonalContext = vi.fn();
const savePersonalContext = vi.fn();
vi.mock("../repository/personal-context.repository.js", () => ({
    personalContextRepository: {
        get: (...args: unknown[]) => getPersonalContext(...args),
        save: (...args: unknown[]) => savePersonalContext(...args),
    },
}));

// Stub at the real boundary: the API the picker and the resource list read from.
vi.mock("../../api/sdk.gen.js", () => ({
    ContextsService: { getAllContexts: vi.fn().mockResolvedValue({ data: { items: [] } }) },
}));
vi.mock("../../context-resource-type/repository/item/context-resource-type-item.repository.js", () => ({
    UaiContextResourceTypeItemRepository: class {
        requestItems = vi.fn().mockResolvedValue({ data: [] });
    },
}));

import "../../context/components/context-picker/context-picker.element.js";
import "../../context/components/resource-list/resource-list.element.js";
import "./your-ai-user-profile-app.element.js";
import type { UaiYourAiUserProfileAppElement } from "./your-ai-user-profile-app.element.js";
import type { UaiContextPickerElement } from "../../context/components/context-picker/context-picker.element.js";
import type { UaiResourceListElement } from "../../context/components/resource-list/resource-list.element.js";
import type { UaiContextResourceModel } from "../../context/types.js";

beforeAll(() => {
    if (!HTMLElement.prototype.attachInternals) {
        HTMLElement.prototype.attachInternals = function () {
            return { setValidity: vi.fn(), setFormValue: vi.fn(), form: null } as unknown as ElementInternals;
        };
    }
});

const PROPERTY_ALIAS = "Test.UserProfileProperty";
const MEMORY_LABEL = "Let agents remember things about me";

class TestPropertyElement extends HTMLElement {}
if (!customElements.get("test-user-profile-property")) {
    customElements.define("test-user-profile-property", TestPropertyElement);
}

function registerProperty() {
    umbExtensionsRegistry.register({
        type: "uaiUserProfileProperty",
        alias: PROPERTY_ALIAS,
        name: "Test property",
        weight: 10,
        element: TestPropertyElement as never,
        meta: { label: MEMORY_LABEL },
    } as never);
}

function resource(name: string, injectionMode: "Always" | "OnDemand" = "Always"): UaiContextResourceModel {
    return {
        id: crypto.randomUUID(),
        resourceTypeId: "text",
        name,
        description: null,
        sortOrder: 0,
        settings: null,
        injectionMode,
    };
}

const peek = vi.fn();

async function renderApp(saved: {
    contextIds?: string[];
    resources?: UaiContextResourceModel[];
    personalContextEnabled?: boolean;
}) {
    getPersonalContext.mockResolvedValue({
        contextIds: [],
        resources: [],
        personalContextEnabled: true,
        ...saved,
    });
    const wrapper = document.createElement("div");
    document.body.appendChild(wrapper);
    const host = new UmbElementControllerHost(wrapper);
    host.hostConnected();
    class FakeNotifications extends UmbControllerBase {
        peek = peek;
        constructor(h: UmbElementControllerHost) {
            super(h);
            this.provideContext(UMB_NOTIFICATION_CONTEXT, this as never);
        }
    }
    new FakeNotifications(host);
    const el = document.createElement("uai-your-ai-user-profile-app") as UaiYourAiUserProfileAppElement;
    wrapper.appendChild(el);
    await vi.waitFor(() => expect(el.shadowRoot!.querySelector("uui-box")).not.toBeNull());
    return el;
}

/** localize.term renders the raw key under happy-dom, so keys are mapped back through en.ts. */
function text(key: string): string {
    const [section, name] = key.split("_");
    const value = (en as unknown as Record<string, Record<string, unknown>>)[section]?.[name];
    return typeof value === "string" ? value : key;
}

function propertyLabels(el: HTMLElement): string[] {
    const layouts = [
        ...Array.from(el.shadowRoot!.querySelectorAll("umb-property-layout")),
        ...Array.from(
            el.shadowRoot!.querySelector("umb-extension-slot")?.shadowRoot?.querySelectorAll("umb-property-layout") ??
                [],
        ),
    ];
    return layouts.map((l) => text(l.getAttribute("label")!));
}

function picker(el: HTMLElement) {
    return el.shadowRoot!.querySelector("uai-context-picker") as UaiContextPickerElement | null;
}

function list(el: HTMLElement) {
    return el.shadowRoot!.querySelector("uai-resource-list") as UaiResourceListElement | null;
}

function rowItems(el: HTMLElement, row: "Contexts" | "Resources") {
    const host = row === "Contexts" ? picker(el) : list(el);
    return Array.from(host?.shadowRoot?.querySelectorAll("uui-ref-node") ?? []).map((node) => ({
        name: node.getAttribute("name")!,
        tag: node.querySelector("uui-tag")?.textContent?.trim() ?? "",
    }));
}

function resourceRow(el: HTMLElement, name: string) {
    return rowItems(el, "Resources").find((r) => r.name === name)!;
}

/** Simulates the user adding or removing resources, as the resource list does after its modals. */
async function setResources(el: HTMLElement, items: UaiContextResourceModel[]) {
    const resources = list(el)!;
    resources.items = items;
    resources.dispatchEvent(new UmbChangeEvent());
    await resources.updateComplete;
}

async function setContexts(el: HTMLElement, ids: string[]) {
    const contexts = picker(el)!;
    contexts.value = ids;
    contexts.dispatchEvent(new UmbChangeEvent());
    await contexts.updateComplete;
}

describe("Feature: keep my own contexts and resources", () => {
    beforeEach(() => {
        getPersonalContext.mockReset();
        savePersonalContext.mockReset().mockResolvedValue(undefined);
        peek.mockReset();
    });

    afterEach(() => {
        document.body.innerHTML = "";
        umbExtensionsRegistry.unregister(PROPERTY_ALIAS);
    });

    describe("Scenario: a user adds an Always Text resource", () => {
        let el: UaiYourAiUserProfileAppElement;

        beforeEach(async () => {
            el = await renderApp({});
            await setResources(el, [resource("How I write product pages", "Always")]);
            await list(el)!.updateComplete;
        });

        // AC2
        it("shows it under Resources tagged Always", async () => {
            await vi.waitFor(() => expect(resourceRow(el, "How I write product pages").tag).toBe("Always"));
        });
    });

    describe("Scenario: a user who never saved a personal context", () => {
        let el: UaiYourAiUserProfileAppElement;

        beforeEach(async () => {
            el = await renderApp({ contextIds: [], resources: [] });
        });

        // AC7
        it("shows only the Add buttons in the Contexts and Resources rows", () => {
            expect(rowItems(el, "Contexts").length + rowItems(el, "Resources").length).toBe(0);
        });
    });

    describe("Scenario: the Agent package adds the memory switch", () => {
        let el: UaiYourAiUserProfileAppElement;

        beforeEach(async () => {
            registerProperty();
            el = await renderApp({});
            await vi.waitFor(() => expect(propertyLabels(el).length).toBe(3));
        });

        // AC8
        it("shows it as the last row of the Your AI box", () => {
            const labels = propertyLabels(el);
            expect(labels[labels.length - 1]).toBe("Let agents remember things about me");
        });
    });

    describe("Scenario: no uaiUserProfileProperty is registered (no Agent package)", () => {
        let el: UaiYourAiUserProfileAppElement;

        beforeEach(async () => {
            el = await renderApp({});
        });

        // AC13
        it("shows Contexts and Resources and no other rows", () => {
            expect(propertyLabels(el)).toEqual(["Contexts", "Resources"]);
        });
    });

    describe("Scenario: the site's Personal Context switch is off", () => {
        let el: UaiYourAiUserProfileAppElement;

        beforeEach(async () => {
            el = await renderApp({ personalContextEnabled: false });
        });

        // AC14
        it("hides the Contexts and Resources rows behind the admin note", () => {
            const note = el.shadowRoot!.querySelector("#disabled-note")?.textContent?.trim();
            expect(`${text(note ?? "")}|${propertyLabels(el).length}`).toBe(
                "Your admin has turned off personal context|0",
            );
        });
    });

    describe("Scenario: a user adds two contexts within a second", () => {
        let el: UaiYourAiUserProfileAppElement;
        let releaseFirst: () => void;

        beforeEach(async () => {
            savePersonalContext.mockImplementationOnce(() => new Promise<void>((resolve) => (releaseFirst = resolve)));
            el = await renderApp({});
            await setContexts(el, ["context-1"]);
            await setContexts(el, ["context-1", "context-2"]);
        });

        // AC17
        it("sends the second save only after the first returns", async () => {
            const saveCallsStartedBeforeFirstResolved = savePersonalContext.mock.calls.length;
            releaseFirst();
            expect(saveCallsStartedBeforeFirstResolved).toBe(1);
            await vi.waitFor(() => expect(savePersonalContext).toHaveBeenCalledTimes(2));
        });
    });

    describe("Sad path: the server fails the save", () => {
        let el: UaiYourAiUserProfileAppElement;

        beforeEach(async () => {
            savePersonalContext.mockRejectedValue(new Error("boom"));
            el = await renderApp({ resources: [resource("How I write product pages")] });
            await vi.waitFor(() => expect(rowItems(el, "Resources").length).toBe(1));
            await setResources(el, [...list(el)!.items, resource("Webshop launch notes 2026")]);
            await vi.waitFor(() => expect(peek).toHaveBeenCalled());
        });

        // AC11
        it("shows an error toast", () => {
            expect(peek.mock.calls).toContainEqual(["danger", expect.anything()]);
        });

        // AC12
        it("puts the Resources list back as it was", async () => {
            await vi.waitFor(() =>
                expect(rowItems(el, "Resources").map((r) => r.name)).toEqual(["How I write product pages"]),
            );
        });
    });
    describe("Sad path: a failed remove, then a successful add", () => {
        let el: UaiYourAiUserProfileAppElement;
        const added = resource("Webshop launch notes 2026");

        beforeEach(async () => {
            savePersonalContext.mockRejectedValueOnce(new Error("boom"));
            el = await renderApp({ contextIds: ["context-1", "context-2"] });
            await setContexts(el, ["context-1"]);
            await vi.waitFor(() => expect(peek).toHaveBeenCalled());
            await vi.waitFor(() => expect(picker(el)!.value).toEqual(["context-1", "context-2"]));
            await setResources(el, [added]);
            await vi.waitFor(() => expect(savePersonalContext).toHaveBeenCalledTimes(2));
        });

        it("saves the last server-accepted contexts plus the add", () => {
            expect(savePersonalContext.mock.calls[1][0]).toEqual({
                contextIds: ["context-1", "context-2"],
                resources: [added],
            });
        });
    });
});
