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

const DAY_MS = 24 * 60 * 60 * 1000;

/** Parses an ISO date-time as UTC when it carries no offset (a bare `new Date` would read it as local time). */
function parseUtc(iso: string): Date {
    const hasOffset = /(Z|[+-]\d{2}:?\d{2})$/i.test(iso);
    return new Date(iso.includes("T") && !hasOffset ? `${iso}Z` : iso);
}

/**
 * The last day a memory applies, as YYYY-MM-DD, from its stored expiry. The server stores the start of the
 * day after the date the user chose (an exclusive end), so the day shown is one day earlier. UTC math only.
 */
export function toDateInputValue(iso: string | null | undefined): string {
    if (!iso) return "";
    const end = parseUtc(iso);
    if (Number.isNaN(end.getTime())) return "";
    return new Date(end.getTime() - DAY_MS).toISOString().slice(0, 10);
}

/** The stored expiry (the start of the day after the chosen date, UTC) for a YYYY-MM-DD value, or null when empty. */
export function fromDateInputValue(value: string): string | null {
    if (!value) return null;
    const day = new Date(`${value}T00:00:00Z`);
    if (Number.isNaN(day.getTime())) return null;
    return new Date(day.getTime() + DAY_MS).toISOString().replace(".000Z", "Z");
}

/** The last day a memory applies as DD-MM-YYYY, from its stored expiry. */
export function formatMemoryExpiry(iso: string | null | undefined): string {
    const day = toDateInputValue(iso);
    return day ? `${day.slice(8, 10)}-${day.slice(5, 7)}-${day.slice(0, 4)}` : "";
}

// The memory API's operation statuses (problem details `operationStatus`, the C# enum name), lower-cased.
const MEMORY_ERROR_KEYS: Record<string, string> = {
    cancelled: "uaiMemory_errorCancelled",
    emptytext: "uaiMemory_errorEmptyText",
    texttoolong: "uaiMemory_errorTextTooLong",
    full: "uaiMemory_errorFull",
    lessoninaboutyou: "uaiMemory_errorLessonInPersonal",
    aboutyounotallowed: "uaiMemory_errorPersonalNotAllowed",
    memoryheld: "uaiMemory_errorMemoryHeld",
    invalidreplaces: "uaiMemory_errorInvalidReplaces",
    invalidspace: "uaiMemory_errorInvalidSpace",
    preferencenotsaved: "uaiMemory_errorPreferenceNotSaved",
    secretrefused: "uaiMemory_errorSecret",
    saverefused: "uaiMemory_errorSaveRefused",
    agentmemoryoff: "uaiMemory_errorAgentMemoryOff",
};

/**
 * The localization key for why a memory call failed, from the server's operation status, so the wording
 * is translated here and not the server's English. A call with no known status gets `fallbackKey`.
 */
export function memoryErrorKey(error: unknown, fallbackKey: string): string {
    if (!error || !UmbApiError.isUmbApiError(error)) return fallbackKey;
    if (error.status === 404) return "uaiMemory_errorNotFound";
    const status = error.problemDetails?.operationStatus?.toLowerCase();
    return (status && MEMORY_ERROR_KEYS[status]) || fallbackKey;
}

/** The localization key for why the server held a memory, or undefined for a reason this version doesn't know. */
export function memoryHoldReasonKey(reason?: string | null): string | undefined {
    switch (reason) {
        case "echoes-content":
            return "uaiMemory_holdEchoesContent";
        case "instruction-like":
            return "uaiMemory_holdInstructionLike";
        case "shared-after-content":
            return "uaiMemory_holdSharedAfterContent";
        case "personal-in-shared":
            return "uaiMemory_holdPersonalInShared";
        default:
            return undefined;
    }
}

/** Whether a failed call was a 404: the memory is gone (purged, expired or not visible to the user). */
export function isMemoryNotFound(error: unknown): boolean {
    return UmbApiError.isUmbApiError(error) && error.status === 404;
}

/** Whether a failed Keep or move was refused because the layer already holds its maximum number of memories. */
export function isMemoryLayerFull(error: unknown): boolean {
    return UmbApiError.isUmbApiError(error) && error.status === 400 && error.problemDetails.title === "Layer full";
}

/**
 * Makes user text safe to pass as HTML content to a dialog that localizes its content. Escapes markup,
 * and writes "#" as an entity so a `#word` in the text can't be read as a localization key.
 */
export function escapeForLocalizedHtml(text: string): string {
    return escapeHTML(text).replace(/#/g, "&#35;");
}
