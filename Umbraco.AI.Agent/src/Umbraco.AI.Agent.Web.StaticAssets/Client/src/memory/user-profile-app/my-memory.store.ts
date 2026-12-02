import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbObjectState } from "@umbraco-cms/backoffice/observable-api";
import { UaiMyMemoryServerDataSource } from "../repository/my-memory.server.data-source.js";
import type { UaiMemoryModel, UaiMyMemoryModel } from "../types.js";

/**
 * The signed-in user's memory for the profile modal, shared by the "Your AI" switch (a row in core's
 * box) and the memory table (the Agent package's own profile app), which are separate elements.
 * Both call {@link load} when they open; one request serves them both.
 */
export class UaiMyMemoryStore {
    #state = new UmbObjectState<UaiMyMemoryModel | undefined>(undefined);
    #loading?: Promise<{ error?: unknown }>;

    /** The user's memory, or undefined until it has loaded. */
    readonly model = this.#state.asObservable();

    /** Loads the memory, sharing a request already in flight. Resolves with the error when it fails. */
    load(host: UmbControllerHost): Promise<{ error?: unknown }> {
        this.#loading ??= new UaiMyMemoryServerDataSource(host).get().then(({ data, error }) => {
            this.#loading = undefined;
            if (data) this.#state.setValue(data);
            return { error };
        });
        return this.#loading;
    }

    /** Sets the personal switch at once and saves it; the old value comes back when the save fails. */
    async setAboutYouEnabled(host: UmbControllerHost, enabled: boolean): Promise<{ error?: unknown }> {
        const before = this.#state.getValue();
        if (!before) return {};
        this.#state.setValue({ ...before, aboutYouEnabled: enabled });
        const { error } = await new UaiMyMemoryServerDataSource(host).setAboutYouEnabled(enabled);
        if (error) {
            const current = this.#state.getValue();
            if (current) this.#state.setValue({ ...current, aboutYouEnabled: before.aboutYouEnabled });
        }
        return { error };
    }

    /** Keeps the shared copy in step with an edit the memory list applied itself. */
    replaceMemory(memory: UaiMemoryModel) {
        this.#mapMemories((list) => list.map((m) => (m.id === memory.id ? memory : m)));
    }

    /** Keeps the shared copy in step with a delete the memory list applied itself. */
    removeMemory(id: string) {
        this.#mapMemories((list) => list.filter((m) => m.id !== id));
    }

    #mapMemories(change: (list: UaiMemoryModel[]) => UaiMemoryModel[]) {
        const current = this.#state.getValue();
        if (!current) return;
        this.#state.setValue({
            ...current,
            aboutYou: change(current.aboutYou),
            agents: current.agents.map((agent) => ({ ...agent, memories: change(agent.memories) })),
        });
    }
}

export const myMemoryStore = new UaiMyMemoryStore();
