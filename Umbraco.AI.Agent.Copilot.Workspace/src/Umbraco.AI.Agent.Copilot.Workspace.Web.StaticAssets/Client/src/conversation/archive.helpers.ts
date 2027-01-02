/** Whether a project the user can reach has anyone else in it. */
export function uaiIsSharedProject(project: { access?: string; hasActiveShares?: boolean }): boolean {
    return (project.access !== undefined && project.access !== "Owner") || !!project.hasActiveShares;
}

/**
 * Whether anyone but the user can see the chat, so that archiving it "for everyone" means something.
 * `isSharedProject` is undefined when the chat's project couldn't be read, which counts as shared.
 */
export function uaiOthersCanSee(
    chat: { access?: string; hasActiveShares?: boolean; isStandingIn?: boolean; projectId?: string | null },
    isSharedProject: boolean | undefined,
): boolean {
    if (chat.access !== "Owner" || chat.hasActiveShares || chat.isStandingIn) return true;
    return !!chat.projectId && (isSharedProject ?? true);
}
