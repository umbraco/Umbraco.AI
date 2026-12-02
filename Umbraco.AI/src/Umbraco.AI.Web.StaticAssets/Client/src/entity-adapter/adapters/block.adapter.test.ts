import { describe, expect, it, vi } from "vitest";
import { firstValueFrom, of } from "@umbraco-cms/backoffice/external/rxjs";
import { UaiBlockAdapter } from "./block.adapter.js";

/**
 * getNameObservable's whole job is telling two blocks apart in the Copilot's context selector —
 * regression here is exactly what shipped as every chip reading the literal "Block" (umbraco/Umbraco.AI#343).
 *
 * Confirmed live in the backoffice, not just against mocks, in two stages:
 * 1. Reaching UmbBlockEntryContext requires going through the workspace context's `modalContext` (its own
 *    getContext() never finds a provider — see BlockWorkspaceContextLike.modalContext in block.adapter.ts).
 * 2. getContext() REJECTS (not resolves undefined) when no provider answers. An earlier version of this
 *    fix never caught that rejection, so the whole observable errored out instead of emitting — silently
 *    skipping every fallback below it, no matter how the entry context was being looked up. The first test
 *    below covers that regression directly.
 */
describe("UaiBlockAdapter.getNameObservable", () => {
    const adapter = new UaiBlockAdapter();

    it("falls back instead of erroring out when modalContext.getContext rejects (no provider found)", async () => {
        const ctx = {
            getName: () => "",
            modalContext: { getContext: () => Promise.reject(new Error("Context could not be found.")) },
            name: of("#general_edit Blog Articles"),
        };

        const name = await firstValueFrom(adapter.getNameObservable(ctx)!);

        expect(name).toBe("Blog Articles");
    });

    it("emits the owning entry context's resolved label when modalContext.getContext resolves", async () => {
        const ctx = {
            getName: () => "",
            modalContext: { getContext: async () => ({ label: of("USP Block") }) },
            name: of(undefined),
        };

        const name = await firstValueFrom(adapter.getNameObservable(ctx)!);

        expect(name).toBe("USP Block");
    });

    it("falls back to the stripped workspace name when there is no modalContext at all", async () => {
        const ctx = {
            getName: () => "",
            name: of("#general_add USP Block"),
        };

        const name = await firstValueFrom(adapter.getNameObservable(ctx)!);

        expect(name).toBe("USP Block");
    });

    it("falls back to the literal 'Block' when no source has anything", async () => {
        const ctx = {
            getName: () => "",
            modalContext: { getContext: () => Promise.reject(new Error("Context could not be found.")) },
            name: of(undefined),
        };

        const name = await firstValueFrom(adapter.getNameObservable(ctx)!);

        expect(name).toBe("Block");
    });
});

/**
 * The block's content element manager has its own property write guard. The adapter asks it before staging a
 * value, so Copilot can't write into a field the editor shows as read-only.
 */
describe("UaiBlockAdapter.applyValueChange write guard", () => {
    const adapter = new UaiBlockAdapter();
    const SHARED_MESSAGE = "You do not have permission to edit shared (invariant) properties on this content.";

    function workspace(guard?: unknown, opts: { variesByCulture?: boolean; readOnlyGuard?: unknown } = {}) {
        const setPropertyValue = vi.fn(async () => {});
        return {
            setPropertyValue,
            ctx: {
                IS_BLOCK_WORKSPACE_CONTEXT: true as const,
                content: {
                    getVariantId: () => ({ culture: "da-DK", segment: null }),
                    getValues: () => [
                        { alias: "title", value: "Old", culture: null, segment: null, editorAlias: "Umbraco.TextBox" },
                    ],
                    propertyWriteGuard: guard,
                    readOnlyGuard: opts.readOnlyGuard,
                    setPropertyValue,
                    structure: {
                        getPropertyStructureByAlias: async () => ({
                            unique: "prop-1",
                            alias: "title",
                            name: "Title",
                            dataType: { unique: "dt-1" },
                            variesByCulture: opts.variesByCulture ?? false,
                        }),
                    },
                },
            },
        };
    }

    it("stages the value when the guard permits it", async () => {
        const { ctx, setPropertyValue } = workspace({ getIsPermittedForVariantAndProperty: () => true });

        const result = await adapter.applyValueChange(ctx, { path: "title", value: "New" });

        expect(result.success).toBe(true);
        expect(setPropertyValue).toHaveBeenCalled();
    });

    it("refuses with the rule's message and stages nothing when the guard denies it", async () => {
        const { ctx, setPropertyValue } = workspace({
            getIsPermittedForVariantAndProperty: () => false,
            getRules: () => [{ permitted: false, message: SHARED_MESSAGE, datasetVariantId: { culture: "da-DK" } }],
        });

        const result = await adapter.applyValueChange(ctx, { path: "title", value: "New" });

        expect(result).toEqual({ success: false, error: SHARED_MESSAGE });
        expect(setPropertyValue).not.toHaveBeenCalled();
    });

    it("asks the guard with the block's own dataset variant, not the culture the tool sent", async () => {
        const getIsPermittedForVariantAndProperty = vi.fn(() => false);
        const { ctx, setPropertyValue } = workspace({
            getIsPermittedForVariantAndProperty,
            getRules: () => [{ permitted: false, message: SHARED_MESSAGE, datasetVariantId: { culture: "da-DK" } }],
        });

        const result = await adapter.applyValueChange(ctx, { path: "title", value: "New" });

        const [propertyVariantId, , datasetVariantId] = getIsPermittedForVariantAndProperty.mock
            .calls[0] as unknown as [{ culture: string | null }, unknown, { culture: string | null }];
        expect(propertyVariantId.culture).toBeNull();
        expect(datasetVariantId.culture).toBe("da-DK");
        expect(result.error).toBe(SHARED_MESSAGE);
        expect(setPropertyValue).not.toHaveBeenCalled();
    });

    it("stages the value when the block workspace has no guard", async () => {
        const { ctx, setPropertyValue } = workspace(undefined);

        const result = await adapter.applyValueChange(ctx, { path: "title", value: "New" });

        expect(result.success).toBe(true);
        expect(setPropertyValue).toHaveBeenCalled();
    });

    it("checks a culture-variant property for the culture it is written to, not the block's dataset", async () => {
        const getIsPermittedForVariantAndProperty = vi.fn(() => true);
        const { ctx } = workspace({ getIsPermittedForVariantAndProperty }, { variesByCulture: true });

        await adapter.applyValueChange(ctx, { path: "title", value: "New", culture: "en-US" });

        const [propertyVariantId, , datasetVariantId] = getIsPermittedForVariantAndProperty.mock
            .calls[0] as unknown as [{ culture: string | null }, unknown, { culture: string | null }];
        expect(propertyVariantId.culture).toBe("en-US");
        expect(datasetVariantId.culture).toBe("da-DK");
    });

    it("refuses with the rule's message when the read-only guard marks the block's variant read-only", async () => {
        const { ctx, setPropertyValue } = workspace(
            { getIsPermittedForVariantAndProperty: () => true },
            {
                readOnlyGuard: {
                    getIsPermittedForVariant: (v: { culture: string | null }) => v.culture === "da-DK",
                    getRules: () => [
                        {
                            permitted: true,
                            message: "No access to this language",
                            variantId: { culture: "da-DK", segment: null },
                        },
                    ],
                },
            },
        );

        const result = await adapter.applyValueChange(ctx, { path: "title", value: "New" });

        expect(result).toEqual({ success: false, error: "No access to this language" });
        expect(setPropertyValue).not.toHaveBeenCalled();
    });
});
