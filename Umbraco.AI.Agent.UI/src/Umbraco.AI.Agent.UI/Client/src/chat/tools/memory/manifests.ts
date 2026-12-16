import type { ManifestUaiAgentToolRenderer } from "../../extensions/uai-agent-tool-renderer.extension.js";

const rememberRendererManifest: ManifestUaiAgentToolRenderer = {
    type: "uaiAgentToolRenderer",
    alias: "Uai.AgentToolRenderer.Remember",
    name: "Remember Tool Renderer",
    element: () => import("./remember-tool.element.js"),
    meta: { toolName: "remember", icon: "icon-bookmark" },
};

const forgetRendererManifest: ManifestUaiAgentToolRenderer = {
    type: "uaiAgentToolRenderer",
    alias: "Uai.AgentToolRenderer.Forget",
    name: "Forget Tool Renderer",
    element: () => import("./forget-tool.element.js"),
    meta: { toolName: "forget", icon: "icon-trash" },
};

export const manifests = [rememberRendererManifest, forgetRendererManifest];
