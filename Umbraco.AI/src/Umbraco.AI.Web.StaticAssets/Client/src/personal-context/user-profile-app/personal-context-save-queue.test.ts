// MEM-18 AC17 — the save queue behind the Your AI box
import { describe, expect, it, vi } from "vitest";
import type { UaiPersonalContextSetModel } from "../types.js";
import { UaiPersonalContextSaveQueue } from "./personal-context-save-queue.js";

const set = (...contextIds: string[]) => ({ contextIds, resources: [] });

describe("Feature: the personal context save queue", () => {
    describe("Scenario: three changes arrive while the first save is in flight", () => {
        it("sends only the first and the latest, one after the other", async () => {
            const releases: Array<() => void> = [];
            const save = vi.fn(
                (_: UaiPersonalContextSetModel) => new Promise<void>((resolve) => releases.push(resolve)),
            );
            const queue = new UaiPersonalContextSaveQueue(set(), save, vi.fn());

            queue.enqueue(set("a"));
            queue.enqueue(set("a", "b"));
            queue.enqueue(set("a", "b", "c"));
            releases[0]();
            await vi.waitFor(() => expect(releases.length).toBe(2));
            releases[1]();
            await vi.waitFor(() =>
                expect(save.mock.calls.map((c) => c[0].contextIds)).toEqual([["a"], ["a", "b", "c"]]),
            );
        });
    });

    describe("Scenario: a save fails while another change waits", () => {
        it("hands back the last saved set and drops the waiting change", async () => {
            const save = vi
                .fn<(s: UaiPersonalContextSetModel) => Promise<void>>()
                .mockResolvedValueOnce(undefined)
                .mockRejectedValueOnce(new Error("boom"));
            const onFailed = vi.fn();
            const queue = new UaiPersonalContextSaveQueue(set(), save, onFailed);

            queue.enqueue(set("a"));
            await vi.waitFor(() => expect(save).toHaveBeenCalledTimes(1));
            queue.enqueue(set("a", "b"));
            await vi.waitFor(() => expect(onFailed).toHaveBeenCalledWith(set("a")));
            expect(save).toHaveBeenCalledTimes(2);
        });
    });
});
