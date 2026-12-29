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
import { uaiErrorStatus } from "../attachments/save-failure.js";
import { uaiReadExpandedProjects, uaiWriteExpandedProjects } from "./expanded-projects.js";
import {
    UAI_PROJECT_CHATS_PAGE_SIZE,
    uaiProjectChats,
    uaiSteadySidebar,
    type UaiProjectChatsPage,
} from "./project-chats.js";
import { UAI_STEADY_RESERVE, uaiSteadyOrder } from "../conversation/steady-order.js";
import { uaiOthersCanSee } from "../conversation/archive.helpers.js";

const EMPTY_MODEL: UaiSidebarModel = { pinned: [], projects: [], recent: [], isEmpty: true };

/** How many of the latest chats the Pinned and Recent groups are made from. */
const LIST_TAKE = 200;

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
 *
 * Pinned, Recent and the order of the projects come from one list of the latest chats. An expanded project
 * reads its own, a page at a time.
 */
export class UaiCopilotWorkspaceSidebarContext extends UmbContextBase {
    #conversationRepository = new UaiConversationRepository(this);
    #projectRepository = new UaiProjectRepository(this);

    #conversations: ConversationResponseModel[] = [];
    /** Read past the latest chats, only to keep a row new ones have pushed off them. */
    #further: ConversationResponseModel[] = [];
    /** The search the latest chats were read with. */
    #listedSearch = "";
    /** The searches behind the rows on screen. A new one is a new list, with no places to keep. */
    #shownSearch = "";
    /** Raw archived conversations (from a dedicated fetch), independent of the active search. */
    #archivedRaw: ConversationResponseModel[] = [];
    #projectNames = new Map<string, string>();
    #projectSharing = new Map<string, Pick<UaiSidebarProject, "hasActiveShares" | "sharedByOwner">>();
    /** The newest read of each list wins: changes can come faster than the server answers. */
    #reads = { list: 0, archived: 0, sharedWithMe: 0, projects: 0, openChat: 0 };

    #expanded = uaiReadExpandedProjects();
    #pages = new Map<string, UaiProjectChatsPage>();
    /** The chat on screen, which is listed even when no read has returned it. */
    #openChat?: ConversationResponseModel;
    /** Each says whether its list is in use. */
    #holders = new Set<() => boolean>();

    #hub?: typeof UAI_COPILOT_WORKSPACE_HUB_CONTEXT.TYPE;
    #unwatch?: () => void;
    #isOnScreen = false;
    #hubConnected?: boolean;

    #model = new UmbObjectState<UaiSidebarModel>(EMPTY_MODEL);
    #archived = new UmbArrayState<UaiArchivedConversation>([], (a) => a.conversation.id);
    /** Every chat shared with the user, archived ones too. */
    #sharedRaw: SharedConversationSummaryResponseModel[] = [];
    #sharedWithMe = new UmbArrayState<SharedConversationSummaryResponseModel>([], (c) => c.conversationId);
    #pinnedShared = new UmbArrayState<SharedConversationSummaryResponseModel>([], (c) => c.conversationId);
    #archivedShared = new UmbArrayState<SharedConversationSummaryResponseModel>([], (c) => c.conversationId);
    #search = new UmbStringState("");
    #activePath = new UmbStringState(window.location.pathname);

    readonly model = this.#model.asObservable();
    readonly pinned = this.#model.asObservablePart((m) => m.pinned);
    readonly projects = this.#model.asObservablePart((m) => m.projects);
    readonly recent = this.#model.asObservablePart((m) => m.recent);
    /** Archived conversations for the recycle-bin node — flat, most-recent-first, project name resolved. */
    readonly archived = this.#archived.asObservable();
    /** Conversations shared with the current user by someone else, without those they pinned or archived. */
    readonly sharedWithMe = this.#sharedWithMe.asObservable();
    /** Pinned ones of those, for the Pinned group, when its chat rows don't have them already. */
    readonly pinnedShared = this.#pinnedShared.asObservable();
    /** Archived ones of those, when the Archived chat rows don't have them already. */
    readonly archivedShared = this.#archivedShared.asObservable();
    readonly search = this.#search.asObservable();
    /** Current router path, for active highlighting across all group menus. */
    readonly activePath = this.#activePath.asObservable();

    #onNavigationEnd = () => {
        this.#activePath.setValue(window.location.pathname);
        this.#recompute();
        void this.#loadOpenChat();
    };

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

    toggleProject(projectId: string): void {
        if (this.#expanded.delete(projectId)) {
            uaiWriteExpandedProjects(this.#expanded);
            this.#recompute();
            return;
        }
        this.#expanded.add(projectId);
        uaiWriteExpandedProjects(this.#expanded);
        // What was read before may be out of date by now.
        if (this.#pages.has(projectId)) void this.#loadPage(projectId);
        this.#recompute();
    }

    loadMore(projectId: string): void {
        const page = this.#pages.get(projectId);
        if (!page) return;
        page.shown += UAI_PROJECT_CHATS_PAGE_SIZE;
        this.#recompute();
    }

    /** Reads a project's chats again after a failed read. */
    retry(projectId: string): void {
        void this.#loadPage(projectId);
        this.#recompute();
    }

    /** While `isHeld` says true, rows keep their places. Returns the call that takes it away again. */
    addHolder(isHeld: () => boolean): () => void {
        this.#holders.add(isHeld);
        return () => this.#holders.delete(isHeld);
    }

    /** Puts the lists in their latest order, unless one is still in use. */
    applyOrder(): void {
        this.#recompute();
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
        for (const projectId of this.#pages.keys()) {
            if (this.#isOpen(projectId)) void this.#loadPage(projectId);
        }
        const read = ++this.#reads.list;
        const search = this.#search.getValue();
        const { data } = await this.#conversationRepository.requestCollection({
            search: search || undefined,
            take: LIST_TAKE + UAI_STEADY_RESERVE,
        });
        // A failed read says nothing about what there is, so what is listed stays.
        if (read !== this.#reads.list || !data) return;
        this.#listedSearch = search;
        this.#conversations = data.items.slice(0, LIST_TAKE);
        this.#further = data.items.slice(LIST_TAKE);
        this.#recompute();
        await this.#loadOpenChat();
    }

    async #loadPage(projectId: string): Promise<void> {
        const page = this.#pages.get(projectId);
        if (!page) return;
        const read = ++page.read;
        // Pinned chats are listed in their own group, so ask for that many more.
        page.asked = this.#askFor(projectId, page.shown);
        page.loading = true;
        const { data } = await this.#conversationRepository.requestCollection({
            projectId,
            take: page.asked + UAI_STEADY_RESERVE,
        });
        if (read !== page.read) return;
        page.loading = false;
        page.failed = !data;
        // A failed read says nothing about what there is, so what is listed stays.
        if (data) {
            page.rows = data.items.slice(0, page.asked);
            page.further = data.items.slice(page.asked);
            page.total = data.total;
        }
        this.#recompute();
    }

    #askFor(projectId: string, shown: number): number {
        return shown + this.#listed().filter((c) => c.isPinned && c.projectId === projectId).length;
    }

    /** Reads the chat on screen when the list of latest chats doesn't have it. */
    async #loadOpenChat(): Promise<void> {
        const id = this.#openChatId();
        if (!id || this.#conversations.some((c) => c.id === id)) return;
        const read = ++this.#reads.openChat;
        // A refusal is normal: a Viewer, of a share or of a project, reads a chat another way.
        const { data, error } = await this.#conversationRepository.requestById(id, { disableNotifications: true });
        if (read !== this.#reads.openChat || id !== this.#openChatId()) return;
        // Only "not found" says the chat is gone for this user.
        if (!data && uaiErrorStatus(error) !== 404) return;
        this.#openChat = data;
        this.#recompute();
    }

    #openChatId(): string | undefined {
        const id = window.location.pathname.match(/\/conversation\/([^/]+)/)?.[1];
        return id === "create" ? undefined : id;
    }

    /** The open chat's row, from whichever read has it. */
    #findOpenChat(): ConversationResponseModel | undefined {
        const id = this.#openChatId();
        if (!id) return undefined;
        const paged = [...this.#pages.values()].flatMap((page) => page.rows ?? []);
        const row =
            this.#conversations.find((c) => c.id === id) ??
            paged.find((c) => c.id === id) ??
            (this.#openChat?.id === id && this.#isListable(this.#openChat) ? this.#openChat : undefined);
        return row?.isArchived ? undefined : row;
    }

    /**
     * Whether a chat read by id belongs in these groups: the user's own, or one in a project they see. One only
     * shared with them directly belongs under "Shared with me".
     */
    #isListable(chat: ConversationResponseModel): boolean {
        return chat.access === "Owner" || (!!chat.projectId && this.#projectNames.has(chat.projectId));
    }

    /** The latest chats, and the open one when they don't have it. Pinned lists the pinned ones of these. */
    #listed(): ConversationResponseModel[] {
        const open = this.#search.getValue().trim() ? undefined : this.#findOpenChat();
        return open && !this.#conversations.some((c) => c.id === open.id)
            ? [...this.#conversations, open]
            : this.#conversations;
    }

    #isOpen(projectId: string): boolean {
        if (this.#search.getValue().trim()) return false;
        const open = this.#findOpenChat();
        return this.#expanded.has(projectId) || (open?.projectId === projectId && !open.isPinned);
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
        this.#recomputeShared();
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
        this.#sharedRaw = data.items;
        this.#recomputeShared();
        this.#recomputeArchived();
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
    }

    #recompute(): void {
        // While searching, drop projects with no matching chat (conversations are already filtered).
        const searching = this.#search.getValue().trim().length > 0;
        const open = searching ? undefined : this.#findOpenChat();
        const conversations = this.#listed();
        const pinned = new Set(conversations.filter((c) => c.isPinned).map((c) => c.id));
        const model = groupConversations(conversations, this.#projectNames, {
            includeEmptyProjects: !searching,
        });
        const projects = model.projects.map((p): UaiSidebarProject => {
            const project = { ...p, ...this.#projectSharing.get(p.projectId) };
            // Every project shown by a search has a match, and lists the matches.
            if (searching) return { ...project, isOpen: true };
            if (!this.#isOpen(p.projectId)) return { ...project, isOpen: false };
            const page = this.#syncPage(p.projectId);
            const openRow = open?.projectId === p.projectId ? open : undefined;
            return { ...project, ...uaiProjectChats(page, openRow, pinned), isOpen: true };
        });
        const fresh = { ...model, projects };
        const search = JSON.stringify([this.#search.getValue(), this.#listedSearch]);
        const held = search === this.#shownSearch && this.#isHeld();
        this.#shownSearch = search;
        this.#model.setValue(held ? uaiSteadySidebar(this.#model.getValue(), fresh, this.#known()) : fresh);
        this.#recomputeShared();
        this.#recomputeArchived();
    }

    #isHeld(): boolean {
        return [...this.#holders].some((isHeld) => isHeld());
    }

    /** Sorts what is shared with the user into the Shared with me, Pinned and Archived groups. */
    #recomputeShared(): void {
        const pinnedRows = new Set(
            this.#listed()
                .filter((c) => c.isPinned)
                .map((c) => c.id),
        );
        const archivedRows = new Set(this.#archivedRaw.filter((c) => c.isArchived).map((c) => c.id));
        const term = this.#search.getValue().trim().toLowerCase();
        const live = this.#sharedRaw.filter((c) => !c.isArchived);
        this.#setSteady(
            this.#sharedWithMe,
            live.filter((c) => !c.isPinned),
        );
        this.#setSteady(
            this.#pinnedShared,
            live.filter(
                (c) =>
                    c.isPinned &&
                    !pinnedRows.has(c.conversationId) &&
                    (!term || !!c.title?.toLowerCase().includes(term)),
            ),
        );
        this.#setSteady(
            this.#archivedShared,
            this.#sharedRaw.filter((c) => c.isArchived && !archivedRows.has(c.conversationId)),
        );
    }

    #setSteady(
        state: UmbArrayState<SharedConversationSummaryResponseModel>,
        fresh: SharedConversationSummaryResponseModel[],
    ) {
        state.setValue(this.#isHeld() ? uaiSteadyOrder(state.getValue(), fresh, (c) => c.conversationId) : fresh);
    }

    /** Every chat read that still matches: the lists, past their pages too. */
    #known(): ConversationResponseModel[] {
        // A search has its own answer; what was read for the projects isn't filtered by it.
        const searching = this.#search.getValue().trim().length > 0;
        const paged = searching
            ? []
            : [...this.#pages].flatMap(([id, page]) =>
                  this.#isOpen(id) ? [...(page.rows ?? []), ...(page.further ?? [])] : [],
              );
        return [...paged, ...this.#further, ...this.#listed()];
    }

    /** Starts a read when an expanded project needs more than it last asked for. */
    #syncPage(projectId: string): UaiProjectChatsPage {
        let page = this.#pages.get(projectId);
        if (!page) {
            page = { shown: UAI_PROJECT_CHATS_PAGE_SIZE, asked: 0, total: 0, loading: false, read: 0 };
            this.#pages.set(projectId, page);
        }
        if (page.asked !== this.#askFor(projectId, page.shown)) void this.#loadPage(projectId);
        return page;
    }

    #recomputeArchived(): void {
        const shared = new Set(this.#sharedRaw.map((c) => c.conversationId));
        const fresh = buildArchivedList(this.#archivedRaw, this.#projectNames).map((item) => ({
            ...item,
            hasOwnShare: item.conversation.access === "Viewer" && shared.has(item.conversation.id),
            isForEveryone:
                item.conversation.isArchivedForEveryone &&
                uaiOthersCanSee(item.conversation, this.#isSharedProject(item.conversation.projectId)),
        }));
        this.#archived.setValue(
            this.#isHeld() ? uaiSteadyOrder(this.#archived.getValue(), fresh, (a) => a.conversation.id) : fresh,
        );
    }

    #isSharedProject(projectId: string | null | undefined): boolean | undefined {
        const sharing = projectId ? this.#projectSharing.get(projectId) : undefined;
        return sharing && (sharing.sharedByOwner !== undefined || !!sharing.hasActiveShares);
    }
}

export const UAI_COPILOT_WORKSPACE_SIDEBAR_CONTEXT = new UmbContextToken<UaiCopilotWorkspaceSidebarContext>(
    "UaiCopilotWorkspaceSidebarContext",
);
