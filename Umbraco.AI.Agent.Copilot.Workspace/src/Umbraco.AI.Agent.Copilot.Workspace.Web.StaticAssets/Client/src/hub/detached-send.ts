import { UaiAgentClient, UaiHttpAgent } from "@umbraco-ai/agent";
import { StreamService } from "../api/sdk.gen.js";
import type { UaiQueueItem, UaiQueueOptions } from "./collaborative-queue.controller.js";

/**
 * Sends a queued message of a chat that isn't open. The stream is read to its end, because the server stops a
 * run whose caller goes away, and then dropped: opening the chat reads the stored messages. No frontend tools
 * are offered, and an approval the run asks for waits in the chat.
 */
export function uaiSendDetached(
    conversationId: string,
    item: UaiQueueItem,
): ReturnType<UaiQueueOptions["sendDetached"]> {
    return new Promise((resolve) => {
        // Whether the server answered with anything, so it has the message.
        let started = false;
        const transport = new UaiHttpAgent({
            agentId: `conversation:${conversationId}`,
            runner: async (body, signal, requestOptions) => {
                const result = await StreamService.streamAgentAGUI({
                    path: { id: conversationId },
                    body: body as never,
                    signal,
                    ...requestOptions,
                });
                const stream = (async function* () {
                    for await (const event of result.stream as AsyncIterable<unknown>) {
                        started = true;
                        yield event;
                    }
                })();
                return { stream };
            },
        });
        const client = new UaiAgentClient(transport, {
            onRunFinished: (event) => resolve({ outcome: event.outcome === "error" ? "replyFailed" : "sent" }),
            onError: (error) => {
                const status = (error as { status?: number }).status;
                if (status === 409) resolve({ outcome: "busy" });
                else resolve({ outcome: status === undefined && started ? "replyFailed" : "failed" });
            },
        });
        client.sendMessage([
            {
                id: item.id,
                role: "user",
                content: item.content,
                contentParts: item.contentParts,
                timestamp: new Date(),
            },
        ]);
    });
}
