import { UmbControllerHostMixin } from "@umbraco-cms/backoffice/controller-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";

/** The shape of CMS 18's UmbElementControllerHost, which CMS 17 does not ship. */
export interface UmbElementControllerHost extends UmbControllerHost {
    hostConnected(): void;
    hostDisconnected(): void;
    destroy(): void;
}

class ElementControllerHost extends UmbControllerHostMixin(class {}) {
    #element?: Element;

    constructor(element: Element) {
        super();
        this.#element = element;
    }

    getHostElement(): Element {
        return this.#element as Element;
    }

    destroy(): void {
        super.destroy();
        this.#element = undefined;
    }
}

/**
 * A controller host backed by a DOM element, for tests.
 * CMS 18 ships this as UmbElementControllerHost; CMS 17 does not, so it is mirrored here.
 */
export const UmbElementControllerHost: new (element: Element) => UmbElementControllerHost =
    ElementControllerHost as unknown as new (element: Element) => UmbElementControllerHost;
