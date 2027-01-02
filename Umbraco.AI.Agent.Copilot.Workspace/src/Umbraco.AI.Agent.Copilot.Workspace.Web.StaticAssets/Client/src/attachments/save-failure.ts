/** What `tryExecute` hands back for a failed request. */
interface UaiFailedRequest {
    status?: number;
    problemDetails?: { status?: number; title?: string | null; detail?: string | null };
}

/** The HTTP status of a failed request, if it got one. */
export function uaiErrorStatus(error: unknown): number | undefined {
    const failed = error as UaiFailedRequest | undefined;
    return failed?.problemDetails?.status ?? failed?.status;
}

/**
 * Whether the server refused the change itself: something can't be attached, or someone else's item would be
 * removed or changed. It doesn't say which.
 */
export function uaiIsRefused(error: unknown): boolean {
    return uaiErrorStatus(error) === 403;
}

/**
 * The notification for a refused or failed save.
 */
export function uaiSaveFailure(
    error: unknown,
    refusedKey: string,
    term: (key: string) => string,
): { headline?: string; message: string } {
    const failed = error as UaiFailedRequest | undefined;
    if (uaiIsRefused(error)) return { message: term(refusedKey) };
    const { title, detail } = failed?.problemDetails ?? {};
    return {
        headline: title ?? undefined,
        message: detail || term("uaiCopilotWorkspace_saveFailed"),
    };
}
