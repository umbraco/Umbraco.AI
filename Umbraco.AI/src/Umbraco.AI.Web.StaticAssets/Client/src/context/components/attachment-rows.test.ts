// The context picker and resource list let a consumer word each row and lock rows the user may not change.
import { beforeAll, describe, expect, it, vi } from "vitest";

vi.mock("../../api/sdk.gen.js", () => ({ ContextsService: { getAllContexts: () => Promise.resolve() } }));
vi.mock("@umbraco-cms/backoffice/resources", () => ({
    tryExecute: async () => ({
        data: {
            items: [
                { id: "mine", name: "Mine", alias: "mine-alias", resourceCount: 0 },
                { id: "theirs", name: "Theirs", alias: "theirs-alias", resourceCount: 0 },
            ],
        },
    }),
}));
vi.mock("../../context-resource-type/repository/item/context-resource-type-item.repository.js", () => ({
    UaiContextResourceTypeItemRepository: class {
        requestItems = async () => ({ data: [] });
    },
}));

import "./context-picker/context-picker.element.js";
import "./resource-list/resource-list.element.js";
import type { UaiContextPickerElement } from "./context-picker/context-picker.element.js";
import type { UaiResourceListElement } from "./resource-list/resource-list.element.js";

beforeAll(() => {
    HTMLElement.prototype.attachInternals ??= () =>
        ({ setValidity: () => {}, setFormValue: () => {} }) as unknown as ElementInternals;
});

const rows = (element: HTMLElement) => Array.from(element.shadowRoot!.querySelectorAll("uui-ref-node"));
const removable = (element: HTMLElement) => rows(element).map((row) => !!row.querySelector("[label=Remove]"));
const details = (element: HTMLElement) => rows(element).map((row) => row.getAttribute("detail"));
const rendered = (element: HTMLElement) => vi.waitFor(() => expect(rows(element)).toHaveLength(2));

async function picker(setup: Partial<UaiContextPickerElement> = {}) {
    const element = document.createElement("uai-context-picker") as UaiContextPickerElement;
    Object.assign(element, { multiple: true, ...setup });
    element.value = ["mine", "theirs"];
    document.body.appendChild(element);
    await rendered(element);
    return element;
}

async function list(setup: Partial<UaiResourceListElement> = {}) {
    const element = document.createElement("uai-resource-list") as UaiResourceListElement;
    const item = (id: string) => ({
        id,
        resourceTypeId: "text",
        name: id,
        description: `${id}-description`,
        sortOrder: 0,
        settings: {},
        injectionMode: "Always" as const,
    });
    Object.assign(element, { compact: true, items: [item("mine"), item("theirs")], ...setup });
    document.body.appendChild(element);
    await rendered(element);
    return element;
}

describe("Feature: context picker rows", () => {
    it("shows the alias and offers every row for removal by default", async () => {
        const element = await picker();

        expect([details(element), removable(element)]).toEqual([
            ["mine-alias", "theirs-alias"],
            [true, true],
        ]);
    });

    it("shows the consumer's line, keeping the alias where there is none", async () => {
        const element = await picker({ itemDetail: (id) => (id === "mine" ? "Added by you" : undefined) });

        expect(details(element)).toEqual(["Added by you", "theirs-alias"]);
    });

    it("offers no removal for a row the consumer locks", async () => {
        const element = await picker({ canRemove: (id) => id === "mine" });

        expect(removable(element)).toEqual([true, false]);
    });
});

describe("Feature: resource list rows", () => {
    it("shows the consumer's line, keeping the description where there is none", async () => {
        const element = await list({ itemDetail: (r) => (r.id === "mine" ? "Added by you" : undefined) });

        expect(details(element)).toEqual(["Added by you", "theirs-description"]);
    });

    it("offers no removal or editing for a resource the consumer locks", async () => {
        const element = await list({ canChange: (r) => r.id === "mine" });

        expect([removable(element), rows(element).map((row) => row.hasAttribute("readonly"))]).toEqual([
            [true, false],
            [false, true],
        ]);
    });
});
