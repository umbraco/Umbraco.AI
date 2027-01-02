const STORAGE_EXPANDED = "uai-cw-expanded-projects";

/** The projects the user left expanded in the sidebar. */
export function uaiReadExpandedProjects(): Set<string> {
    try {
        const raw = localStorage.getItem(STORAGE_EXPANDED);
        return new Set(raw ? (JSON.parse(raw) as string[]) : []);
    } catch {
        return new Set();
    }
}

export function uaiWriteExpandedProjects(projects: Set<string>): void {
    try {
        localStorage.setItem(STORAGE_EXPANDED, JSON.stringify([...projects]));
    } catch {
        /* storage unavailable — in-session only */
    }
}
