import { afterEach, describe, expect, it, vi } from "vitest";
import { BehaviorSubject } from "@umbraco-cms/backoffice/external/rxjs";
import type { UmbController, UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import {
    UaiCopilotModalHostController,
    findModalElement,
    type UaiCopilotModalHostEntity,
} from "./copilot-modal-host.controller.js";

function createFakeHost(): UmbControllerHost {
    const controllers = new Set<UmbController>();
    return {
        hasUmbController: (controller) => controllers.has(controller),
        getUmbControllers: (filterMethod) => [...controllers].filter(filterMethod),
        addUmbController: (controller) => void controllers.add(controller),
        removeUmbControllerByAlias: () => {},
        removeUmbController: (controller) => void controllers.delete(controller),
        getHostElement: () => document.createElement("div"),
    };
}

function openModal(container: HTMLElement, tag = "uui-modal-sidebar") {
    const modal = document.createElement(tag);
    const inner = document.createElement("umb-workspace-element");
    modal.attachShadow({ mode: "open" }).appendChild(inner);
    container.appendChild(modal);
    return { modal, workspaceHost: inner };
}

function closeModal(modal: HTMLElement) {
    (modal as HTMLElement & { isClosing?: boolean }).isClosing = true;
    modal.dispatchEvent(new Event("uui:modal-close-end"));
}

function entity(key: string, hostElement: Element): UaiCopilotModalHostEntity {
    return { workspaceContext: { key, getHostElement: () => hostElement } };
}

function createHarness() {
    const appRoot = document.createElement("div");
    const modalContainer = document.createElement("div");
    const routedWorkspace = document.createElement("umb-workspace-element");
    appRoot.appendChild(routedWorkspace);
    document.body.append(appRoot, modalContainer);

    const fab = document.createElement("uai-copilot-fab");
    const sidebar = document.createElement("uai-copilot-sidebar");
    appRoot.append(fab, sidebar);

    const detectedEntities$ = new BehaviorSubject<UaiCopilotModalHostEntity[]>([entity("document:home", routedWorkspace)]);

    const controller = new UaiCopilotModalHostController(createFakeHost(), { detectedEntities$ }, appRoot, [fab, sidebar]);

    return { controller, appRoot, modalContainer, routedWorkspace, fab, sidebar, detectedEntities$ };
}

afterEach(() => {
    document.body.replaceChildren();
});

describe("findModalElement", () => {
    it("finds the enclosing modal across a shadow root", () => {
        const { modal, workspaceHost } = openModal(document.body);
        expect(findModalElement(workspaceHost)).toBe(modal);
    });

    it("returns undefined for an element outside any modal", () => {
        const routed = document.createElement("umb-workspace-element");
        document.body.appendChild(routed);
        expect(findModalElement(routed)).toBeUndefined();
    });

    it("does not treat the modal container as a modal", () => {
        const container = document.createElement("uui-modal-container");
        const inner = document.createElement("umb-workspace-element");
        container.attachShadow({ mode: "open" }).appendChild(inner);
        document.body.appendChild(container);
        expect(findModalElement(inner)).toBeUndefined();
    });
});

describe("UaiCopilotModalHostController", () => {
    it("keeps the button and sidebar on the app root when no modal hosts a detected entity", () => {
        const h = createHarness();
        expect(h.fab.parentNode).toBe(h.appRoot);
        expect(h.sidebar.parentNode).toBe(h.appRoot);
    });

    it("moves the button and sidebar into the modal that hosts a detected entity", () => {
        const h = createHarness();
        const { modal, workspaceHost } = openModal(h.modalContainer);

        h.detectedEntities$.next([entity("document:home", h.routedWorkspace), entity("goal:1", workspaceHost)]);

        expect(h.fab.parentNode).toBe(modal);
        expect(h.sidebar.parentNode).toBe(modal);
    });

    it("moves them back to the app root when that modal starts closing", () => {
        const h = createHarness();
        const { modal, workspaceHost } = openModal(h.modalContainer);
        h.detectedEntities$.next([entity("document:home", h.routedWorkspace), entity("goal:1", workspaceHost)]);

        closeModal(modal);

        expect(h.fab.parentNode).toBe(h.appRoot);
        expect(h.sidebar.parentNode).toBe(h.appRoot);
    });

    it("stays in the workspace modal when a modal without a detected entity opens on top", () => {
        const h = createHarness();
        const { modal, workspaceHost } = openModal(h.modalContainer);
        h.detectedEntities$.next([entity("goal:1", workspaceHost)]);

        openModal(h.modalContainer, "uui-modal-dialog");
        h.detectedEntities$.next([entity("goal:1", workspaceHost)]);

        expect(h.fab.parentNode).toBe(modal);
    });

    it("follows the top-most workspace modal and falls back to the one below when it closes", () => {
        const h = createHarness();
        const lower = openModal(h.modalContainer);
        const upper = openModal(h.modalContainer);
        h.detectedEntities$.next([entity("block:2", upper.workspaceHost), entity("goal:1", lower.workspaceHost)]);

        expect(h.fab.parentNode).toBe(upper.modal);

        closeModal(upper.modal);

        expect(h.fab.parentNode).toBe(lower.modal);
    });

    it("ignores a close from a modal below the current one", () => {
        const h = createHarness();
        const lower = openModal(h.modalContainer);
        h.detectedEntities$.next([entity("goal:1", lower.workspaceHost)]);
        const upper = openModal(h.modalContainer);
        h.detectedEntities$.next([entity("goal:1", lower.workspaceHost), entity("block:2", upper.workspaceHost)]);

        closeModal(lower.modal);
        expect(h.fab.parentNode).toBe(upper.modal);

        closeModal(upper.modal);
        expect(h.fab.parentNode).toBe(h.appRoot);
    });

    it("leaves a modal that is closing when the entities change before its close ends", () => {
        const h = createHarness();
        const { modal, workspaceHost } = openModal(h.modalContainer);
        h.detectedEntities$.next([entity("goal:1", workspaceHost)]);

        (modal as HTMLElement & { isClosing?: boolean }).isClosing = true;
        h.detectedEntities$.next([entity("document:home", h.routedWorkspace), entity("goal:1", workspaceHost)]);

        expect(h.fab.parentNode).toBe(h.appRoot);
    });

    it("leaves a modal that was removed without a close event", () => {
        const h = createHarness();
        const { modal, workspaceHost } = openModal(h.modalContainer);
        h.detectedEntities$.next([entity("goal:1", workspaceHost)]);

        const removeListener = vi.spyOn(modal, "removeEventListener");
        modal.remove();
        h.detectedEntities$.next([entity("document:home", h.routedWorkspace), entity("goal:1", workspaceHost)]);

        expect(h.fab.parentNode).toBe(h.appRoot);
        expect(removeListener).toHaveBeenCalledWith("uui:modal-close-end", expect.any(Function));
    });

    it("does not move the elements again after it is destroyed", () => {
        const h = createHarness();
        const { modal, workspaceHost } = openModal(h.modalContainer);
        h.detectedEntities$.next([entity("goal:1", workspaceHost)]);

        h.controller.destroy();
        h.fab.remove();
        h.sidebar.remove();
        closeModal(modal);

        expect(h.fab.parentNode).toBeNull();
        expect(h.sidebar.parentNode).toBeNull();
    });

});
