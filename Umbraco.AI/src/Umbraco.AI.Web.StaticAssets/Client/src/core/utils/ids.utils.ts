/**
 * Whether two id lists hold the same ids in the same order, ignoring case. Use as a Lit `hasChanged`
 * for array properties a parent rebuilds on every render (e.g. from a cloned workspace model), so a new
 * array with the same ids doesn't count as a change.
 */
export function sameIds(a: readonly string[] | undefined, b: readonly string[] | undefined): boolean {
    const x = a ?? [];
    const y = b ?? [];
    return x.length === y.length && x.every((id, i) => id.toLowerCase() === y[i].toLowerCase());
}

/** A Lit `hasChanged` for id-list properties: only a different set of ids is a change. */
export const idsChanged = (value?: readonly string[], oldValue?: readonly string[]) => !sameIds(value, oldValue);
