import type { UmbApi } from "@umbraco-cms/backoffice/extension-api";
import type { UmbControllerHostElement } from "@umbraco-cms/backoffice/controller-api";

/**
 * Tool execution API interface.
 * Implement this to create a tool that can be called by AI agents.
 *
 * Extends UmbApi so it can be used with ManifestApi and the extension registry.
 */
export interface UaiAgentToolApi extends UmbApi {
    /**
     * Execute the tool with the given arguments.
     * @param args The arguments passed by the AI agent
     * @returns The result to send back to the agent
     */
    execute(args: Record<string, unknown>): Promise<unknown>;
}

/**
 * Tool status values matching AG-UI events.
 */
export type UaiAgentToolStatus =
    | "pending" // TOOL_CALL_START received
    | "streaming" // TOOL_CALL_ARGS being received
    | "awaiting_approval" // HITL: Waiting for user approval
    | "executing" // Frontend tool executing (after TOOL_CALL_END)
    | "complete" // TOOL_CALL_RESULT received or frontend execution done
    | "error"; // Error occurred

/**
 * HITL approval configuration for frontend tools.
 *
 * When `approval` is specified on a frontend tool manifest, the tool will pause
 * before execution to show the default approval UI and wait for user response.
 *
 * @example
 * ```typescript
 * // Simplest - use default approval with localized defaults
 * approval: true
 *
 * // With custom config passed to the default approval element
 * approval: {
 *   config: {
 *     title: "Confirm Deletion",
 *     message: "Are you sure you want to delete this content?"
 *   }
 * }
 * ```
 */
export type UaiAgentToolApprovalConfig =
    | true
    | {
          /** Static config passed to the default approval element */
          config?: Record<string, unknown>;
      };

/**
 * Props interface for tool render elements.
 * All tool elements receive these standardized props.
 */
export interface UaiAgentToolElementProps {
    /** Arguments passed to the tool by the AI agent */
    args: Record<string, unknown>;
    /** Current execution status of the tool */
    status: UaiAgentToolStatus;
    /** Result from tool execution (when completed) */
    result?: unknown;
    /** The chat is read-only for this viewer (a recipient, or an archived chat). */
    readonly?: boolean;
}

/**
 * Base element type for tool render elements.
 */
export type UaiAgentToolElement = UmbControllerHostElement & UaiAgentToolElementProps;
