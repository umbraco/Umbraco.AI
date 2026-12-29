import { UmbControllerBase } from "@umbraco-cms/backoffice/class-api";
import type { UmbControllerHostElement } from "@umbraco-cms/backoffice/controller-api";

/** Says whether someone is using a list, by pointer or focus, and when they stop. */
export class UaiListHoldController extends UmbControllerBase {
    #element: HTMLElement;
    #onRelease: () => void;
    #pointerIn = false;

    constructor(host: UmbControllerHostElement, onRelease: () => void) {
        super(host);
        this.#element = host.getHostElement() as HTMLElement;
        this.#onRelease = onRelease;
        this.#element.addEventListener("pointerenter", this.#onPointerEnter);
        this.#element.addEventListener("pointerleave", this.#onPointerLeave);
        this.#element.addEventListener("focusout", this.#released);
    }

    /** Focus is asked for each time, as removing the focused row says nothing. */
    get isHeld(): boolean {
        return this.#pointerIn || this.#hasFocus();
    }

    // Down through the shadow roots, as the document only names the outermost host.
    #hasFocus(): boolean {
        let active = document.activeElement;
        while (active) {
            if (this.#element === active || this.#element.contains(active)) return true;
            active = active.shadowRoot?.activeElement ?? null;
        }
        return false;
    }

    #onPointerEnter = () => {
        this.#pointerIn = true;
    };

    #onPointerLeave = () => {
        this.#pointerIn = false;
        this.#released();
    };

    // After the event, so focus has arrived wherever it is going.
    #released = () => {
        setTimeout(() => {
            if (!this.isHeld) this.#onRelease();
        });
    };

    override hostDisconnected(): void {
        this.#pointerIn = false;
    }

    override destroy(): void {
        this.#element.removeEventListener("pointerenter", this.#onPointerEnter);
        this.#element.removeEventListener("pointerleave", this.#onPointerLeave);
        this.#element.removeEventListener("focusout", this.#released);
        super.destroy();
    }
}
