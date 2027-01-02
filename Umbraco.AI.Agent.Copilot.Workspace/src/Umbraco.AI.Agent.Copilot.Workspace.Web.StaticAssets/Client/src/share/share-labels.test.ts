import { describe, expect, it } from "vitest";
import { uaiShareRoleKey } from "./share-labels.js";
import en from "../lang/en.js";

const terms = (en as unknown as { uaiCopilotWorkspace: Record<string, string> }).uaiCopilotWorkspace;
const label = (scopeMode: string) => terms[uaiShareRoleKey(scopeMode).replace("uaiCopilotWorkspace_", "")];

describe("Feature: the role shown for each person", () => {
    it.each([
        ["Collaborative", "Collaborator"],
        ["Live", "Viewer"],
        ["Snapshot", "Viewer (snapshot)"],
    ])("names a %s share %s", (scopeMode, expected) => {
        expect(label(scopeMode)).toBe(expected);
    });

    it("never claims more than Viewer for a scope it doesn't know", () => {
        expect(label("Something")).toBe("Viewer");
    });
});
