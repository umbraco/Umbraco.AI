import { describe, expect, it, vi } from "vitest";

vi.mock("../share/leave/leave.conditions.js", () => ({ UAI_CONVERSATION_LEAVE_CONDITION: "leave" }));
vi.mock("./entity/conversation-state.conditions.js", () => ({
    UaiConversationStateCondition: class {},
    UAI_CONVERSATION_STATE_CONDITION: "state",
}));

const { conversationManifests } = await import("./manifests.js");

// Someone who doesn't own a chat is refused each of these by the server, so their menu mustn't offer them.
describe("conversation entity actions", () => {
    const gates = Object.fromEntries(
        conversationManifests
            .filter((m) => m.type === "entityAction")
            .map((m) => {
                const { conditions = [] } = m as { conditions?: Array<{ match?: string }> };
                return [m.alias.split(".").at(-1), conditions.map((c) => c.match)];
            }),
    );

    it.each(["Pin", "Unpin", "Rename", "Archive", "Unarchive", "Delete"])("offers %s to the owner only", (name) => {
        expect(gates[name]).toContain("owner");
    });

    it("doesn't let someone standing in move a chat", () => {
        expect(gates.Move).toContain("canMove");
    });
});
