import { describe, expect, it, vi } from "vitest";
import { of } from "@umbraco-cms/backoffice/external/rxjs";
import { UaiDocumentAdapter } from "./document.adapter.js";

/**
 * The adapter tells the model which languages the page has, so it doesn't guess one (a guess of
 * "en-US" on a Swedish-only page is what created an empty English version).
 */
describe("UaiDocumentAdapter.serializeForLlm cultures", () => {
    const adapter = new UaiDocumentAdapter();

    function workspace(variants?: Array<{ name?: string; culture?: string | null; state?: string | null }>) {
        return {
            getEntityType: () => "document",
            getUnique: () => "doc-1",
            getName: () => "Hem",
            getContentTypeUnique: () => "ct-1",
            getValues: () => [],
            variants: variants ? of(variants) : undefined,
        };
    }

    it("lists the cultures the document has and the active one", async () => {
        const result = await adapter.serializeForLlm(workspace([{ name: "Hem", culture: "sv-SE", state: "Draft" }]), {
            culture: "sv-SE",
            segment: null,
        });

        expect(result.data).toMatchObject({
            cultures: [{ culture: "sv-SE", name: "Hem" }],
            activeCulture: "sv-SE",
        });
    });

    it("keeps the active culture even when the document has no version in it", async () => {
        const result = await adapter.serializeForLlm(workspace([{ name: "Hem", culture: "sv-SE", state: "Draft" }]), {
            culture: "en-US",
            segment: null,
        });

        expect((result.data as { cultures: unknown[] }).cultures).toHaveLength(1);
        expect((result.data as { activeCulture: string }).activeCulture).toBe("en-US");
    });

    it("leaves out variants that were not created yet", async () => {
        const result = await adapter.serializeForLlm(
            workspace([
                { name: "Hem", culture: "sv-SE", state: "Published" },
                { name: "", culture: "en-US", state: "NotCreated" },
            ]),
            { culture: "sv-SE", segment: null },
        );

        expect((result.data as { cultures: Array<{ culture: string }> }).cultures.map((c) => c.culture)).toEqual([
            "sv-SE",
        ]);
    });

    it("leaves out a variant the workspace added in memory (no saved state)", async () => {
        const result = await adapter.serializeForLlm(
            workspace([
                { name: "Hem", culture: "sv-SE", state: "Draft" },
                { name: "Home", culture: "en-US", state: null },
            ]),
            { culture: "en-US", segment: null },
        );

        expect((result.data as { cultures: Array<{ culture: string }> }).cultures.map((c) => c.culture)).toEqual([
            "sv-SE",
        ]);
    });

    it("adds no cultures for an invariant document", async () => {
        const result = await adapter.serializeForLlm(workspace([{ name: "Home", culture: null }]));

        expect(result.data).not.toHaveProperty("cultures");
    });
});

/**
 * The workspace's property write guard is what makes a field read-only in the backoffice. The adapter asks it
 * before staging a value, so Copilot can't write into a field the editor shows as read-only.
 */
describe("UaiDocumentAdapter.applyValueChange write guard", () => {
    const adapter = new UaiDocumentAdapter();
    const SHARED_MESSAGE = "You do not have permission to edit shared (invariant) properties on this content.";

    function workspace(
        guard?: unknown,
        setPropertyValue = vi.fn(async () => {}),
        opts: { variesByCulture?: boolean; readOnlyGuard?: unknown } = {},
    ) {
        return {
            ctx: {
                getEntityType: () => "document",
                getUnique: () => "doc-1",
                getName: () => "Hem",
                getContentTypeUnique: () => "ct-1",
                getValues: () => [
                    { alias: "title", value: "Old", culture: null, segment: null, editorAlias: "Umbraco.TextBox" },
                ],
                splitView: { getActiveVariants: () => [{ culture: "da-DK", segment: null }] },
                structure: {
                    getPropertyStructureByAlias: async () => ({
                        unique: "prop-1",
                        alias: "title",
                        name: "Title",
                        dataType: { unique: "dt-1" },
                        variesByCulture: opts.variesByCulture ?? false,
                        variesBySegment: false,
                    }),
                },
                propertyWriteGuard: guard,
                readOnlyGuard: opts.readOnlyGuard,
                setPropertyValue,
            },
            setPropertyValue,
        };
    }

    it("stages the value when the guard permits it", async () => {
        const getIsPermittedForVariantAndProperty = vi.fn(() => true);
        const { ctx, setPropertyValue } = workspace({ getIsPermittedForVariantAndProperty });

        const result = await adapter.applyValueChange(ctx, { path: "title", value: "New" });

        expect(result.success).toBe(true);
        expect(setPropertyValue).toHaveBeenCalled();
    });

    it("asks the guard with the property's own variance and the edited variant", async () => {
        const getIsPermittedForVariantAndProperty = vi.fn(() => true);
        const { ctx } = workspace({ getIsPermittedForVariantAndProperty });

        await adapter.applyValueChange(ctx, { path: "title", value: "New" });

        const [propertyVariantId, propertyType, datasetVariantId] = getIsPermittedForVariantAndProperty.mock
            .calls[0] as unknown as [{ culture: string | null }, { unique: string }, { culture: string | null }];
        expect(propertyVariantId.culture).toBeNull();
        expect(propertyType.unique).toBe("prop-1");
        expect(datasetVariantId.culture).toBe("da-DK");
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

    it("refuses with a generic message when the denying rule has none", async () => {
        const { ctx } = workspace({ getIsPermittedForVariantAndProperty: () => false });

        const result = await adapter.applyValueChange(ctx, { path: "title", value: "New" });

        expect(result.success).toBe(false);
        expect(result.error).toContain("read-only");
    });

    it("stages the value when the workspace has no guard", async () => {
        const { ctx, setPropertyValue } = workspace(undefined);

        const result = await adapter.applyValueChange(ctx, { path: "title", value: "New" });

        expect(result.success).toBe(true);
        expect(setPropertyValue).toHaveBeenCalled();
    });

    it("checks a culture-variant property for the culture it is written to, not the active view", async () => {
        const getIsPermittedForVariantAndProperty = vi.fn(() => true);
        const { ctx } = workspace({ getIsPermittedForVariantAndProperty }, undefined, { variesByCulture: true });

        await adapter.applyValueChange(ctx, { path: "title", value: "New", culture: "en-US" });

        const [propertyVariantId, , datasetVariantId] = getIsPermittedForVariantAndProperty.mock
            .calls[0] as unknown as [{ culture: string | null }, unknown, { culture: string | null }];
        expect(propertyVariantId.culture).toBe("en-US");
        expect(datasetVariantId.culture).toBe("da-DK");
    });

    it("refuses a write to a culture whose write rules are keyed on that culture as the dataset (CMS 19)", async () => {
        // CMS 19 shape for a user with invariant-for-variant access but no en-US access: a property rule
        // with variantId and datasetVariantId both en-US. da-DK is in view.
        const getIsPermittedForVariantAndProperty = vi.fn(
            (property: { culture: string | null }, _type: unknown, dataset: { culture: string | null }) =>
                !(property.culture === "en-US" && dataset.culture === "en-US"),
        );
        const { ctx, setPropertyValue } = workspace(
            {
                getIsPermittedForVariantAndProperty,
                getRules: () => [
                    {
                        permitted: false,
                        message: "You do not have permission to edit this culture",
                        variantId: { culture: "en-US" },
                        datasetVariantId: { culture: "en-US" },
                    },
                ],
            },
            undefined,
            { variesByCulture: true },
        );

        const result = await adapter.applyValueChange(ctx, { path: "title", value: "New", culture: "en-US" });

        expect(result).toEqual({ success: false, error: "You do not have permission to edit this culture" });
        expect(setPropertyValue).not.toHaveBeenCalled();
    });

    it("refuses with the rule's message when the read-only guard marks the edited variant read-only", async () => {
        const { ctx, setPropertyValue } = workspace({ getIsPermittedForVariantAndProperty: () => true }, undefined, {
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
        });

        const result = await adapter.applyValueChange(ctx, { path: "title", value: "New" });

        expect(result).toEqual({ success: false, error: "No access to this language" });
        expect(setPropertyValue).not.toHaveBeenCalled();
    });

    it("refuses a write to a culture the read-only guard locks, even when another culture is in view", async () => {
        const { ctx, setPropertyValue } = workspace({ getIsPermittedForVariantAndProperty: () => true }, undefined, {
            variesByCulture: true,
            readOnlyGuard: { getIsPermittedForVariant: (v: { culture: string | null }) => v.culture === "en-US" },
        });

        const result = await adapter.applyValueChange(ctx, { path: "title", value: "New", culture: "en-US" });

        expect(result.success).toBe(false);
        expect(result.error).toContain("read-only");
        expect(setPropertyValue).not.toHaveBeenCalled();
    });

    it("stages the value when the read-only guard permits editing", async () => {
        const { ctx, setPropertyValue } = workspace({ getIsPermittedForVariantAndProperty: () => true }, undefined, {
            readOnlyGuard: { getIsPermittedForVariant: () => false },
        });

        const result = await adapter.applyValueChange(ctx, { path: "title", value: "New" });

        expect(result.success).toBe(true);
        expect(setPropertyValue).toHaveBeenCalled();
    });
});
