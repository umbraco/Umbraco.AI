import { describe, expect, it } from "vitest";
import { Observable, of } from "@umbraco-cms/backoffice/external/rxjs";
import { getExistingCultures, readDocumentCultures } from "./existing-cultures.js";

describe("readDocumentCultures", () => {
    it("is undefined when the workspace has no variants", async () => {
        expect(await readDocumentCultures(undefined)).toBeUndefined();
    });

    it("is undefined when reading the variants fails", async () => {
        expect(await readDocumentCultures(new Observable<never>((s) => s.error(new Error("x"))))).toBeUndefined();
    });

    it("is undefined when no variant has a saved state (new document)", async () => {
        expect(await readDocumentCultures(of([{ name: "", culture: "en-US", state: null }]))).toBeUndefined();
    });

    it("keeps only saved variants", async () => {
        const info = await readDocumentCultures(
            of([
                { name: "Hem", culture: "sv-SE", state: "Published" },
                { name: "", culture: "en-US", state: "NotCreated" },
                { name: "Home", culture: "da-DK", state: null },
            ]),
        );
        expect(info?.existing).toEqual([{ culture: "sv-SE", name: "Hem" }]);
        expect(info?.variesByCulture).toBe(true);
    });

    it("lists a culture once when it has several segment variants", async () => {
        const info = await readDocumentCultures(
            of([
                { name: "Hem", culture: "sv-SE", state: "Draft" },
                { name: "Hem", culture: "sv-SE", state: "Draft" },
            ]),
        );
        expect(info?.existing).toEqual([{ culture: "sv-SE", name: "Hem" }]);
    });

    it("does not vary by culture for an invariant document", async () => {
        const info = await readDocumentCultures(of([{ name: "Home", culture: null, state: "Draft" }]));
        expect(info).toEqual({ variesByCulture: false, existing: [] });
    });
});

describe("getExistingCultures", () => {
    it("is empty when unknown", async () => {
        expect(await getExistingCultures(undefined)).toEqual([]);
    });
});
