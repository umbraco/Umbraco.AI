import { describe, expect, it } from "vitest";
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
