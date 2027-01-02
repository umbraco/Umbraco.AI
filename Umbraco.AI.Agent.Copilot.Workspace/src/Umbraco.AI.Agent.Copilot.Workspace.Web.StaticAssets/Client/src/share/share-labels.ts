/** The lang key for the role a share's scope mode gives. An unknown mode claims no more than reading. */
export function uaiShareRoleKey(scopeMode: string): string {
    switch (scopeMode) {
        case "Collaborative":
            return "uaiCopilotWorkspace_shareRoleCollaborator";
        case "Snapshot":
            return "uaiCopilotWorkspace_shareRoleViewerSnapshot";
        default:
            return "uaiCopilotWorkspace_shareRoleViewer";
    }
}
