import { safeParseJson, type UaiChatMessage, type UaiToolApproval, type UaiToolCallInfo } from "@umbraco-ai/agent-ui";
import type { MessageResponseModel } from "../api/types.gen.js";

/**
 * Shown for a restored tool call that never got a result (e.g. the run was stopped mid-call). Same
 * wording as the run controller's orphaned-tool-call repair (`#sanitizeOrphanedToolCalls`).
 */
export const UAI_RESTORED_RESULT_UNAVAILABLE = "Result unavailable (conversation was restored).";

/**
 * The parts of a persisted M.E.AI `ChatMessage` content item (`contentJson` is the serialized
 * `ChatMessage`, discriminated by `$type`) that the display needs.
 */
interface StoredContent {
    $type?: string;
    text?: string;
    // functionCall
    callId?: string;
    name?: string;
    arguments?: unknown;
    // functionResult
    result?: unknown;
    // toolApprovalRequest / toolApprovalResponse
    toolCall?: { callId?: string; name?: string; arguments?: unknown };
    approved?: boolean;
    // uri (a stored attachment)
    uri?: string;
    mediaType?: string;
    additionalProperties?: { filename?: string };
    // error
    message?: string;
    errorCode?: string;
}

/** Who is reading, to tell their own messages and approvals from others'. */
export interface UaiMessageViewer {
    currentUserKey?: string;
}

interface Segment {
    message: UaiChatMessage;
    calls: UaiToolCallInfo[];
}

/**
 * Maps persisted messages into the chat UI's `UaiChatMessage` shape for **display only**. This seeds
 * the thread when a conversation opens; it does NOT feed the model — on each turn the server supplies
 * the authoritative history from its durable store (the client transmits only the new turn).
 *
 * The result mirrors what a live run leaves behind, so a reopened conversation looks the same as it
 * did while it ran and tool renderers (including custom tool views) get the same inputs:
 * - assistant messages split the way the live run controller splits them: tool calls keep joining the
 *   current message (so a turn's chips sit together), and text that arrives after tool calls starts
 *   a new message. Stored rows are split per model call, so they're regrouped here rather than shown
 *   one row per message;
 * - each tool call's `arguments` / `result` are the JSON serialisation of the stored values, which is
 *   exactly what the live AG-UI stream sends (`AGUIEventEmitter` serialises the same objects);
 * - a hidden tool-role message after the assistant message for every tool call. The run controller
 *   repairs any tool call without one by appending a synthesized result, which would both show a
 *   bogus "unavailable" chip and shift the strategy's persisted-message count — so every call gets one.
 *
 * A user row takes the id it was sent with (`aguiMessageId`), so it matches what this tab or the queue
 * holds. A call still waiting for approval stays pending, and keeps its hidden tool row.
 *
 * Rows that can't be read as a stored `ChatMessage` fall back to their plain text.
 *
 * `agentNames` resolves a known assistant message's `agentId` to the agent's display name (built by
 * the caller from the agent list it already loads for the picker). An unset, null, or unresolvable
 * agent id leaves the display message's `agentName` unset — no name is shown.
 */
export function toDisplayMessages(
    messages: readonly MessageResponseModel[],
    agentNames: ReadonlyMap<string, string> = new Map(),
    viewer: UaiMessageViewer = {},
): UaiChatMessage[] {
    const display: UaiChatMessage[] = [];
    const deniedCallIds = new Set<string>();
    // Every call in the current user turn, by id — an approved call is stored twice (the approval
    // request, then the call itself) and a result can arrive in a later row than its call.
    let turnCalls = new Map<string, UaiToolCallInfo>();
    let segment: Segment | undefined;
    // Calls asked about, by id: the answer, and so the result, can come after other people's turns.
    const askedCalls = new Map<string, UaiToolCallInfo>();
    const shownCalls: Array<{ call: UaiToolCallInfo; toolMessage: UaiChatMessage }> = [];
    const approvals = new Map(
        messages.flatMap((stored) =>
            (stored.toolApprovals ?? []).map((approval) => [approval.toolCallId, approval] as const),
        ),
    );
    const isViewer = (userKey: string) => userKey.toLowerCase() === viewer.currentUserKey?.toLowerCase();

    const flushSegment = () => {
        if (!segment) return;
        const { message, calls } = segment;
        segment = undefined;

        const toolApprovals = calls.flatMap((call): UaiToolApproval[] => {
            const approval = approvals.get(call.id);
            if (!approval) return [];
            return [
                {
                    toolCallId: call.id,
                    status: approval.status as UaiToolApproval["status"],
                    cancelReason: (approval.cancelReason ?? undefined) as UaiToolApproval["cancelReason"],
                    userName: approval.userName ?? undefined,
                    isCurrentUser: isViewer(approval.userKey),
                    title: approval.title ?? undefined,
                    message: approval.message ?? undefined,
                    confirmPhrase: approval.confirmPhrase ?? undefined,
                },
            ];
        });

        if (!message.content.trim() && calls.length === 0) return;

        if (calls.length > 0) message.toolCalls = calls;
        if (toolApprovals.length > 0) message.toolApprovals = toolApprovals;
        display.push(message);
        for (const call of calls) {
            const toolMessage: UaiChatMessage = {
                id: `${message.id}:${call.id}`,
                role: "tool",
                content: "",
                toolCallId: call.id,
                timestamp: message.timestamp,
            };
            display.push(toolMessage);
            shownCalls.push({ call, toolMessage });
        }
    };

    const segmentFor = (id: string, timestamp: Date, agentName: string | undefined): Segment =>
        (segment ??= { message: { id, role: "assistant", content: "", timestamp, agentName }, calls: [] });

    // Text after tool calls starts a new message, as it does live.
    const textSegmentFor = (id: string, timestamp: Date, agentName: string | undefined): Segment => {
        if (segment && segment.calls.length > 0) flushSegment();
        return segmentFor(id, timestamp, agentName);
    };

    for (const stored of messages) {
        const { role } = stored;
        if (role !== "user" && role !== "assistant" && role !== "tool") continue;

        const timestamp = new Date(stored.dateCreated);
        const contents = readContents(stored);
        // Unknown or null ids, and ids not in the caller's agent list, leave this unset — no name is shown.
        const agentName = role === "assistant" && stored.agentId ? agentNames.get(stored.agentId) : undefined;

        if (role === "user") {
            for (const content of contents) {
                if (
                    content.$type === "toolApprovalResponse" &&
                    content.approved === false &&
                    content.toolCall?.callId
                ) {
                    deniedCallIds.add(content.toolCall.callId);
                }
            }

            const answeredCalls = contents.flatMap((c) =>
                c.$type === "toolApprovalResponse" ? (askedCalls.get(c.toolCall?.callId ?? "") ?? []) : [],
            );

            // An approval answer is stored as a user row with no text; it belongs to the turn it answers.
            const text = contents
                .filter((c) => c.$type === "text" && c.text)
                .map((c) => c.text)
                .join("");
            // A message of attachments alone is still one: the server counts it as the start of a turn.
            const answersApproval = contents.some((c) => c.$type === "toolApprovalResponse");
            if (!text.trim() && (answersApproval || contents.length === 0)) {
                // Asked about before other people's turns: what follows is not part of the last reply shown.
                if (answeredCalls.some((call) => !segment?.calls.includes(call))) flushSegment();
                answeredCalls.forEach((call) => turnCalls.set(call.id, call));
                continue;
            }

            flushSegment();
            turnCalls = new Map(answeredCalls.map((call) => [call.id, call]));
            const message: UaiChatMessage = {
                id: stored.aguiMessageId ?? stored.id,
                role: "user",
                content: text,
                timestamp,
            };
            // Only others are named; the chat shows the viewer's own messages without a sender.
            if (viewer.currentUserKey && stored.senderUserKey && !isViewer(stored.senderUserKey)) {
                message.sender = { name: stored.senderName ?? "", isCurrentUser: false };
            }
            const files = contents.filter((c) => c.$type === "uri" && c.uri);
            if (files.length) {
                message.contentParts = [
                    { type: "text", text },
                    ...files.map((file) => ({
                        type: "document" as const,
                        source: { type: "url" as const, value: file.uri!, mimeType: file.mediaType },
                        metadata: { filename: file.additionalProperties?.filename },
                    })),
                ];
            }
            display.push(message);
            continue;
        }

        for (const content of contents) {
            switch (content.$type) {
                case "text":
                    if (role === "assistant" && content.text) {
                        textSegmentFor(stored.id, timestamp, agentName).message.content += content.text;
                    }
                    break;
                case "functionCall":
                case "toolApprovalRequest": {
                    const call = newCall(turnCalls, content.$type === "functionCall" ? content : content.toolCall);
                    if (call) {
                        if (content.$type === "toolApprovalRequest") askedCalls.set(call.id, call);
                        segmentFor(stored.id, timestamp, agentName).calls.push(call);
                    }
                    break;
                }
                case "functionResult": {
                    const call = content.callId ? turnCalls.get(content.callId) : undefined;
                    if (call) {
                        call.result = JSON.stringify(content.result ?? null);
                        // A denied call keeps its error state, as it does live.
                        call.status = deniedCallIds.has(call.id) ? "error" : "completed";
                    }
                    break;
                }
                case "error":
                    textSegmentFor(stored.id, timestamp, agentName).message.content += formatProviderError(content);
                    break;
            }
        }
    }

    flushSegment();
    // Only now is it known which calls never got a result.
    for (const { call, toolMessage } of shownCalls) {
        if (call.result === undefined && approvals.get(call.id)?.status !== "Waiting") {
            call.result = UAI_RESTORED_RESULT_UNAVAILABLE;
            call.status = "error";
        }
        toolMessage.content = call.result ?? "";
    }
    return display;
}

/** The row's stored contents, or its plain text as a single text item when it isn't a stored ChatMessage. */
function readContents(stored: MessageResponseModel): StoredContent[] {
    const contents = safeParseJson<{ contents?: unknown } | null>(stored.contentJson)?.contents;
    if (Array.isArray(contents)) return contents as StoredContent[];
    return stored.contentText ? [{ $type: "text", text: stored.contentText }] : [];
}

/** A display entry for a stored call, or undefined when the call is incomplete or already shown this turn. */
function newCall(
    turnCalls: Map<string, UaiToolCallInfo>,
    stored: { callId?: string; name?: string; arguments?: unknown } | undefined,
): UaiToolCallInfo | undefined {
    // An approved call is stored twice (the approval request, then the call itself) — show it once.
    if (!stored?.callId || !stored.name || turnCalls.has(stored.callId)) return undefined;
    const call: UaiToolCallInfo = {
        id: stored.callId,
        name: stored.name,
        arguments: JSON.stringify(stored.arguments ?? {}),
        status: "pending",
    };
    turnCalls.set(stored.callId, call);
    return call;
}

/** Matches the inline text the live stream emits for provider errors (AGUIStreamingService.FormatProviderErrorForChat). */
function formatProviderError(content: StoredContent): string {
    const code = content.errorCode ? ` ${content.errorCode}` : "";
    return `\n\n[Provider error${code}: ${content.message || "(no message)"}]\n\n`;
}
