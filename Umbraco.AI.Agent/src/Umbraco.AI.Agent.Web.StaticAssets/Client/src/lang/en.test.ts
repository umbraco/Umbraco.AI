import { describe, expect, it } from "vitest";

import en from "./en.js";

describe("Feature: what the memory list says about 'about you' notes", () => {
    it.each(["aboutYouNote", "aboutYouNotePaused", "emptyState"])(
        "%s says they aren't used in chats where others can write",
        (key) => {
            expect((en.uaiMemory as Record<string, unknown>)[key]).toContain("except in chats where others can write");
        },
    );
});
