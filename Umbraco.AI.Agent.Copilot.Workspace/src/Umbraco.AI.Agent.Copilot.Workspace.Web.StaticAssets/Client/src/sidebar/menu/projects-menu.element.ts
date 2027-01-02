import { customElement, html, nothing, repeat, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UAI_COPILOT_WORKSPACE_SIDEBAR_CONTEXT } from "../sidebar.context.js";
import type { UaiSidebarProject } from "../../conversation/grouping.js";
import { UaiListHoldController } from "../../conversation/list-hold.controller.js";
import "../../project/tree-item.element.js";

/**
 * Menu element for the Projects sidebar group. Renders one collapsible project node per project from
 * the shared sidebar context, which owns what is expanded and loaded. Hidden when there are no projects
 * (group-not-empty condition on its sidebar app). Its sidebar app is a `menuWithEntityActions` whose header
 * hosts the + New project action.
 */
@customElement("uai-copilot-workspace-projects-menu")
export class UaiCopilotWorkspaceProjectsMenuElement extends UmbLitElement {
    @state() private _projects: UaiSidebarProject[] = [];
    @state() private _activePath?: string;

    #context?: typeof UAI_COPILOT_WORKSPACE_SIDEBAR_CONTEXT.TYPE;

    constructor() {
        super();
        const hold = new UaiListHoldController(this, () => this.#context?.applyOrder());
        let letGo: (() => void) | undefined;
        this.consumeContext(UAI_COPILOT_WORKSPACE_SIDEBAR_CONTEXT, (context) => {
            letGo?.();
            this.#context = context;
            letGo = context?.addHolder(() => hold.isHeld);
            this.observe(context?.projects, (projects) => (this._projects = projects ?? []));
            this.observe(context?.activePath, (path) => (this._activePath = path));
        });
    }

    override render() {
        if (this._projects.length === 0) return nothing;
        return repeat(
            this._projects,
            (p) => p.projectId,
            (p) => html`
                <uai-copilot-workspace-project-tree-item
                    .project=${p}
                    .activePath=${this._activePath}
                    ?open=${p.isOpen}
                    @toggle=${() => this.#context?.toggleProject(p.projectId)}
                    @load-more=${() => this.#context?.loadMore(p.projectId)}
                    @retry=${() => this.#context?.retry(p.projectId)}
                ></uai-copilot-workspace-project-tree-item>
            `,
        );
    }
}

export default UaiCopilotWorkspaceProjectsMenuElement;
