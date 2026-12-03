import { afterEach, beforeAll, describe, expect, it, vi } from "vitest";

// Stub at the real boundary: the tool repository the picker loads tools through.
const getTools = vi.fn();
vi.mock("../../repository/tool.repository.js", () => ({
    UaiToolRepository: class {
        getTools = getTools;
    },
}));

import "./tool-picker.element.js";
import type { UaiToolPickerElement } from "./tool-picker.element.js";

// happy-dom doesn't implement ElementInternals.
beforeAll(() => {
    if (!HTMLElement.prototype.attachInternals) {
        HTMLElement.prototype.attachInternals = function () {
            return { setValidity: vi.fn(), form: null } as unknown as ElementInternals;
        };
    }
});

const tool = (id: string) => ({
    id,
    name: id,
    description: `${id} description`,
    scopeId: "search",
    isDestructive: false,
});

/** Renders the picker and waits until the tools have loaded and the expected rows show. */
async function renderPicker(value: string[], lockedValues: string[], expectedRows: number) {
    getTools.mockResolvedValue({ data: [tool("search-content"), tool("get-content"), tool("web-fetch")] });
    const el = document.createElement("uai-tool-picker") as UaiToolPickerElement;
    el.lockedValues = lockedValues;
    el.value = value;
    document.body.appendChild(el);
    await vi.waitFor(() => expect(nodes(el)).toHaveLength(expectedRows));
    return el;
}

const nodes = (el: HTMLElement) => [...el.shadowRoot!.querySelectorAll("uui-ref-node")];
const isLocked = (node: Element) => !!node.querySelector('uui-icon[name="icon-lock"]');
const removeButton = (node: Element) => node.querySelector('uui-icon[name="icon-trash"]')?.closest("uui-button");

describe("Feature: locked tools in the tool picker", () => {
    afterEach(() => {
        document.body.innerHTML = "";
    });

    it("shows locked tools first, with a lock and no remove button", async () => {
        const el = await renderPicker(["web-fetch"], ["search-content"], 2);

        const items = nodes(el);
        expect(items.map((n) => n.getAttribute("name"))).toEqual(["search-content", "web-fetch"]);
        expect(isLocked(items[0])).toBe(true);
        expect(removeButton(items[0])).toBeFalsy();
        expect(isLocked(items[1])).toBe(false);
        expect(removeButton(items[1])).toBeTruthy();
    });

    it("keeps locked tools out of the value", async () => {
        const el = await renderPicker(["web-fetch"], ["search-content"], 2);
        expect(el.value).toEqual(["web-fetch"]);
    });

    it("shows a tool that's both selected and locked once, as locked", async () => {
        const el = await renderPicker(["search-content"], ["search-content"], 1);

        const items = nodes(el);
        expect(items).toHaveLength(1);
        expect(isLocked(items[0])).toBe(true);
    });

    it("shows locked tools when nothing is selected", async () => {
        const el = await renderPicker([], ["get-content"], 1);

        expect(nodes(el).map((n) => n.getAttribute("name"))).toEqual(["get-content"]);
        expect(el.value).toBeUndefined();
    });

    it("removing a selected tool leaves the locked ones", async () => {
        const el = await renderPicker(["web-fetch"], ["search-content"], 2);
        const changed = vi.fn();
        el.addEventListener("change", changed);

        (removeButton(nodes(el)[1]) as HTMLElement).click();
        await vi.waitFor(() => expect(nodes(el)).toHaveLength(1));

        expect(changed).toHaveBeenCalled();
        expect(el.value).toBeUndefined();
        expect(nodes(el).map((n) => n.getAttribute("name"))).toEqual(["search-content"]);
    });

    it("doesn't reload when given a new array with the same locked ids", async () => {
        const el = await renderPicker(["web-fetch"], ["search-content"], 2);
        getTools.mockClear();

        el.lockedValues = ["SEARCH-CONTENT"];
        await el.updateComplete;

        expect(getTools).not.toHaveBeenCalled();
        expect(nodes(el)).toHaveLength(2);
    });

    it("reloads when the locked ids change", async () => {
        const el = await renderPicker(["web-fetch"], ["search-content"], 2);

        el.lockedValues = ["search-content", "get-content"];
        await vi.waitFor(() => expect(nodes(el)).toHaveLength(3));
    });
});
