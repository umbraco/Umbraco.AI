import { UmbContextBase } from "@umbraco-cms/backoffice/class-api";
import { UmbContextToken } from "@umbraco-cms/backoffice/context-api";
import { UmbArrayState, UmbObjectState, UmbStringState } from "@umbraco-cms/backoffice/observable-api";
import { UMB_ACTION_EVENT_CONTEXT } from "@umbraco-cms/backoffice/action";
import { UaiEntityActionEvent } from "@umbraco-ai/core";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UaiConversationRepository } from "../conversation/repository/conversation.repository.js";
import { UaiProjectRepository } from "../project/repository/project.repository.js";
import {
    buildArchivedList,
    groupConversations,
    type UaiArchivedConversation,
    type UaiSidebarModel,
    type UaiSidebarProject,
} from "../conversation/grouping.js";
import type { ConversationResponseModel, SharedConversationSummaryResponseModel } from "../conversation/types.js";
import { UAI_CONVERSATION_ENTITY_TYPE, UAI_PROJECT_ENTITY_TYPE } from "../constants.js";
import { UAI_COPILOT_WORKSPACE_HUB_CONTEXT } from "../hub/copilot-workspace-hub.context.js";
import type { UaiHubEvent } from "../hub/hub.types.js";

const EMPTY_MODEL: UaiSidebarModel = { pinned: [], projects: [], recent: [], isEmpty: true };

/** Upper bound on the archived conversations fetched for the recycle-bin node (single, unpaged load). */
const ARCHIVED_TAKE = 200;

/** Upper bound on the shared-with-me conversations fetched for the sidebar group (single, unpaged load). */
const SHARED_WITH_ME_TAKE = 200;

/** Upper bound on the shared projects fetched for the Projects group (single, unpaged load). */
const SHARED_PROJECTS_TAKE = 200;

/**
 * Section-scoped sidebar data context (provided by the shell). Owns conversation + project loading,
 * the search term, and the derived {@link UaiSidebarModel}, so the header search box and the three
 * group menus (Pinned / Projects / Recent — each its own sectionSidebarApp) stay in sync from one
 * source. Both refresh from the shared action-event bus for what this tab changes, and from the hub for what
 * others do. It keeps the hub connection wanted for as long as the section is on screen.
 */
export class UaiCopilotWorkspaceSidebarContext extends UmbContextBase {
    #conversationRepository = new UaiConversationRepository(this);
    #projectRepository = new UaiProjectRepository(this);

    #conversations: ConversationResponseModel[] = [];
    /** Raw archived conversations (from a dedicated fetch), independent of the active search. */
    #archivedRaw: ConversationResponseModel[] = [];
    #projectNames = new Map<string, string>();
    #projectSharing = new Map<string, Pick<UaiSidebarProject, "hasActiveShares" | "sharedByOwner">>();
    /** The newest read of each list wins: changes can come faster than the server answers. */
    #reads = { list: 0, archived: 0, sharedWithMe: 0, projects: 0 };

    #hub?: typeof UAI_COPILOT_WORKSPACE_HUB_CONTEXT.TYPE;
    #unwatch?: () => void;
    #isOnScreen = false;
    #hubConnected?: boolean;

    #model = new UmbObjectState<UaiSidebarModel>(EMPTY_MODEL);
    #archived = new UmbArrayState<UaiArchivedConversation>([], (a) => a.conversation.id);
    #sharedWithMe = new UmbArrayState<SharedConversationSummaryResponseModel>([], (c) => c.conversationId);
    #search = new UmbStringState("");
    #activePath = new UmbStringState(window.location.pathname);

    readonly model = this.#model.asObservable();
    readonly pinned = this.#model.asObservablePart((m) => m.pinned);
    readonly projects = this.#model.asObservablePart((m) => m.projects);
    readonly recent = this.#model.asObservablePart((m) => m.recent);
    /** Archived conversations for the recycle-bin node — flat, most-recent-first, project name resolved. */
    readonly archived = this.#archived.asObservable();
    /** Conversations shared with the current user by someone else (SC-17), independent of ownership. */
    readonly sharedWithMe = this.#sharedWithMe.asObservable();
    readonly search = this.#search.asObservable();
    /** Current router path, for active highlighting across all group menus. */
    readonly activePath = this.#activePath.asObservable();

    #onNavigationEnd = () => this.#activePath.setValue(window.location.pathname);

    constructor(host: UmbControllerHost) {
        super(host, UAI_COPILOT_WORKSPACE_SIDEBAR_CONTEXT);

        window.addEventListener("navigationend", this.#onNavigationEnd);

        // Both conversations and projects refresh off the shared action-event bus.
        this.consumeContext(UMB_ACTION_EVENT_CONTEXT, (context) => {
            context?.addEventListener(UaiEntityActionEvent.CREATED, this.#onEntityEvent as EventListener);
            context?.addEventListener(UaiEntityActionEvent.UPDATED, this.#onEntityEvent as EventListener);
            context?.addEventListener(UaiEntityActionEvent.DELETED, this.#onEntityEvent as EventListener);
        });

        this.consumeContext(UAI_COPILOT_WORKSPACE_HUB_CONTEXT, (hub) => {
            this.#stopWatching();
            this.#hub = hub;
            this.#startWatching();
            this.observe(hub?.connection.events$, (event) => this.#onHubEvent(event), "uaiHubEvents");
            this.observe(
                hub?.connection.connected$,
                (connected) => {
                    // Changes made while the hub was away never arrived.
                    const reconnected = this.#hubConnected === false && connected === true;
                    this.#hubConnected = connected;
                    if (reconnected) this.#loadAll();
                },
                "uaiHubConnected",
            );
        });

        this.#loadAll();
    }

    override hostConnected(): void {
        super.hostConnected();
        this.#isOnScreen = true;
        this.#startWatching();
    }

    override hostDisconnected(): void {
        super.hostDisconnected();
        this.#isOnScreen = false;
        this.#stopWatching();
    }

    override destroy(): void {
        this.#stopWatching();
        window.removeEventListener("navigationend", this.#onNavigationEnd);
        super.destroy();
    }

    getModel(): UaiSidebarModel {
        return this.#model.getValue();
    }

    setSearch(term: string): void {
        this.#search.setValue(term);
        void this.#load();
    }

    #startWatching(): void {
        if (!this.#isOnScreen || !this.#hub || this.#unwatch) return;
        this.#unwatch = this.#hub.addWatcher();
        this.#hub.connection.want();
    }

    #stopWatching(): void {
        this.#unwatch?.();
        this.#unwatch = undefined;
    }

    #onHubEvent(event?: UaiHubEvent): void {
        // Removed from a chat or project, or left in another tab. Losing a project doesn't say which of its
        // chats are still shared directly, so everything is read again.
        if (event?.type === "accessRemoved") this.#loadAll();
        else if (event?.type === "conversationChanged") {
            // Attachments don't show in the sidebar.
            if (event.change !== "attachments") this.#loadChats();
        } else if (event?.type === "projectChanged") {
            if (event.change === "attachments") return;
            // A new chat may already be listed, having moved in; reading again adds or replaces it.
            if (event.change === "conversationAdded") {
                void this.#load();
                void this.#loadArchived();
            } else if (event.change === "title") void this.#loadProjects();
            else this.#loadAll();
        }
    }

    #loadAll(): void {
        void this.#loadProjects();
        this.#loadChats();
    }

    #loadChats(): void {
        void this.#load();
        void this.#loadArchived();
        void this.#loadSharedWithMe();
    }

    #onEntityEvent = (event: UaiEntityActionEvent) => {
        const type = event.getEntityType();
        if (type === UAI_CONVERSATION_ENTITY_TYPE) {
            // A conversation change may cross the active/archived boundary (archive, restore, delete),
            // so refresh both lists.
            void this.#load();
            void this.#loadArchived();
            void this.#loadSharedWithMe();
        } else if (type === UAI_PROJECT_ENTITY_TYPE) {
            void this.#loadProjects();
            // A project that goes, deleted or left, takes its chats with it.
            if (event.type === UaiEntityActionEvent.DELETED) {
                void this.#load();
                void this.#loadArchived();
                void this.#loadSharedWithMe();
            }
        }
    };

    async #load(): Promise<void> {
        const read = ++this.#reads.list;
        const search = this.#search.getValue();
        const { data } = await this.#conversationRepository.requestCollection({ search: search || undefined });
        // A failed read says nothing about what there is, so what is listed stays.
        if (read !== this.#reads.list || !data) return;
        this.#conversations = data.items;
        this.#recompute();
    }

    /**
     * Loads the archived conversations for the recycle-bin node. Deliberately independent of the active
     * search (the bin always shows all archived), fetched with `includeArchived` and filtered to the
     * archived subset in {@link buildArchivedList}.
     */
    async #loadArchived(): Promise<void> {
        const read = ++this.#reads.archived;
        const { data } = await this.#conversationRepository.requestCollection({
            includeArchived: true,
            take: ARCHIVED_TAKE,
        });
        // buildArchivedList filters to the archived subset itself, so store the raw page as-is.
        if (read !== this.#reads.archived || !data) return;
        this.#archivedRaw = data.items;
        this.#recomputeArchived();
    }

    /**
     * Loads the conversations shared with the current user (STORIES.md US3). A single, unpaged load,
     * independent of the owned-conversations search. Loaded on each section mount, and again on a change that
     * can affect it.
     */
    async #loadSharedWithMe(): Promise<void> {
        const read = ++this.#reads.sharedWithMe;
        const { data } = await this.#conversationRepository.requestSharedWithMe(0, SHARED_WITH_ME_TAKE);
        if (read !== this.#reads.sharedWithMe || !data) return;
        this.#sharedWithMe.setValue(data.items);
    }

    /** The user's own projects and those shared with them, which share one group. */
    async #loadProjects(): Promise<void> {
        const read = ++this.#reads.projects;
        const [own, shared] = await Promise.all([
            this.#projectRepository.requestCollection(),
            this.#projectRepository.requestSharedWithMe(0, SHARED_PROJECTS_TAKE),
        ]);
        if (read !== this.#reads.projects || !own.data || !shared.data) return;
        this.#projectNames = new Map([...own.data.items, ...shared.data.items].map((p) => [p.id, p.name]));
        this.#projectSharing = new Map<string, Pick<UaiSidebarProject, "hasActiveShares" | "sharedByOwner">>([
            ...own.data.items.map((p): [string, Partial<UaiSidebarProject>] => [
                p.id,
                { hasActiveShares: p.hasActiveShares },
            ]),
            ...shared.data.items.map((p): [string, Partial<UaiSidebarProject>] => [
                p.id,
                { sharedByOwner: p.ownerName },
            ]),
        ]);
        this.#recompute();
        // Archived chips resolve their project name from this map, so rebuild them too.
        this.#recomputeArchived();
    }

    #recompute(): void {
        // While searching, drop projects with no matching chat (conversations are already filtered).
        const searching = this.#search.getValue().trim().length > 0;
        const model = groupConversations(this.#conversations, this.#projectNames, {
            includeEmptyProjects: !searching,
        });
        const projects = model.projects.map((p) => ({ ...p, ...this.#projectSharing.get(p.projectId) }));
        this.#model.setValue({ ...model, projects });
    }

    #recomputeArchived(): void {
        this.#archived.setValue(buildArchivedList(this.#archivedRaw, this.#projectNames));
    }
}

export const UAI_COPILOT_WORKSPACE_SIDEBAR_CONTEXT = new UmbContextToken<UaiCopilotWorkspaceSidebarContext>(
    "UaiCopilotWorkspaceSidebarContext",
);
