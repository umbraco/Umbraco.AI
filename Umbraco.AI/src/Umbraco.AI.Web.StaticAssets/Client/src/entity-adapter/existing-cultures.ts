import { firstValueFrom, type Observable } from "@umbraco-cms/backoffice/external/rxjs";

/** Loose shape of a document workspace's `variants` entries. */
export interface UaiWorkspaceVariantLike {
    name?: string;
    culture?: string | null;
    state?: string | null;
}

/** Which cultures a document has, as read from its workspace variants. */
export interface UaiDocumentCultureInfo {
    /** True when the document varies by culture (any variant carries a culture). */
    variesByCulture: boolean;
    /** Cultures the document has a saved version in. */
    existing: Array<{ culture: string; name: string | null }>;
}

/**
 * Reads which cultures a document has, from the workspace's `variants` observable.
 * Returns undefined when the workspace exposes no variants, none has a saved state, or reading fails, so callers can tell
 * "unknown" apart from "none saved".
 *
 * A variant exists only once saved: it has a culture and a state other than "NotCreated". The
 * editor's "not created" options, and a variant the workspace adds in memory the moment someone
 * types into a language the page lacks (no saved state), do not count.
 */
export async function readDocumentCultures(
    variants: Observable<UaiWorkspaceVariantLike[]> | undefined,
): Promise<UaiDocumentCultureInfo | undefined> {
    if (!variants) return undefined;
    try {
        const all = await firstValueFrom(variants);
        // No variant has a saved state: a new document (scaffold variants) or a workspace that doesn't
        // track state (e.g. culture-variant media). Nothing is known to exist, so report unknown.
        if (!all.some((v) => !!v.state)) return undefined;
        return {
            variesByCulture: all.some((v) => !!v.culture),
            // A segment-varying document has one variant per culture+segment, so dedupe by culture.
            existing: all
                .filter((v) => !!v.culture && !!v.state && v.state !== "NotCreated")
                .filter((v, i, saved) => saved.findIndex((o) => o.culture === v.culture) === i)
                .map((v) => ({ culture: v.culture as string, name: v.name ?? null })),
        };
    } catch {
        return undefined;
    }
}

/** The saved cultures of a document; empty for an invariant document or when unknown. */
export async function getExistingCultures(
    variants: Observable<UaiWorkspaceVariantLike[]> | undefined,
): Promise<Array<{ culture: string; name: string | null }>> {
    return (await readDocumentCultures(variants))?.existing ?? [];
}
