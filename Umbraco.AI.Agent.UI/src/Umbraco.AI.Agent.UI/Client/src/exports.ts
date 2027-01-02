/**
 * Public API exports for @umbraco-ai/agent-ui.
 */

// Components
export { UaiChatElement } from "./chat/components/chat.element.js";
export { UaiChatMessageElement } from "./chat/components/message.element.js";
export { UaiChatInputElement } from "./chat/components/input.element.js";
export { UaiAgentStatusElement } from "./chat/components/agent-status.element.js";
export { UaiToolRendererElement } from "./chat/components/tool-renderer.element.js";
export { UaiAgentToolStatusElement } from "./chat/components/tool-status.element.js";
export { UaiVoiceButtonElement } from "./chat/components/voice-button.element.js";
export { UaiStarterPromptsElement } from "./chat/components/starter-prompts.element.js";

// Services
export { UaiToolRendererManager } from "./chat/services/tool-renderer.manager.js";
export { UaiFrontendToolManager } from "./chat/services/frontend-tool.manager.js";
export { UaiFrontendToolExecutor } from "./chat/services/frontend-tool.executor.js";
export { UaiRunController, type UaiRunControllerConfig, type UaiObservedRun } from "./chat/services/run.controller.js";
export {
    UaiClientOwnedConversationStrategy,
    type UaiConversationStrategy,
} from "./chat/services/conversation-strategy.js";
export { UaiHitlContext, UAI_HITL_CONTEXT } from "./chat/services/hitl.context.js";
export { UaiInterruptHandlerRegistry } from "./chat/services/interrupt-handler.registry.js";
export {
    UaiStarterPromptsController,
    type UaiStarterPromptAgentSource,
    type UaiStarterPromptsControllerConfig,
} from "./chat/services/starter-prompts.controller.js";

// Interrupt handlers
export { UaiToolExecutionHandler } from "./chat/services/handlers/tool-execution.handler.js";
export { UaiHitlInterruptHandler } from "./chat/services/handlers/hitl-interrupt.handler.js";
export { UaiDefaultInterruptHandler } from "./chat/services/handlers/default-interrupt.handler.js";

// Context
export { UAI_CHAT_CONTEXT, type UaiChatContextApi, type UaiStarterPromptEntry } from "./chat/context.js";
export { UAI_ENTITY_CONTEXT, type UaiEntityContextApi } from "./chat/entity-context.js";

// Extension types (for tool/approval authors)
export type { ManifestUaiAgentToolRenderer } from "./chat/extensions/uai-agent-tool-renderer.extension.js";
export type { ManifestUaiAgentFrontendTool } from "./chat/extensions/uai-agent-frontend-tool.extension.js";
export type { ManifestUaiAgentApprovalElement } from "./chat/extensions/uai-agent-approval-element.extension.js";
export type {
    UaiAgentToolApi,
    UaiAgentToolStatus,
    UaiAgentToolElementProps,
    UaiAgentToolElement,
} from "./chat/types/tool.types.js";
export type { UaiAgentToolApprovalConfig } from "./chat/types/tool.types.js";

// Interrupt types
export type { UaiInterruptHandler, UaiInterruptContext } from "./chat/services/interrupt.types.js";

// Types (re-exported from agent for convenience)
export type { UaiChatMessage, UaiToolCallInfo, UaiInterruptInfo, UaiAgentState } from "./chat/types/index.js";
export type {
    UaiInputContent,
    UaiTextInputContent,
    UaiImageInputContent,
    UaiAudioInputContent,
    UaiVideoInputContent,
    UaiDocumentInputContent,
    UaiInputContentSource,
    UaiInputContentDataSource,
    UaiInputContentUrlSource,
} from "./chat/types/index.js";
export { classifyContentKind } from "./chat/types/index.js";
export type { UaiAgentItem } from "./chat/types/index.js";
export type {
    UaiChatSender,
    UaiToolApproval,
    UaiApprovalAnswer,
    UaiQueuedMessage,
    UaiQueuedDraft,
    UaiObservedReply,
} from "./chat/types/index.js";

// Utils
export { safeParseJson } from "./chat/utils/json.js";
