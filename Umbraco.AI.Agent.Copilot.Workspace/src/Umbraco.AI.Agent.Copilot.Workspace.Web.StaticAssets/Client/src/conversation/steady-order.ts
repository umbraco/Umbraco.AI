/**
 * How many rows past its page a list reads, so it can tell a row new ones pushed off the page from one that
 * has gone.
 */
export const UAI_STEADY_RESERVE = 50;

/**
 * Keeps a list from shifting under someone using it: rows already shown stay where they are (with their new
 * data), rows that have gone are dropped, and new ones are added at the end. `further` holds rows that still
 * belong to the list but are past its page: a shown one stays, and none are added.
 */
export function uaiSteadyOrder<T>(
    shown: readonly T[],
    fresh: readonly T[],
    key: (item: T) => string,
    further: readonly T[] = [],
): T[] {
    const latest = new Map(fresh.map((item) => [key(item), item]));
    const beyond = new Map(further.map((item) => [key(item), item]));
    const kept = shown.flatMap((item) => {
        const next = latest.get(key(item)) ?? beyond.get(key(item));
        latest.delete(key(item));
        return next ? [next] : [];
    });
    return [...kept, ...latest.values()];
}
