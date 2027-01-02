/**
 * What this tab is leaving. The server tells every tab of someone who loses access, the one they left from
 * included, which must not then report it as a removal.
 */
const EXPECTED_FOR_MS = 30000;
const leaving = new Map<string, number>();

export function uaiExpectLoss(id: string): void {
    leaving.set(id.toLowerCase(), Date.now() + EXPECTED_FOR_MS);
}

export function uaiCancelExpectedLoss(id: string): void {
    leaving.delete(id.toLowerCase());
}

/** True when the user just left the chat, or the project it is in. */
export function uaiIsLeaving(...ids: Array<string | undefined>): boolean {
    return ids.some((id) => id !== undefined && (leaving.get(id.toLowerCase()) ?? 0) > Date.now());
}
