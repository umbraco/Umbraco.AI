import { UmbControllerBase } from "@umbraco-cms/backoffice/class-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import type { Observable } from "@umbraco-cms/backoffice/external/rxjs";

const MODAL_CLOSE_END_EVENT = "uui:modal-close-end";
const MODAL_TAG_NAMES = new Set(["UUI-MODAL-SIDEBAR", "UUI-MODAL-DIALOG"]);

export interface UaiCopilotModalHostEntity {
    workspaceContext: object;
}

interface UaiCopilotModalHostSource {
    detectedEntities$: Observable<UaiCopilotModalHostEntity[]>;
}

export function findModalElement(element: Element): HTMLElement | undefined {
    let node: Node | null = element;
    while (node) {
        if (node instanceof HTMLElement && MODAL_TAG_NAMES.has(node.tagName)) {
            return node;
        }
        node = node.parentNode ?? (node instanceof ShadowRoot ? node.host : null);
    }
    return undefined;
}

function getHostElement(workspaceContext: object): Element | undefined {
    const getter = (workspaceContext as { getHostElement?: () => Element | undefined }).getHostElement;
    return typeof getter === "function" ? getter.call(workspaceContext) : undefined;
}

export class UaiCopilotModalHostController extends UmbControllerBase {
    readonly #appRoot: ParentNode;
    readonly #elements: HTMLElement[];
    readonly #closeListeners = new Map<HTMLElement, () => void>();
    #entities: UaiCopilotModalHostEntity[] = [];
    #currentModal?: HTMLElement;

    constructor(host: UmbControllerHost, source: UaiCopilotModalHostSource, appRoot: ParentNode, elements: HTMLElement[]) {
        super(host);
        this.#appRoot = appRoot;
        this.#elements = elements;

        this.observe(source.detectedEntities$, (entities) => {
            this.#entities = entities;
            this.#update();
        });
    }

    #update() {
        for (const modal of [...this.#closeListeners.keys()]) {
            if (!modal.isConnected) this.#stopListeningForClose(modal);
        }

        const target = this.#findTarget();
        if (target === this.#currentModal) return;

        this.#currentModal = target;
        const parent = target ?? this.#appRoot;
        for (const element of this.#elements) {
            parent.appendChild(element);
        }

        if (target) {
            this.#listenForClose(target);
        }
    }

    #listenForClose(modal: HTMLElement) {
        if (this.#closeListeners.has(modal)) return;
        const listener = () => this.#onModalCloseEnd(modal);
        this.#closeListeners.set(modal, listener);
        modal.addEventListener(MODAL_CLOSE_END_EVENT, listener);
    }

    #stopListeningForClose(modal: HTMLElement) {
        const listener = this.#closeListeners.get(modal);
        if (!listener) return;
        modal.removeEventListener(MODAL_CLOSE_END_EVENT, listener);
        this.#closeListeners.delete(modal);
    }

    #onModalCloseEnd(modal: HTMLElement) {
        this.#stopListeningForClose(modal);
        if (modal === this.#currentModal) {
            this.#update();
        }
    }

    override destroy() {
        for (const modal of [...this.#closeListeners.keys()]) {
            this.#stopListeningForClose(modal);
        }
        super.destroy();
    }

    #isOpen(modal: HTMLElement): boolean {
        return modal.isConnected && !(modal as { isClosing?: boolean }).isClosing;
    }

    #findTarget(): HTMLElement | undefined {
        let top: HTMLElement | undefined;
        for (const entity of this.#entities) {
            const hostElement = getHostElement(entity.workspaceContext);
            const modal = hostElement ? findModalElement(hostElement) : undefined;
            if (!modal || !this.#isOpen(modal)) continue;
            if (!top || top.compareDocumentPosition(modal) & Node.DOCUMENT_POSITION_FOLLOWING) {
                top = modal;
            }
        }
        return top;
    }
}
