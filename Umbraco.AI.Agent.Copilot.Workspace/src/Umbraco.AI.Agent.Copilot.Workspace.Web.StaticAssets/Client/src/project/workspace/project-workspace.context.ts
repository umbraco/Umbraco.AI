import { UmbSubmittableWorkspaceContextBase } from "@umbraco-cms/backoffice/workspace";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbBasicState, UmbObjectState } from "@umbraco-cms/backoffice/observable-api";
import { UmbEntityContext } from "@umbraco-cms/backoffice/entity";
import { UmbValidationContext } from "@umbraco-cms/backoffice/validation";
import { UaiCommandStore, type UaiCommand } from "@umbraco-ai/core";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import { UmbLocalizationController } from "@umbraco-cms/backoffice/localization-api";
import {
    uaiCanAddAttachments,
    uaiMergeAttachments,
    uaiSameAttachments,
    uaiToResourceRequest,
} from "../../attachments/attachments.helpers.js";
import { uaiErrorStatus, uaiIsRefused, uaiSaveFailure } from "../../attachments/save-failure.js";
import { UaiProjectMemoryManager } from "./project-memory.manager.js";
import { UaiProjectRepository } from "../repository/project.repository.js";
import { UAI_COPILOT_WORKSPACE_HUB_CONTEXT } from "../../hub/copilot-workspace-hub.context.js";
import { uaiSameKey, type UaiHubEvent } from "../../hub/hub.types.js";
import { UaiAccessChangedController } from "../../share/leave/access-changed.controller.js";
import { uaiIsLeaving } from "../../share/leave/leaving.js";
import {
    copilotWorkspaceProjectPath,
    navigateToWorkspacePath,
    UAI_COPILOT_WORKSPACE_SECTION_PATH,
} from "../../paths.js";
import { UAI_PROJECT_WORKSPACE_ALIAS, UAI_PROJECT_ENTITY_TYPE } from "../../constants.js";
import {
    createProjectScaffold,
    toProjectDetailModel,
    toProjectRequestModel,
    UAI_EMPTY_GUID,
    type UaiProjectDetailModel,
} from "../types.js";

/**
 * Workspace context for creating/editing a project. Mirrors the core Context workspace (submittable
 * base + command store + validation + entity context) but is driven by the section shell's router
 * (it exposes `scaffold()`/`load(id)` for the shell to call) rather than the CMS workspace
 * route-manager, and reuses the reactive `UaiProjectRepository` so a successful save also updates the
 * sidebar tree via the shared entity-action bus.
 */
export class UaiProjectWorkspaceContext extends UmbSubmittableWorkspaceContextBase<UaiProjectDetailModel> {
    #unique = new UmbBasicState<string | undefined>(undefined);
    readonly unique = this.#unique.asObservable();

    #model = new UmbObjectState<UaiProjectDetailModel | undefined>(undefined);
    readonly model = this.#model.asObservable();

    #repository = new UaiProjectRepository(this);
    #commandStore = new UaiCommandStore();
    #entityContext = new UmbEntityContext(this);
    #localize = new UmbLocalizationController(this);
    #notificationContext?: typeof UMB_NOTIFICATION_CONTEXT.TYPE;
    /** The project as last read or saved, to tell what the user changed. */
    #saved?: UaiProjectDetailModel;
    /** The newest refresh wins. */
    #refreshToken = 0;
    /** Every save so far, to tell that one happened while a refresh was reading. */
    #saveCount = 0;
    #saving = false;
    /** A change arrived while a save was in flight. */
    #refreshPending = false;
    #hubConnected?: boolean;

    /** The project's memories, and the held count on the Memory tab. */
    readonly memory = new UaiProjectMemoryManager(this, this.view.hints);
    #validationContext: UmbValidationContext;

    /** Default project name, injected by the shell (localized) for the create scaffold. */
    defaultName = "Untitled project";

    get validation() {
        return this.#validationContext;
    }

    constructor(host: UmbControllerHost) {
        super(host, UAI_PROJECT_WORKSPACE_ALIAS);
        this.#validationContext = new UmbValidationContext(this);
        this.addValidationContext(this.#validationContext);
        this.consumeContext(UMB_NOTIFICATION_CONTEXT, (context) => (this.#notificationContext = context));

        this.#entityContext.setEntityType(UAI_PROJECT_ENTITY_TYPE);
        this.observe(this.unique, (unique) => this.#entityContext.setUnique(unique ?? null));
        this.#followChanges();
    }

    // Someone else can change the project, or who may use it, while it is open.
    #followChanges(): void {
        new UaiAccessChangedController(
            this,
            "project",
            () => this.getUnique(),
            () => void this.refresh(),
        );
        this.consumeContext(UAI_COPILOT_WORKSPACE_HUB_CONTEXT, (hub) => {
            this.observe(hub?.connection.events$, (event) => this.#onHubEvent(event), "uaiProjectHubEvents");
            this.observe(
                hub?.connection.connected$,
                (connected) => {
                    // Changes made while the hub was away never arrived.
                    const reconnected = this.#hubConnected === false && connected === true;
                    this.#hubConnected = connected;
                    if (reconnected) void this.refresh();
                },
                "uaiProjectHubConnected",
            );
        });
    }

    // Changes of members are the access controller's to hear.
    #onHubEvent(event?: UaiHubEvent): void {
        const about =
            (event?.type === "projectChanged" && event.change !== "members" && event.change !== "conversationAdded") ||
            event?.type === "accessRemoved";
        if (about && uaiSameKey(event.projectId, this.getUnique())) void this.refresh();
    }

    /**
     * Reads the open project again and shows what changed, keeping what the user hasn't saved yet and may
     * still save. Says so and leaves when they can no longer open it.
     */
    async refresh(): Promise<void> {
        const id = this.#saved?.unique;
        if (!id || this.#model.getValue()?.unique !== id) return;
        if (this.#saving) {
            this.#refreshPending = true;
            return;
        }

        const token = ++this.#refreshToken;
        const saves = this.#saveCount;
        const { data, error } = await this.#repository.requestById(id, { disableNotifications: true });
        const current = this.#model.getValue();
        if (token !== this.#refreshToken || current?.unique !== id) return;
        if (saves !== this.#saveCount) return this.refresh();
        if (!data) {
            // Only a definite "not found" counts; a failed request says nothing about access.
            if (uaiErrorStatus(error) === 404) this.#lost(id);
            return;
        }

        const before = this.#saved!;
        const server = toProjectDetailModel(data);
        const isOwner = server.access === "Owner";
        const pick = <K extends "name" | "description" | "instructions">(key: K) =>
            isOwner && current[key] !== before[key] ? current[key] : server[key];
        this.#saved = server;
        this.#model.setValue({
            ...server,
            name: pick("name"),
            description: pick("description"),
            instructions: pick("instructions"),
            ...(uaiCanAddAttachments(server.access) ? uaiMergeAttachments(before, current, server) : {}),
        });
        // Which memories show, and which can be changed, follows the role.
        if (server.access !== before.access) void this.memory.load(id);
    }

    #lost(id: string): void {
        // An answer can come after the user has gone elsewhere.
        if (!window.location.pathname.includes(copilotWorkspaceProjectPath(id))) return;
        // Someone who left or deleted it has been told so already.
        if (!uaiIsLeaving(id)) {
            this.#notificationContext?.peek("warning", {
                data: { message: this.#localize.term("uaiCopilotWorkspace_accessRemoved") },
            });
        }
        navigateToWorkspacePath(UAI_COPILOT_WORKSPACE_SECTION_PATH);
    }

    protected override resetState(): void {
        super.resetState();
        this.#unique.setValue(undefined);
        this.#model.setValue(undefined);
        this.#saved = undefined;
        this.#commandStore.reset();
        this.memory.clear();
    }

    /** Scaffolds a new (unsaved) project. */
    scaffold(): void {
        this.resetState();
        this.#unique.setValue(UAI_EMPTY_GUID);
        this.#model.setValue(createProjectScaffold(this.defaultName));
        this.setIsNew(true);
    }

    /** Loads an existing project by id. */
    async load(id: string): Promise<void> {
        this.resetState();
        const { data } = await this.#repository.requestById(id);
        if (!data) return;
        this.#unique.setValue(data.id);
        this.#saved = toProjectDetailModel(data);
        this.#model.setValue(this.#saved);
        this.setIsNew(false);
        void this.memory.load(data.id);
    }

    /** Applies a command to the model (mirrors the Context view's write path). */
    handleCommand(command: UaiCommand): void {
        const current = this.#model.getValue();
        if (!current) return;
        const next = structuredClone(current);
        command.execute(next);
        this.#model.setValue(next);
        this.#commandStore.add(command);
    }

    getData(): UaiProjectDetailModel | undefined {
        return this.#model.getValue();
    }

    getUnique(): string | undefined {
        return this.#unique.getValue();
    }

    getEntityType(): string {
        return UAI_PROJECT_ENTITY_TYPE;
    }

    async submit(): Promise<void> {
        const model = this.#model.getValue();
        if (!model) return;

        try {
            await this.#validationContext.validate();
        } catch {
            this.#validationContext.focusFirstInvalidElement();
            return;
        }

        this.#commandStore.mute();
        this.#saving = true;
        this.#saveCount++;
        try {
            if (this.getIsNew()) await this.#create(model);
            else await this.#save(model);
            this.#commandStore.reset();
            this.setIsNew(false);
        } finally {
            this.#commandStore.unmute();
            this.#saving = false;
            if (this.#refreshPending) {
                this.#refreshPending = false;
                void this.refresh();
            }
        }
    }

    async #create(model: UaiProjectDetailModel): Promise<void> {
        const { data, error } = await this.#repository.create(toProjectRequestModel(model), {
            disableNotifications: true,
        });
        if (error) this.#fail(error, "uaiCopilotWorkspace_projectCreateRefused");
        if (!data) return;
        this.#saved = toProjectDetailModel(data);
        this.#unique.setValue(data.id);
        this.#model.setValue(this.#saved);
    }

    /**
     * Saves contexts and resources on their own, which collaborators may do, then the rest for the owner.
     * Both start from what the server holds now, so what others attached since the project was opened stays.
     */
    async #save(model: UaiProjectDetailModel): Promise<void> {
        const id = model.unique;
        const before = this.#saved ?? model;
        const isOwner = (model.access ?? "Owner") === "Owner";
        const attachmentsChanged = !uaiSameAttachments(before, model);
        if (!isOwner && !attachmentsChanged) return;

        const silent = { disableNotifications: true };
        const read = await this.#repository.requestById(id, silent);
        if (!read.data) this.#fail(read.error, "uaiCopilotWorkspace_attachmentsRefused");
        let server = toProjectDetailModel(read.data!);

        if (attachmentsChanged) {
            const { contextIds, resources } = uaiMergeAttachments(before, model, server);
            const { data, error } = await this.#repository.updateAttachments(
                id,
                { contextIds, resources: resources.map(uaiToResourceRequest) },
                silent,
            );
            if (!data) {
                // Back to what the server holds, so the next save doesn't send a refused item again. After any
                // other failure the edits stay, for the next save to send.
                if (uaiIsRefused(error)) {
                    const latest = await this.#repository.requestById(id, silent);
                    this.#takeAttachments(model, latest.data ? toProjectDetailModel(latest.data) : server);
                }
                this.#fail(error, "uaiCopilotWorkspace_attachmentsRefused");
            }
            server = toProjectDetailModel(data!);
        }

        const detailsChanged =
            model.name !== before.name ||
            model.description !== before.description ||
            model.instructions !== before.instructions;
        if (isOwner && (detailsChanged || !attachmentsChanged)) {
            const { error } = await this.#repository.update(
                id,
                toProjectRequestModel({ ...model, contextIds: server.contextIds, resources: server.resources }),
                silent,
            );
            if (error) {
                // What was attached above is saved, whatever happens to the rest.
                this.#takeAttachments(model, server);
                this.#fail(error, "uaiCopilotWorkspace_attachmentsRefused");
            }
            // Another project may be open by now.
            if (this.#model.getValue()?.unique === id) {
                const { name, description, instructions } = model;
                this.#saved = { ...before, name, description, instructions };
            }
        }

        this.#takeAttachments(model, server);
    }

    /** Shows the server's attachments, with any attachment edit made during the save applied on top. */
    #takeAttachments(sent: UaiProjectDetailModel, server: UaiProjectDetailModel): void {
        const current = this.#model.getValue();
        if (current?.unique !== sent.unique) return;
        const { contextIds, contextAttributions, resources } = server;
        this.#saved = { ...(this.#saved ?? server), contextIds, contextAttributions, resources };
        this.#model.setValue({ ...current, ...uaiMergeAttachments(sent, current, server) });
    }

    #fail(error: unknown, refusedKey: string): never {
        const data = uaiSaveFailure(error, refusedKey, (key) => this.#localize.term(key));
        this.#notificationContext?.peek("danger", { data });
        throw error;
    }
}

export { UaiProjectWorkspaceContext as api };
