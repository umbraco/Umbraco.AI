import type { UaiPersonalContextSetModel } from "../types.js";

/**
 * Sends saves one at a time. A change made while a save is in flight replaces any change already
 * waiting, so the last one wins and no two PUTs overlap. When a save fails, anything waiting is
 * dropped and `onFailed` gets the last set the server accepted, so the caller can put its list back.
 */
export class UaiPersonalContextSaveQueue {
    #saved: UaiPersonalContextSetModel;
    #pending?: UaiPersonalContextSetModel;
    #running = false;
    readonly #save: (set: UaiPersonalContextSetModel) => Promise<void>;
    readonly #onFailed: (lastSaved: UaiPersonalContextSetModel) => void;

    constructor(
        saved: UaiPersonalContextSetModel,
        save: (set: UaiPersonalContextSetModel) => Promise<void>,
        onFailed: (lastSaved: UaiPersonalContextSetModel) => void,
    ) {
        this.#saved = saved;
        this.#save = save;
        this.#onFailed = onFailed;
    }

    enqueue(set: UaiPersonalContextSetModel): void {
        this.#pending = set;
        if (!this.#running) void this.#drain();
    }

    async #drain(): Promise<void> {
        this.#running = true;
        try {
            while (this.#pending) {
                const next = this.#pending;
                this.#pending = undefined;
                try {
                    await this.#save(next);
                    this.#saved = next;
                } catch {
                    this.#pending = undefined;
                    this.#onFailed(this.#saved);
                }
            }
        } finally {
            this.#running = false;
        }
    }
}
