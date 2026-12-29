export const hubManifests: UmbExtensionManifest[] = [
    {
        type: "globalContext",
        alias: "Uai.CopilotWorkspace.GlobalContext.Hub",
        name: "Copilot Workspace Hub Context",
        api: () => import("./copilot-workspace-hub.context.js"),
    },
];
