import { customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { formatMemoryExpiry } from "@umbraco-ai/agent";
import type { UaiMemoryMoveTargetModel } from "@umbraco-ai/agent";
import {
    readToolMemory,
    sameLayer,
    UaiMemoryNoteBase,
    type UaiMemoryNoteButton,
    type UaiMemoryNoteView,
    type UaiMemoryToolMemory,
} from "./memory-note.base.js";

interface RememberResult {
    status?: string;
    memory?: unknown;
    /** English, for the model. The note shows `reasonCode` through its translation files instead. */
    reason?: string;
    reasonCode?: string;
    /** Someone else's memory: the server says only that something happened. */
    private?: boolean;
    moveTarget?: UaiMemoryMoveTargetModel & { label?: string | null };
}

/** The note the `remember` tool leaves in the chat: saved, learned, updated, held or not saved. */
@customElement("uai-remember-tool")
export class UaiRememberToolElement extends UaiMemoryNoteBase {
    /** Set once Move finishes: the label of the layer it moved to, from the tool's move target. */
    @state() private _movedTo?: string;
    @state() private _removedAs?: "removed" | "discarded";

    get #result(): RememberResult | undefined {
        return this.result && typeof this.result === "object" ? (this.result as RememberResult) : undefined;
    }

    /**
     * A held memory's text is sent empty to someone who can't change it. Reading it would answer 404, which
     * must not show as removed.
     */
    get #isHiddenHeld(): boolean {
        return this.#result?.status === "held" && readToolMemory(this.#result.memory)?.text === "";
    }

    protected override get toolMemory(): UaiMemoryToolMemory | undefined {
        if (this.#result?.private || this.#isHiddenHeld) return undefined;
        const status = this.#result?.status;
        return status === "saved" || status === "held" ? readToolMemory(this.#result?.memory) : undefined;
    }

    async #move() {
        const target = this.#result?.moveTarget;
        const memory = this.toolMemory;
        if (!target || !memory) return;
        const moved = await this.run(() =>
            this.repository.move(memory.id, {
                spaceType: target.spaceType,
                spaceKey: target.spaceKey,
                agentId: target.agentId ?? null,
            }),
        );
        if (!moved) return;
        this._memory = moved;
        this._movedTo = this.targetLabel(target);
    }

    /** Undo and Discard both delete the memory; only the word on the note differs. */
    async #remove(how: "removed" | "discarded") {
        const memory = this.toolMemory;
        if (!memory) return;
        const done = await this.run(async () => {
            const { error } = await this.repository.delete(memory.id, { silent: true });
            return error ? { error } : { data: true };
        });
        if (done) this._removedAs = how;
    }

    async #keep() {
        const memory = this.toolMemory;
        if (!memory) return;
        const kept = await this.run(() => this.repository.keep(memory.id));
        if (kept) this._memory = kept;
    }

    protected override buildView(): UaiMemoryNoteView {
        const t = (key: string, ...args: unknown[]) => this.localize.term(key, ...args);
        const result = this.#result;
        const original = this.toolMemory;

        if (result?.private) {
            const saved = result.status !== "not_saved";
            return {
                variant: "muted",
                icon: saved ? "icon-bookmark" : "icon-block",
                label: t(saved ? "uaiMemoryNote_privateSaved" : "uaiMemoryNote_privateNotSaved"),
            };
        }

        if (this.status === "error" && !result?.status) {
            return { variant: "not-saved", icon: "icon-block", label: t("uaiMemoryNote_failed") };
        }

        if (
            !result ||
            !result.status ||
            this.status === "pending" ||
            this.status === "streaming" ||
            this.status === "executing"
        ) {
            return { variant: "muted", icon: "icon-bookmark", label: t("uaiMemoryNote_working") };
        }

        if (this.#isHiddenHeld) {
            return { variant: "muted", icon: "icon-alert", label: t("uaiMemoryNote_heldForOwner") };
        }

        if (result.status === "not_saved" || !original) {
            const reason = this.notSavedReason(
                result.reasonCode ?? (result.reason === "secret" ? "secret" : undefined),
            );
            return { variant: "not-saved", icon: "icon-block", label: t("uaiMemoryNote_notSaved"), text: reason };
        }

        // A read-only viewer can't read a held memory, so the stored result's text isn't shown: that would leak
        // it until the refresh answers 404, and then mislabel it Removed. Anyone who can still read it (an
        // archived chat's owner) has _memory and falls through to the normal note.
        if (this.readonly && result.status === "held" && !this._memory) {
            return { variant: "muted", icon: "icon-alert", label: t("uaiMemoryNote_heldForOwner") };
        }

        const memory = this._memory ?? original;
        const gone = this._gone || (this._memory ? !isLive(this._memory.status) : false);
        if (gone || this._removedAs) {
            return {
                variant: "muted",
                icon: "icon-trash",
                label: t(this._removedAs === "discarded" ? "uaiMemoryNote_discarded" : "uaiMemoryNote_removed"),
                text: original.text,
            };
        }

        const held = this._memory ? this._memory.status.toLowerCase() === "held" : result.status === "held";
        if (held) {
            return {
                variant: "held",
                icon: "icon-alert",
                label: t("uaiMemoryNote_held"),
                text: memory.text,
                detail: this.holdReasonText(memory.holdReason),
                buttons: this.canChange
                    ? [
                          { label: t("uaiMemoryNote_keep"), onClick: () => this.#keep() },
                          { label: t("general_discard"), onClick: () => this.#remove("discarded") },
                      ]
                    : [],
            };
        }

        // A reload has no Move click to remember, so a layer that differs from the one the tool saved to means it moved.
        const moved = !!this._movedTo || (!!this._memory && !sameLayer(this._memory, original));
        const layer = this._movedTo ?? this.layerLabel(memory.spaceType);
        const replaced = Array.isArray(this.args.replaces) ? this.args.replaces.length : 0;
        const lesson = (memory.kind ?? "").toLowerCase() === "lesson";
        const label = moved
            ? t("uaiMemoryNote_movedTo", layer)
            : replaced > 0
              ? t("uaiMemoryNote_updated", layer)
              : lesson
                ? t("uaiMemoryNote_learned")
                : t("uaiMemoryNote_savedTo", layer);

        const extras: string[] = [];
        const until = formatMemoryExpiry(memory.expiresAt);
        if (until) extras.push(t("uaiMemoryNote_until", until));
        if (replaced > 1) extras.push(t("uaiMemoryNote_merged", replaced));

        const buttons: UaiMemoryNoteButton[] = [];
        const target = result.moveTarget;
        if (target && !lesson && !this._movedTo && sameLayer(memory, original)) {
            buttons.push({ label: t("uaiMemoryNote_moveTo", this.targetLabel(target)), onClick: () => this.#move() });
        }
        buttons.push(this.undoButton(() => this.#remove("removed")));

        return {
            variant: "default",
            icon: "icon-bookmark",
            label,
            text: memory.text,
            extras,
            buttons: this.canChange ? buttons : [],
        };
    }
}

function isLive(status: string): boolean {
    const value = status.toLowerCase();
    return value === "active" || value === "held";
}

export default UaiRememberToolElement;

declare global {
    interface HTMLElementTagNameMap {
        "uai-remember-tool": UaiRememberToolElement;
    }
}
