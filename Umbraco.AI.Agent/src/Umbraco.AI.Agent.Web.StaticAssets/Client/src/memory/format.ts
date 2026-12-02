import { UmbApiError } from "@umbraco-cms/backoffice/resources";
import { escapeHTML } from "@umbraco-cms/backoffice/utils";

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

/** Whether a failed call was a 404: the memory is gone (purged, expired or not visible to the user). */
export function isMemoryNotFound(error: unknown): boolean {
    return UmbApiError.isUmbApiError(error) && error.status === 404;
}

/**
 * Makes user text safe to pass as HTML content to a dialog that localizes its content. Escapes markup,
 * and writes "#" as an entity so a `#word` in the text can't be read as a localization key.
 */
export function escapeForLocalizedHtml(text: string): string {
    return escapeHTML(text).replace(/#/g, "&#35;");
}
