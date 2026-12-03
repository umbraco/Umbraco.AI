/**
 * Generates an agent alias from a name: lower case, with each run of other characters replaced by a hyphen.
 * @param name - The agent name.
 * @returns The alias.
 */
export function generateAgentAlias(name: string): string {
    return name
        .toLowerCase()
        .replace(/[^a-z0-9]+/g, "-")
        .replace(/^-|-$/g, "");
}
