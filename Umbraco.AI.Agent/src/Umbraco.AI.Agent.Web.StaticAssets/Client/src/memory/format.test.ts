import { describe, expect, it } from "vitest";
import { UmbApiError } from "@umbraco-cms/backoffice/resources";
import {
    formatMemoryExpiry,
    fromDateInputValue,
    isMemoryLayerFull,
    memoryErrorKey,
    toDateInputValue,
} from "./format.js";

describe("Feature: the end date of a memory", () => {
    describe("Scenario: the server stores the start of the day after the chosen date", () => {
        it("shows the chosen day (stored minus one day) as DD-MM-YYYY", () => {
            expect(formatMemoryExpiry("2027-03-02T00:00:00Z")).toBe("01-03-2027");
        });

        it("fills the date input with the chosen day", () => {
            expect(toDateInputValue("2027-03-02T00:00:00Z")).toBe("2027-03-01");
        });

        it("crosses a month and a year boundary", () => {
            expect(toDateInputValue("2027-01-01T00:00:00Z")).toBe("2026-12-31");
        });

        it("reads a stored value with no zone suffix as UTC", () => {
            expect(toDateInputValue("2027-03-02T00:00:00")).toBe("2027-03-01");
        });

        it("shows nothing when there is no end date", () => {
            expect([formatMemoryExpiry(null), toDateInputValue(undefined), fromDateInputValue("")]).toEqual([
                "",
                "",
                null,
            ]);
        });
    });

    describe("Scenario: saving from the dialog", () => {
        it("sends the start of the day after the chosen date", () => {
            expect(fromDateInputValue("2027-03-01")).toBe("2027-03-02T00:00:00Z");
        });

        it("is stable over two saves", () => {
            const stored = "2027-03-02T00:00:00Z";
            const once = fromDateInputValue(toDateInputValue(stored));
            const twice = fromDateInputValue(toDateInputValue(once));
            expect([once, twice]).toEqual([stored, stored]);
        });

        it("is not moved by the machine's time zone (day after a leap day)", () => {
            expect(fromDateInputValue("2028-02-29")).toBe("2028-03-01T00:00:00Z");
        });
    });
});

describe("Feature: telling a full layer from other failures", () => {
    const apiError = (status: number, title: string) =>
        new UmbApiError("failed", status, undefined, { title, status, type: "Error" });

    it("reads the server's Layer full refusal as full", () => {
        expect(isMemoryLayerFull(apiError(400, "Layer full"))).toBe(true);
    });

    it("does not read another refusal as full", () => {
        expect(isMemoryLayerFull(apiError(400, "Memory is held"))).toBe(false);
    });

    it("does not read a missing memory as full", () => {
        expect(isMemoryLayerFull(apiError(404, "Memory not found"))).toBe(false);
    });
});

describe("Feature: the words for why a memory call failed", () => {
    const apiError = (status: number, operationStatus?: string) =>
        new UmbApiError("failed", status, undefined, { title: "t", status, type: "Error", operationStatus });

    it("maps an operation status to its own key, whatever the casing", () => {
        expect(memoryErrorKey(apiError(400, "SecretRefused"), "fallback")).toBe("uaiMemory_errorSecret");
    });

    it("maps a missing memory to the gone key", () => {
        expect(memoryErrorKey(apiError(404), "fallback")).toBe("uaiMemory_errorNotFound");
    });

    it("falls back for a status it doesn't know", () => {
        expect(memoryErrorKey(apiError(400, "SomethingNew"), "fallback")).toBe("fallback");
    });

    it("falls back for an error that isn't an API error", () => {
        expect([memoryErrorKey(new Error("x"), "fallback"), memoryErrorKey(undefined, "fallback")]).toEqual([
            "fallback",
            "fallback",
        ]);
    });
});
