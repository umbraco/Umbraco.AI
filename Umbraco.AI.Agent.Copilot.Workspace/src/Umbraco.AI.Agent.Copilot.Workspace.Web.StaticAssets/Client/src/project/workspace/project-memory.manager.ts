import { UmbControllerBase } from "@umbraco-cms/backoffice/class-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbArrayState, UmbBasicState } from "@umbraco-cms/backoffice/observable-api";
import type { UmbHintController } from "@umbraco-cms/backoffice/hint";
import { UaiMemoryRepository, type UaiMemoryModel } from "@umbraco-ai/agent";
import { UAI_PROJECT_MEMORY_SPACE_TYPE, UAI_PROJECT_MEMORY_VIEW_ALIAS } from "../../constants.js";
import { uaiCountHeld } from "./project-memory.helpers.js";

const HELD_HINT = "uai-project-memory-held";

/** What the Memory view can show: still loading, the rows, or "not yours to see" (the server answered 404 or failed). */
export type UaiProjectMemoryStatus = "loading" | "ready" | "unavailable";

/**
 * Holds one project's memories for the project workspace and keeps the Memory tab's badge (a hint on the
 * view alias) at the number of held ones. It lives on the workspace, not the view, so the badge shows
 * before the tab is opened.
 */
export class UaiProjectMemoryManager extends UmbControllerBase {
    #repository: UaiMemoryRepository;
    #hints: UmbHintController;
    #memories = new UmbArrayState<UaiMemoryModel>([], (x) => x.id);
    #status = new UmbBasicState<UaiProjectMemoryStatus>("loading");
    #loadId = 0;

    readonly memories = this.#memories.asObservable();
    readonly status = this.#status.asObservable();

    constructor(host: UmbControllerHost, hints: UmbHintController) {
        super(host);
        this.#repository = new UaiMemoryRepository(host);
        this.#hints = hints;
    }

    /** Loads the memories of a saved project. A newer call wins over one still in flight. */
    async load(projectId: string): Promise<void> {
        const loadId = ++this.#loadId;
        this.#status.setValue("loading");
        // A reload follows a change of role, so the old rows and held count go at once.
        this.#setMemories([]);
        const { data, error } = await this.#repository.getBySpace(UAI_PROJECT_MEMORY_SPACE_TYPE, projectId);
        if (loadId !== this.#loadId) return;
        if (error || !data) {
            this.#setMemories([]);
            this.#status.setValue("unavailable");
            return;
        }
        this.#setMemories(data);
        this.#status.setValue("ready");
    }

    /** A project that isn't saved yet has no memories. */
    clear(): void {
        this.#loadId++;
        this.#setMemories([]);
        this.#status.setValue("ready");
    }

    /** Applies a change the list made (edit or keep). */
    replace(memory: UaiMemoryModel): void {
        this.#setMemories(this.#memories.getValue().map((m) => (m.id === memory.id ? memory : m)));
    }

    /** Applies a delete the list made. */
    remove(id: string): void {
        this.#setMemories(this.#memories.getValue().filter((m) => m.id !== id));
    }

    #setMemories(memories: UaiMemoryModel[]): void {
        this.#memories.setValue(memories);
        const held = uaiCountHeld(memories);
        if (held === 0) {
            this.#hints.removeOne(HELD_HINT);
            return;
        }
        this.#hints.addOne({
            unique: HELD_HINT,
            path: [UAI_PROJECT_MEMORY_VIEW_ALIAS],
            text: String(held),
            color: "invalid",
            weight: 100,
        });
    }

    override destroy(): void {
        this.#hints.removeOne(HELD_HINT);
        super.destroy();
    }
}
