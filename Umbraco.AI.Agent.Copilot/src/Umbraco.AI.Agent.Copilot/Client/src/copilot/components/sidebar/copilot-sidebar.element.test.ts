import { afterEach, describe, expect, it } from "vitest";
import "./copilot-sidebar.element.js";
import type { UaiCopilotSidebarElement } from "./copilot-sidebar.element.js";

afterEach(() => {
    document.body.replaceChildren();
});

describe("uai-copilot-sidebar", () => {
    it("cancels Escape while open, so an enclosing modal dialog does not close as well", async () => {
        const sidebar = document.createElement("uai-copilot-sidebar") as UaiCopilotSidebarElement;
        document.body.appendChild(sidebar);
        (sidebar as unknown as { _isOpen: boolean })._isOpen = true;
        await sidebar.updateComplete;

        const event = new KeyboardEvent("keydown", { key: "Escape", bubbles: true, composed: true, cancelable: true });
        sidebar.shadowRoot!.querySelector("aside")!.dispatchEvent(event);

        expect(event.defaultPrevented).toBe(true);
    });
});
