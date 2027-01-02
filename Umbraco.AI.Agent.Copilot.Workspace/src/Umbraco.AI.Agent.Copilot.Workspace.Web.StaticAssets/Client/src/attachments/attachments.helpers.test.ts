// T20: who may remove an attached item, who to name for it, and merging a save onto what the server holds.
import { describe, expect, it } from "vitest";
import {
    uaiAttachmentAddedBy,
    uaiCanAddAttachments,
    uaiCanRemoveAttachment,
    uaiMergeAttachments,
    uaiStampContexts,
    uaiStampResources,
    uaiToResourceRequest,
    type UaiAttachedResource,
} from "./attachments.helpers.js";

const resource = (id: string, overrides: Partial<UaiAttachedResource> = {}): UaiAttachedResource => ({
    id,
    resourceTypeId: "text",
    name: id,
    sortOrder: 0,
    settings: { content: id },
    injectionMode: "Always",
    ...overrides,
});

describe("Feature: who may change a chat's or project's attachments", () => {
    it.each([
        ["Owner", "someone-else", true],
        ["Owner", undefined, true],
        [undefined, undefined, true],
        ["Collaborator", "me", true],
        ["Collaborator", "ME", true],
        ["Collaborator", "someone-else", false],
        ["Collaborator", undefined, false],
        ["Viewer", "me", false],
        ["None", "me", false],
    ])("%s removing an item added by %s: %s", (access, addedBy, expected) => {
        expect(uaiCanRemoveAttachment(access, addedBy, "me")).toBe(expected);
    });

    it.each([
        ["Owner", true],
        ["Collaborator", true],
        [undefined, true],
        ["Viewer", false],
        ["None", false],
    ])("%s adding: %s", (access, expected) => {
        expect(uaiCanAddAttachments(access)).toBe(expected);
    });
});

describe("Feature: naming who attached an item", () => {
    const owner = { isCurrentUser: false, name: "Sam" };

    it("says you for the current user's own item", () => {
        expect(uaiAttachmentAddedBy({ userKey: "ME", name: "Me" }, owner, "me")).toEqual({ you: true });
    });

    it("names whoever else added it", () => {
        expect(uaiAttachmentAddedBy({ userKey: "priya", name: "Priya" }, owner, "me")).toEqual({
            you: false,
            name: "Priya",
        });
    });

    it("names the owner for an item with nobody recorded", () => {
        expect(uaiAttachmentAddedBy({}, owner, "me")).toEqual({ you: false, name: "Sam" });
    });

    it("says you to the owner for an item with nobody recorded", () => {
        expect(uaiAttachmentAddedBy({}, { isCurrentUser: true }, "me")).toEqual({ you: true });
    });

    it("says nothing when there is no name", () => {
        expect(uaiAttachmentAddedBy({}, { isCurrentUser: false }, "me")).toBeUndefined();
    });
});

describe("Feature: attachments being edited", () => {
    const before = { contextIds: ["a"], resources: [resource("r1")] };

    it("marks a new context as the user's own", () => {
        expect(uaiStampContexts(before, ["a", "b"], "me")).toEqual([
            { contextId: "b", addedByUserKey: "me", addedByName: "" },
        ]);
    });

    it("marks a new resource, and only that one, as the user's own", () => {
        const stamped = uaiStampResources(before, [resource("r1"), resource("r2")], "me");

        expect(stamped.map((r) => r.addedByUserKey)).toEqual([undefined, "me"]);
    });

    it("leaves who attached a resource out of a request", () => {
        const request = uaiToResourceRequest(resource("r1", { addedByUserKey: "me", addedByName: "Me" }));

        expect(Object.keys(request)).not.toContain("addedByUserKey");
    });
});

describe("Feature: saving a copy that has gone stale", () => {
    const before = { contextIds: ["a", "b"], resources: [resource("r1"), resource("r2", { sortOrder: 1 })] };
    // Since the read, someone attached context c and resource r3.
    const server = {
        contextIds: ["a", "b", "c"],
        resources: [...before.resources, resource("r3", { sortOrder: 2 })],
    };

    it("keeps what others attached", () => {
        const edited = { contextIds: ["a", "b", "mine"], resources: before.resources };

        expect(uaiMergeAttachments(before, edited, server).contextIds).toEqual(["a", "b", "c", "mine"]);
    });

    it("removes what the user removed", () => {
        const edited = { contextIds: ["b"], resources: [before.resources[1]] };

        const merged = uaiMergeAttachments(before, edited, server);

        expect([merged.contextIds, merged.resources.map((r) => r.id)]).toEqual([
            ["b", "c"],
            ["r2", "r3"],
        ]);
    });

    it("applies the user's change to a resource and puts a new one last", () => {
        const edited = {
            contextIds: before.contextIds,
            resources: [resource("r1", { name: "Renamed" }), before.resources[1], resource("new")],
        };

        const merged = uaiMergeAttachments(before, edited, server);

        expect(merged.resources.map((r) => [r.name, r.sortOrder])).toEqual([
            ["Renamed", 0],
            ["r2", 1],
            ["r3", 2],
            ["new", 3],
        ]);
    });

    it("doesn't bring back what someone else removed", () => {
        const merged = uaiMergeAttachments(before, before, { contextIds: ["a"], resources: [] });

        expect([merged.contextIds, merged.resources]).toEqual([["a"], []]);
    });
});
