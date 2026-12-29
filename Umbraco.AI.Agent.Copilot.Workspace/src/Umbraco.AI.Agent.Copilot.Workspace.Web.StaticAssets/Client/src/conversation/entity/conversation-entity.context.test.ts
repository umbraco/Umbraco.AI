import { describe, expect, it } from "vitest";
import { UmbElementControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { firstValueFrom } from "@umbraco-cms/backoffice/external/rxjs";
import { UaiConversationEntityContext } from "./conversation-entity.context.js";

const create = () => new UaiConversationEntityContext(new UmbElementControllerHost(document.createElement("div")));
const chat = (access: string, isArchivedForEveryone: boolean) =>
    ({ id: "c1", access, isArchived: true, isArchivedForEveryone, isPinned: true }) as never;

describe("Feature: what a row may restore", () => {
    it.each([
        ["Owner", true, true],
        ["Owner", false, true],
        ["Collaborator", false, true],
        ["Collaborator", true, false],
        ["Viewer", true, false],
    ])("%s, archived for everyone %s: %s", async (access, forEveryone, canRestore) => {
        const context = create();
        context.setModel(chat(access, forEveryone));

        expect(await firstValueFrom(context.canRestore)).toBe(canRestore);
    });

    it.each([
        [false, true],
        [true, false],
    ])("a shared row archived for everyone %s: %s", async (isArchivedForEveryone, canRestore) => {
        const context = create();
        context.setSharedRow({ id: "c1", title: "", ownerName: "", isArchived: true, isArchivedForEveryone });

        expect(await firstValueFrom(context.canRestore)).toBe(canRestore);
    });

    it("has a shared row's own pin", async () => {
        const context = create();
        context.setSharedRow({ id: "c1", title: "", ownerName: "", isPinned: true });

        expect(await firstValueFrom(context.isPinned)).toBe(true);
    });
});
