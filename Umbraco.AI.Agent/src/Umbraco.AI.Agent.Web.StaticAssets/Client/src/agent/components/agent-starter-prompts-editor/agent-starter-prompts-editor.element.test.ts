import { afterEach, beforeAll, describe, expect, it, vi } from "vitest";

// happy-dom doesn't implement ElementInternals, which the CMS's repeatable-text input needs, or
// SVGAElement, which the CMS router's window click listener checks for.
beforeAll(() => {
    (globalThis as { SVGAElement?: unknown }).SVGAElement ??= class {};
    if (!HTMLElement.prototype.attachInternals) {
        HTMLElement.prototype.attachInternals = function () {
            return { setValidity: vi.fn(), form: null } as unknown as ElementInternals;
        };
    }
});
import "./agent-starter-prompts-editor.element.js";
import type { UaiAgentStarterPromptsEditorElement } from "./agent-starter-prompts-editor.element.js";
import type { UaiStarterPrompt } from "../../types.js";

async function render(prompts: UaiStarterPrompt[], templatePrompts?: UaiStarterPrompt[]) {
    const el = document.createElement("uai-agent-starter-prompts-editor") as UaiAgentStarterPromptsEditorElement;
    el.prompts = prompts;
    el.templatePrompts = templatePrompts;
    document.body.appendChild(el);
    await el.updateComplete;
    const changes: UaiStarterPrompt[][] = [];
    el.addEventListener("change", (e) => changes.push((e as CustomEvent<UaiStarterPrompt[]>).detail));
    return { el, changes };
}

const button = (el: HTMLElement, label: string) =>
    el.shadowRoot!.querySelector(`uui-button[label="${label}"]`) as HTMLElement | null;
const editor = (el: HTMLElement) => el.shadowRoot!.querySelector("umb-input-multiple-text-string");
const templateList = (el: HTMLElement) =>
    [...el.shadowRoot!.querySelectorAll("#template-prompts li")].map((li) => li.textContent!.trim());

describe("Feature: a linked agent's starter prompts", () => {
    afterEach(() => {
        document.body.innerHTML = "";
        vi.restoreAllMocks();
    });

    const template = [{ prompt: "Review this page" }, { prompt: "Suggest a title" }];

    it("shows the template's prompts read-only while the agent has none", async () => {
        const { el } = await render([], template);

        expect(templateList(el)).toEqual(["Review this page", "Suggest a title"]);
        expect(editor(el)).toBeNull();
        expect(button(el, "Customise")).not.toBeNull();
    });

    it("Customise copies the template's prompts in for editing", async () => {
        const { el, changes } = await render([], template);

        button(el, "Customise")!.dispatchEvent(new Event("click"));

        expect(changes).toEqual([template]);
    });

    it("shows the agent's own prompts in the editor, with a way back to the template's", async () => {
        const { el, changes } = await render([{ prompt: "Mine" }], template);

        expect(editor(el)).not.toBeNull();
        expect(templateList(el)).toEqual([]);

        button(el, "Use template prompts")!.dispatchEvent(new Event("click"));
        expect(changes).toEqual([[]]);
    });

    it("is a plain editor for an agent without a template", async () => {
        const { el } = await render([{ prompt: "Mine" }]);

        expect(editor(el)).not.toBeNull();
        expect(button(el, "Customise")).toBeNull();
        expect(button(el, "Use template prompts")).toBeNull();
    });
});
