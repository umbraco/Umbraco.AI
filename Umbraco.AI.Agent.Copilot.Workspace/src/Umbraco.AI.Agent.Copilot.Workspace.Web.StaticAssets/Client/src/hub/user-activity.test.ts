import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { uaiWatchActivity } from "./user-activity.js";

describe("uaiWatchActivity", () => {
    let onActivity: ReturnType<typeof vi.fn>;
    let stop: () => void;
    let visibility: DocumentVisibilityState;

    beforeEach(() => {
        visibility = "visible";
        vi.spyOn(document, "visibilityState", "get").mockImplementation(() => visibility);
        onActivity = vi.fn();
        stop = uaiWatchActivity(onActivity);
    });

    afterEach(() => {
        stop();
        vi.restoreAllMocks();
    });

    it.each(["pointerdown", "pointermove", "keydown", "wheel", "touchstart", "focus"])(
        "counts %s as the user being there",
        (type) => {
            window.dispatchEvent(new Event(type));
            expect(onActivity).toHaveBeenCalledTimes(1);
        },
    );

    it("counts the tab becoming visible", () => {
        document.dispatchEvent(new Event("visibilitychange"));
        expect(onActivity).toHaveBeenCalledTimes(1);
    });

    it("doesn't count the tab being hidden", () => {
        visibility = "hidden";
        document.dispatchEvent(new Event("visibilitychange"));
        expect(onActivity).not.toHaveBeenCalled();
    });

    it("stops when told to", () => {
        stop();
        window.dispatchEvent(new Event("pointermove"));
        document.dispatchEvent(new Event("visibilitychange"));
        expect(onActivity).not.toHaveBeenCalled();
    });
});
