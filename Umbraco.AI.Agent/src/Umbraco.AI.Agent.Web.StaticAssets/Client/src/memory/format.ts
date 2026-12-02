import { UmbApiError } from "@umbraco-cms/backoffice/resources";

/** Formats an ISO date as DD-MM-YYYY (UTC, so a date picked in the edit dialog reads back the same). */
export function formatMemoryDate(iso: string | null | undefined): string {
    if (!iso) return "";
    const date = new Date(iso);
    if (Number.isNaN(date.getTime())) return "";
    const pad = (n: number) => String(n).padStart(2, "0");
    return `${pad(date.getUTCDate())}-${pad(date.getUTCMonth() + 1)}-${date.getUTCFullYear()}`;
}

/** The value for a date input (YYYY-MM-DD) from an ISO date. */
export function toDateInputValue(iso: string | null | undefined): string {
    return iso ? iso.slice(0, 10) : "";
}

/** The ISO date (midnight UTC) for a date input value, or null when it is empty. */
export function fromDateInputValue(value: string): string | null {
    return value ? `${value}T00:00:00Z` : null;
}

/** The server's explanation from a failed call (its problem detail), when it sent one. */
export function getProblemMessage(error: unknown): string | undefined {
    if (error && UmbApiError.isUmbApiError(error)) {
        return error.problemDetails.detail ?? error.problemDetails.title ?? error.message;
    }
    return error instanceof Error ? error.message : undefined;
}
