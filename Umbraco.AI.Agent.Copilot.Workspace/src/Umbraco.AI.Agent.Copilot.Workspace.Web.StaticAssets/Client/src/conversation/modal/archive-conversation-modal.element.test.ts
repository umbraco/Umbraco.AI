import { afterEach, beforeAll, describe, expect, it, vi } from "vitest";
import "./archive-conversation-modal.element.js";

beforeAll(() => {
    HTMLElement.prototype.attachInternals ??= function () {
        return { setValidity: vi.fn(), setFormValue: vi.fn(), form: null } as unknown as ElementInternals;
    };
});
afterEach(() => {
    document.body.innerHTML = "";
});

const mount = async () => {
    const element = document.createElement("uai-copilot-workspace-archive-conversation-modal");
    const submit = vi.fn();
    const setValue = vi.fn();
    element.modalContext = { setValue, submit, reject: vi.fn() } as never;
    document.body.appendChild(element);
    await element.updateComplete;
    return { root: element.shadowRoot!, submit, setValue };
};
const archive = (root: ShadowRoot) => root.querySelector("#archive")!.dispatchEvent(new MouseEvent("click"));
const choose = (root: ShadowRoot, value: string) => {
    const group = root.querySelector("uui-radio-group")!;
    Object.defineProperty(group, "value", { value, configurable: true });
    group.dispatchEvent(new Event("change"));
};

describe("Feature: who a chat is archived for", () => {
    it("has Just me selected", async () => {
        const { root } = await mount();

        expect(root.querySelector("uui-radio-group")!.getAttribute("value")).toBe("me");
    });

    it.each([
        [false, undefined],
        [true, "everyone"],
        [false, "me"],
    ])("submits for everyone %s after choosing %s", async (forEveryone, choice) => {
        const { root, submit, setValue } = await mount();
        if (choice) choose(root, choice);

        archive(root);

        expect([submit.mock.calls.length, setValue.mock.calls.at(-1)]).toEqual([1, [{ forEveryone }]]);
    });
});
