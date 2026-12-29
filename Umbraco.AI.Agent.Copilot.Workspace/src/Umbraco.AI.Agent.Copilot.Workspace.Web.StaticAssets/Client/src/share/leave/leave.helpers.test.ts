import { describe, expect, it } from "vitest";
import {
    uaiCanPickNewOwner,
    uaiChatLeaveKind,
    uaiCollaborators,
    uaiHasConversationActions,
    uaiProjectLeaveKind,
} from "./leave.helpers.js";

const share = (userKey: string, scopeMode: string) => ({ userKey, userName: userKey, scopeMode });

describe("uaiCollaborators", () => {
    it("counts only collaborators, not viewers", () => {
        const shares = [share("jo", "Collaborative"), share("al", "Live"), share("bo", "Snapshot")];

        expect(uaiCollaborators(shares).map((s) => s.userKey)).toEqual(["jo"]);
    });
});

describe("uaiCanPickNewOwner", () => {
    const collaborators = [share("AB-1", "Collaborative")];

    it("allows a collaborator, whatever the case of the key", () => {
        expect(uaiCanPickNewOwner("ab-1", collaborators)).toBe(true);
    });

    it("refuses anyone else", () => {
        expect(uaiCanPickNewOwner("cd-2", collaborators)).toBe(false);
    });
});

describe("uaiChatLeaveKind", () => {
    const owner = { access: "Owner", isStandingIn: false, projectId: null };

    it.each(["Collaborator", "Viewer"])("lets a %s of a chat on its own leave", (access) => {
        expect(uaiChatLeaveKind({ access, projectId: null }, 0)).toBe("member");
    });

    it("gives no leave to someone who reaches the chat through its project", () => {
        expect(uaiChatLeaveKind({ access: "Collaborator", projectId: "p1" }, 0)).toBeUndefined();
    });

    it("makes an owner with collaborators hand over", () => {
        expect(uaiChatLeaveKind(owner, 1)).toBe("handOver");
    });

    it("gives an owner with no collaborators no leave", () => {
        expect(uaiChatLeaveKind(owner, 0)).toBeUndefined();
    });

    it("gives no leave to a project owner standing in", () => {
        expect(uaiChatLeaveKind({ ...owner, isStandingIn: true }, 1)).toBeUndefined();
    });

    it("gives the owner of a chat in a project no leave", () => {
        expect(uaiChatLeaveKind({ ...owner, projectId: "p1" }, 1)).toBeUndefined();
    });

    it("gives a draft no leave", () => {
        expect(uaiChatLeaveKind({ projectId: null }, 0)).toBeUndefined();
    });
});

describe("uaiProjectLeaveKind", () => {
    it.each(["Collaborator", "Viewer"])("lets a %s leave", (access) => {
        expect(uaiProjectLeaveKind(access, 0)).toBe("member");
    });

    it("makes an owner with collaborators hand over", () => {
        expect(uaiProjectLeaveKind("Owner", 1)).toBe("handOver");
    });

    it("gives an owner with no collaborators no leave", () => {
        expect(uaiProjectLeaveKind("Owner", 0)).toBeUndefined();
    });
});

describe("uaiHasConversationActions", () => {
    it("is true for someone else's chat in a project, to pin and archive", () => {
        expect(uaiHasConversationActions({ access: "Collaborator", projectId: "p1" })).toBe(true);
    });

    it("is false for someone else's chat in a project that was archived for everyone", () => {
        expect(
            uaiHasConversationActions({ access: "Collaborator", projectId: "p1", isArchivedForEveryone: true }),
        ).toBe(false);
    });

    it("is true for the owner of a chat archived for everyone", () => {
        expect(uaiHasConversationActions({ access: "Owner", projectId: "p1", isArchivedForEveryone: true })).toBe(true);
    });

    it("is true for a chat shared with them directly, to leave it", () => {
        expect(uaiHasConversationActions({ access: "Collaborator", isArchivedForEveryone: true })).toBe(true);
    });
});
