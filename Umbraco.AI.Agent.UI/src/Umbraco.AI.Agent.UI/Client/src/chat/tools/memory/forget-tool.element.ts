import { customElement, state } from "@umbraco-cms/backoffice/external/lit";
import {
    readToolMemory,
    UaiMemoryNoteBase,
    type UaiMemoryNoteView,
    type UaiMemoryToolMemory,
} from "./memory-note.base.js";

interface ForgetResult {
    status?: string;
    memory?: unknown;
    reason?: string;
    /** Someone else's memory: the server says only that something happened. */
    private?: boolean;
}

/** The note the `forget` tool leaves in the chat: "Forgot: ..." with Undo while the memory can still come back. */
@customElement("uai-forget-tool")
export class UaiForgetToolElement extends UaiMemoryNoteBase {
    @state() private _restored = false;

    get #result(): ForgetResult | undefined {
        return this.result && typeof this.result === "object" ? (this.result as ForgetResult) : undefined;
    }

    protected override get toolMemory(): UaiMemoryToolMemory | undefined {
        if (this.#result?.private) return undefined;
        return this.#result?.status === "forgotten" ? readToolMemory(this.#result.memory) : undefined;
    }

    async #restore() {
        const memory = this.toolMemory;
        if (!memory) return;
        const restored = await this.run(() => this.repository.restore(memory.id));
        if (!restored) return;
        this._memory = restored;
        this._restored = true;
    }

    protected override buildView(): UaiMemoryNoteView {
        const t = (key: string) => this.localize.term(key);
        const original = this.toolMemory;

        if (this.#result?.private && this.#result.status === "forgotten") {
            return { variant: "muted", icon: "icon-trash", label: t("uaiMemoryNote_privateForgot") };
        }

        if (this.status === "error" && !this.#result?.status) {
            return { variant: "not-saved", icon: "icon-block", label: t("uaiMemoryNote_failed") };
        }

        if (!original) {
            const waiting = !this.#result?.status;
            return {
                variant: "muted",
                icon: "icon-trash",
                label: t(waiting ? "uaiMemoryNote_working" : "uaiMemoryNote_notFound"),
            };
        }

        const memory = this._memory ?? original;
        if (this._restored || (this._memory && this._memory.status.toLowerCase() === "active")) {
            return { variant: "default", icon: "icon-bookmark", label: t("uaiMemoryNote_restored"), text: memory.text };
        }

        // Purged after its 7 days: nothing to bring back.
        if (this._gone) {
            return { variant: "muted", icon: "icon-trash", label: t("uaiMemoryNote_removed"), text: memory.text };
        }

        // Once the memory has moved on, Undo can't bring it back.
        const canRestore = this.canChange && (!this._memory || this._memory.status.toLowerCase() === "forgotten");
        return {
            variant: "muted",
            icon: "icon-trash",
            label: t("uaiMemoryNote_forgot"),
            text: memory.text,
            buttons: canRestore ? [this.undoButton(() => this.#restore())] : [],
        };
    }
}

export default UaiForgetToolElement;

declare global {
    interface HTMLElementTagNameMap {
        "uai-forget-tool": UaiForgetToolElement;
    }
}
