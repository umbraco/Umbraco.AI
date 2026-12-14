import { afterEach, beforeAll, describe, expect, it } from "vitest";
import "./tags-input.element.js";
import type { UaiTagsInputElement } from "./tags-input.element.js";

const suggestions = ["altText", "buttonText", "text"];

async function settle(el: HTMLElement & { updateComplete: Promise<unknown> }) {
    await el.updateComplete;
    await new Promise((r) => setTimeout(r));
    await el.updateComplete;
}

async function render() {
    const el = document.createElement("uai-tags-input") as UaiTagsInputElement;
    el.strict = true;
    el.lookup = async (query: string) =>
        suggestions.filter((s) => s.toLowerCase().includes(query.toLowerCase())).map((s) => ({ id: s, text: s }));
    document.body.appendChild(el);
    await settle(el);
    return el;
}

async function type(el: UaiTagsInputElement, value: string) {
    const input = el.shadowRoot!.querySelector("#tag-input") as HTMLElement & { value: string };
    input.value = value;
    input.dispatchEvent(new Event("input", { bubbles: true, composed: true }));
    await settle(el);
    return input;
}

describe("Feature: strict tags input keeps what the user typed (#873)", () => {
    beforeAll(() => {
        if (!HTMLElement.prototype.attachInternals) {
            HTMLElement.prototype.attachInternals = function () {
                return { setValidity: () => {}, form: null } as unknown as ElementInternals;
            };
        }
    });
    afterEach(() => {
        document.body.innerHTML = "";
    });

    it("adds an exact match when the user clicks away with the list open", async () => {
        const el = await render();
        await type(el, "TEXT");

        document.body.click();
        await settle(el);

        expect(el.items).toEqual(["text"]);
    });

    it("keeps text that matches no suggestion in the input as an error, not as a tag", async () => {
        const el = await render();
        const input = await type(el, "tex");

        document.body.click();
        await settle(el);

        expect(el.items).toEqual([]);
        expect(input.value).toBe("tex");
    });
});
