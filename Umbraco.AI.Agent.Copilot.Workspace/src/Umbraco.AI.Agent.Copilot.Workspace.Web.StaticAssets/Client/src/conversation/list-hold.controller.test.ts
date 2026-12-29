// T28: a list is held while the pointer or focus is in it.
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { UmbControllerHostElementMixin } from "@umbraco-cms/backoffice/controller-api";
import { UaiListHoldController } from "./list-hold.controller.js";

class Host extends UmbControllerHostElementMixin(HTMLElement) {}
customElements.define("uai-test-list-hold-host", Host);

describe("Feature: holding a list in use", () => {
    let list: Host;
    let row: HTMLButtonElement;
    let outside: HTMLButtonElement;
    let hold: UaiListHoldController;
    const released = vi.fn();
    const later = () => vi.advanceTimersByTimeAsync(10);

    beforeEach(() => {
        vi.useFakeTimers();
        released.mockClear();
        list = document.createElement("uai-test-list-hold-host") as Host;
        row = list.appendChild(document.createElement("button"));
        document.body.appendChild(list);
        outside = document.body.appendChild(document.createElement("button"));
        hold = new UaiListHoldController(list, released);
    });

    afterEach(() => {
        document.body.innerHTML = "";
        vi.useRealTimers();
    });

    it("is held while the pointer is over it", () => {
        list.dispatchEvent(new Event("pointerenter"));
        expect(hold.isHeld).toBe(true);
    });

    it("lets go when the pointer leaves", async () => {
        list.dispatchEvent(new Event("pointerenter"));
        list.dispatchEvent(new Event("pointerleave"));
        await later();
        expect([hold.isHeld, released.mock.calls.length]).toEqual([false, 1]);
    });

    it("is held while focus is in it", () => {
        row.focus();
        expect(hold.isHeld).toBe(true);
    });

    it("stays held when the pointer leaves with focus still in it", async () => {
        row.focus();
        list.dispatchEvent(new Event("pointerleave"));
        await later();
        expect(released).not.toHaveBeenCalled();
    });

    it("sees focus behind other shadow roots", () => {
        const app = document.body.appendChild(document.createElement("div"));
        app.attachShadow({ mode: "open" }).appendChild(list);
        row.focus();
        expect(hold.isHeld).toBe(true);
    });

    it("lets go when the focused row is removed, which raises no event", () => {
        row.focus();
        row.remove();
        expect(hold.isHeld).toBe(false);
    });

    it("lets go when focus leaves", async () => {
        row.focus();
        outside.focus();
        await later();
        expect(released).toHaveBeenCalled();
    });
});
