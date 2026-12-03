import type { UmbRoutableWorkspaceContext } from "@umbraco-cms/backoffice/workspace";
import {
    UmbWorkspaceRouteManager,
    UmbSubmittableWorkspaceContextBase,
    UmbWorkspaceIsNewRedirectController,
    UmbWorkspaceIsNewRedirectControllerAlias,
} from "@umbraco-cms/backoffice/workspace";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbBasicState, UmbObjectState } from "@umbraco-cms/backoffice/observable-api";
import { UmbEntityContext } from "@umbraco-cms/backoffice/entity";
import { UmbValidationContext } from "@umbraco-cms/backoffice/validation";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import type { UaiCommand } from "@umbraco-ai/core";
import { UaiCommandStore, UAI_EMPTY_GUID, UaiEntityDeletedRedirectController } from "@umbraco-ai/core";
import { UaiAgentDetailRepository } from "../../repository/detail/agent-detail.repository.js";
import { UAI_AGENT_WORKSPACE_ALIAS, UAI_AGENT_ENTITY_TYPE } from "../../constants.js";
import type { UaiAgentDetailModel, UaiAgentType } from "../../types.js";
import { UaiAgentWorkspaceEditorElement } from "./agent-workspace-editor.element.js";
import { UAI_AGENT_ROOT_WORKSPACE_PATH } from "../agent-root/paths.js";
import { UaiAgentTemplateRepository } from "../../repository/template/index.js";
import { generateAgentAlias } from "./agent-alias.js";

/**
 * Workspace context for editing Agent entities (both standard and orchestrated).
 * Handles CRUD operations and state management.
 */
export class UaiAgentWorkspaceContext
    extends UmbSubmittableWorkspaceContextBase<UaiAgentDetailModel>
    implements UmbRoutableWorkspaceContext
{
    public readonly IS_AGENT_WORKSPACE_CONTEXT = true;
    readonly routes = new UmbWorkspaceRouteManager(this);

    #unique = new UmbBasicState<string | undefined>(undefined);
    readonly unique = this.#unique.asObservable();

    #model = new UmbObjectState<UaiAgentDetailModel | undefined>(undefined);
    readonly model = this.#model.asObservable();

    #repository: UaiAgentDetailRepository;
    #templateRepository = new UaiAgentTemplateRepository(this);
    #commandStore = new UaiCommandStore();
    #entityContext = new UmbEntityContext(this);
    #validationContext = new UmbValidationContext(this);

    // Expose validation context publicly so editor elements can register validators
    get validation() {
        return this.#validationContext;
    }

    constructor(host: UmbControllerHost) {
        super(host, UAI_AGENT_WORKSPACE_ALIAS);

        this.#repository = new UaiAgentDetailRepository(this);
        this.addValidationContext(this.#validationContext);

        this.#entityContext.setEntityType(UAI_AGENT_ENTITY_TYPE);
        this.observe(this.unique, (unique) => this.#entityContext.setUnique(unique ?? null));

        // Redirect to collection when entity is deleted
        new UaiEntityDeletedRedirectController(this, {
            getUnique: () => this.getUnique(),
            getEntityType: () => this.getEntityType(),
            collectionPath: UAI_AGENT_ROOT_WORKSPACE_PATH,
        });

        this.routes.setRoutes([
            {
                path: "create/template/:templateId",
                component: UaiAgentWorkspaceEditorElement,
                setup: async (_component, info) => {
                    await this.scaffoldFromTemplate(decodeURIComponent(info.match.params.templateId));
                    new UmbWorkspaceIsNewRedirectController(
                        this,
                        this,
                        this.getHostElement().shadowRoot!.querySelector("umb-router-slot")!,
                    );
                },
            },
            {
                path: "create/:agentType",
                component: UaiAgentWorkspaceEditorElement,
                setup: async (_component, info) => {
                    const agentType = (info.match.params.agentType as UaiAgentType) ?? "standard";
                    await this.scaffold(agentType);
                    new UmbWorkspaceIsNewRedirectController(
                        this,
                        this,
                        this.getHostElement().shadowRoot!.querySelector("umb-router-slot")!,
                    );
                },
            },
            {
                path: "edit/:unique",
                component: UaiAgentWorkspaceEditorElement,
                setup: (_component, info) => {
                    this.removeUmbControllerByAlias(UmbWorkspaceIsNewRedirectControllerAlias);
                    this.load(info.match.params.unique);
                },
            },
        ]);
    }

    protected resetState(): void {
        super.resetState();
        this.#unique.setValue(undefined);
        this.#model.setValue(undefined);
        this.#commandStore.reset();
    }

    /**
     * Creates a scaffold for a new agent.
     * @param agentType - The type of agent to create (from the route path parameter).
     */
    async scaffold(agentType: UaiAgentType = "standard") {
        this.resetState();

        const { data } = await this.#repository.createScaffold({ agentType });
        if (data) {
            this.#unique.setValue(UAI_EMPTY_GUID);
            this.#model.setValue(data);
            this.setIsNew(true);
        }
    }

    /**
     * Creates a scaffold for a new standard agent linked to a template. The name, description, alias and
     * surfaces start from the template; the template's own values are added when the agent runs.
     * @param templateId - The ID of the installed template.
     */
    async scaffoldFromTemplate(templateId: string) {
        this.resetState();

        const { data: template, error } = await this.#templateRepository.requestTemplate(templateId);
        if (!template) {
            // The template isn't installed (any more): start a plain agent instead, and say so. A failed
            // request already shows its own error, so only say "not installed" when the list loaded.
            const notifications = error ? undefined : await this.getContext(UMB_NOTIFICATION_CONTEXT);
            notifications?.peek("warning", {
                data: {
                    headline: "Template not installed",
                    message: `The template "${templateId}" isn't installed, so a standard agent was started instead.`,
                },
            });
            await this.scaffold("standard");
            return;
        }

        const { data } = await this.#repository.createScaffold({
            agentType: "standard",
            templateId: template.id,
            name: template.name,
            alias: generateAgentAlias(template.name),
            description: template.description ?? null,
            surfaceIds: [...template.defaultSurfaceIds],
        });
        if (data) {
            this.#unique.setValue(UAI_EMPTY_GUID);
            this.#model.setValue(data);
            this.setIsNew(true);
        }
    }

    /**
     * Loads an existing agent by ID.
     */
    async load(id: string) {
        this.resetState();
        const { data, asObservable } = await this.#repository.requestByUnique(id);

        if (asObservable) {
            this.observe(
                asObservable(),
                (model) => {
                    if (model) {
                        this.#unique.setValue(model.unique);
                        const newModel = structuredClone(model);
                        // Replay any pending commands
                        this.#commandStore.getAll().forEach((command) => command.execute(newModel));
                        this.#model.setValue(newModel);
                        this.setIsNew(false);
                    }
                },
                "_observeModel",
            );
        }

        return data;
    }

    /**
     * Reloads the current agent.
     */
    async reload() {
        const unique = this.#unique.getValue();
        if (unique) {
            await this.load(unique);
        }
    }

    /**
     * Handles a command to update the model.
     * Commands are tracked for replay after model refresh.
     */
    handleCommand(command: UaiCommand) {
        const currentValue = this.#model.getValue();
        if (currentValue) {
            const newValue = structuredClone(currentValue);
            command.execute(newValue);
            this.#model.setValue(newValue);
            this.#commandStore.add(command);
        }
    }

    getData(): UaiAgentDetailModel | undefined {
        return this.#model.getValue();
    }

    getUnique(): string | undefined {
        return this.#unique.getValue();
    }

    getEntityType(): string {
        return UAI_AGENT_ENTITY_TYPE;
    }

    /**
     * Saves the agent (create or update).
     */
    async submit() {
        const model = this.#model.getValue();
        if (!model) return;

        // Validate before submit
        try {
            await this.#validationContext.validate();
        } catch {
            // Validation failed - focus first invalid element
            this.#validationContext.focusFirstInvalidElement();
            return;
        }

        // Mute command store during submit
        this.#commandStore.mute();

        try {
            if (this.getIsNew()) {
                const { data, error } = await this.#repository.create(model);

                if (error) {
                    throw error;
                }

                if (data) {
                    this.#unique.setValue(data.unique);
                    this.#model.setValue(data);
                }
            } else {
                const { data, error } = await this.#repository.save(model);

                if (error) {
                    throw error;
                }

                if (data) {
                    this.#model.setValue(data);
                }
            }

            this.#commandStore.reset();
            this.setIsNew(false);
        } finally {
            this.#commandStore.unmute();
        }
    }
}

export { UaiAgentWorkspaceContext as api };
