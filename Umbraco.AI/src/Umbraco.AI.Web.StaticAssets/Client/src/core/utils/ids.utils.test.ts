import { describe, expect, it } from "vitest";
import { idsChanged, sameIds } from "./ids.utils.js";

describe("sameIds", () => {
    it("matches the same ids in the same order, ignoring case", () => {
        expect(sameIds(["a", "B"], ["A", "b"])).toBe(true);
    });

    it("treats undefined as empty", () => {
        expect(sameIds(undefined, [])).toBe(true);
        expect(sameIds(undefined, ["a"])).toBe(false);
    });

    it("sees a different order or length as different", () => {
        expect(sameIds(["a", "b"], ["b", "a"])).toBe(false);
        expect(sameIds(["a"], ["a", "b"])).toBe(false);
    });

    it("idsChanged is its opposite", () => {
        expect(idsChanged(["a"], ["A"])).toBe(false);
        expect(idsChanged(["a"], ["b"])).toBe(true);
    });
});
