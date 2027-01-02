import { css, customElement, html, nothing, repeat, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { UmbModalRouteRegistrationController } from "@umbraco-cms/backoffice/router";
import type { UaiContextPickerElement } from "@umbraco-ai/core";
import {
    escapeForLocalizedHtml,
    formatMemoryDate,
    isMemoryLayerFull,
    memoryHoldReasonKey,
    UAI_EDIT_MEMORY_MODAL,
    UAI_MEMORY_CHANGED_EVENT,
    UaiMemoryRepository,
    type UaiMemoryModel,
} from "@umbraco-ai/agent";
import { umbConfirmModal, umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import { UMB_CURRENT_USER_CONTEXT } from "@umbraco-cms/backoffice/current-user";
import {
    UAI_CONVERSATION_WORKSPACE_CONTEXT,
    type UaiConversationWorkspaceContext,
} from "./conversation-workspace.context.js";
import { UaiConversationRepository } from "../repository/conversation.repository.js";
import { UAI_SHARE_PICKER_MODAL, type UaiSharePickerModalValue } from "../modal/share-picker-modal.token.js";
import { UAI_DEFAULT_SHARE_SCOPE_MODE, uaiShareHasAttachments } from "../modal/share-picker-modal.helpers.js";
import {
    uaiMakeOwnerErrorKey,
    uaiMemoryRowDetail,
    uaiRemoveShare,
    uaiShareHasMemory,
    uaiSharesConversationId,
    uaiSharesKey,
    uaiShowMemorySection,
    uaiSortShares,
} from "./conversation-context-panel.helpers.js";
import type { ContextResourceModel, ConversationShareResponseModel, UaiConversationDetailModel } from "../types.js";
import type { ProjectResponseModel } from "../../project/types.js";
import {
    uaiAttachmentAddedBy,
    uaiCanAddAttachments,
    uaiCanRemoveAttachment,
    type UaiAttachedResource,
} from "../../attachments/attachments.helpers.js";
import { uaiIsHeld, uaiSortHeldFirst } from "../../project/workspace/project-memory.helpers.js";
import {
    UAI_CONVERSATION_ENTITY_TYPE,
    UAI_CONVERSATION_MEMORY_SPACE_TYPE,
    UAI_PROJECT_MEMORY_SPACE_TYPE,
} from "../../constants.js";
import { UAI_COPILOT_WORKSPACE_HUB_CONTEXT } from "../../hub/copilot-workspace-hub.context.js";
import { uaiSameKey, type UaiHubEvent } from "../../hub/hub.types.js";
import type { UaiShareTarget } from "../../share/share.entity.js";
import "../../share/share-list.element.js";
import { uaiChatLeaveKind, uaiCollaborators } from "../../share/leave/leave.helpers.js";
import { uaiResolveConversationLeave, uaiStartLeave } from "../../share/leave/leave.flows.js";
import { UaiAccessChangedController } from "../../share/leave/access-changed.controller.js";
import { UAI_OWNER_LEAVE_CONTEXT } from "../../share/leave/owner-leave.context.js";

/** Minimal structural type for the globally-registered (but not type-exported) `uai-resource-list`. */
interface ResourceListElement extends HTMLElement {
    items: ContextResourceModel[];
}

/**
 * Right region of the conversation workspace: the context the open conversation runs with, in two
 * stacked layers that mirror what the backend injects server-side:
 *  - <b>inherited from the project</b> (read-only) — its instructions, attached contexts, resources;
 *  - <b>this conversation</b> (editable) — contexts and resources attached to this conversation only,
 *    which stack on top of the project's rather than replacing them.
 *
 * Purely reactive: it observes the workspace store (conversation + owning project) and routes its edits
 * back through the store's writers — it never fetches or tracks the conversation itself. When the
 * conversation is archived or a recipient's shared view the whole panel is read-only (`conversation.readonly`).
 *
 * It has no notion of a draft. The store hands it the same model whether the conversation is persisted or
 * still unsaved, so attaching context before the first message works through exactly this code path; the
 * store buffers those edits and its create request persists them.
 */
@customElement("uai-copilot-workspace-conversation-context-panel")
export class UaiCopilotWorkspaceConversationContextPanelElement extends UmbLitElement {
    #store?: UaiConversationWorkspaceContext;
    // Shares are a separate resource from the conversation itself (not part of UaiConversationDetailModel),
    // so this component resolves its own repository instance for them rather than routing through the
    // store's writers — the same pattern UaiConversationMoveAction uses for its project repository.
    #shareRepository = new UaiConversationRepository(this);
    /** The id the currently-held `_shares` were fetched for — guards against a stale response landing
     *  after the open conversation has already changed again, and avoids refetching on every unrelated
     *  conversation$ emission (e.g. a rename). */
    #sharesConversationId?: string;
    /** Who the list was read for; a change of role or owner means it is out of date. */
    #sharesKey?: string;
    #hubConnected?: boolean;
    /** Incremented before every shares fetch (initial/id-change and post-share refetch alike); a fetch
     *  only applies its result if its captured token still matches when the response resolves, so an
     *  older in-flight fetch can never clobber a newer one. Same pattern as
     *  {@link UaiConversationWorkspaceContext}'s own `#requestToken`. */
    #sharesRequestToken = 0;

    @state() private _resolved = false;
    @state() private _project?: ProjectResponseModel;
    @state() private _conversation?: UaiConversationDetailModel;
    @state() private _shares: ConversationShareResponseModel[] = [];
    @state() private _sharePickerPath?: string;
    @state() private _currentUserKey?: string;
    /** The open chat's memories; undefined until fetched, or when the server says they aren't ours to see (404). */
    @state() private _memories?: UaiMemoryModel[];
    /** Set for a shared view once the user is known to have a share of their own to leave. */
    @state() private _hasShareToLeave = false;
    /** The shared view being asked about. */
    #sharedViewId?: string;
    #leaveRequestToken = 0;
    /** Whether the chat's project holds memories (owner only), for the share picker's warning. */
    #projectHasMemory = false;
    #memoryRepository = new UaiMemoryRepository(this);
    #ownerLeaveContext?: typeof UAI_OWNER_LEAVE_CONTEXT.TYPE;
    #notificationContext?: typeof UMB_NOTIFICATION_CONTEXT.TYPE;
    #memoryConversationId?: string;
    /** The role the memories were read with; rows say what that role may change. */
    #memoryAccess?: string;
    #memoryProjectId?: string | null;
    #memoryRequestToken = 0;
    #projectMemoryRequestToken = 0;

    /** The conversation the open share picker was set up for, so a submit always shares that one. */
    #sharePickerConversationId?: string;

    constructor() {
        super();
        // Routed rather than opened with umbOpenModal: the user picker inside it needs a router to stay
        // open (since CMS 17.2 it closes itself straight away without one, Umbraco-CMS#23220), and a
        // routed modal is what gives it one.
        new UmbModalRouteRegistrationController(this, UAI_SHARE_PICKER_MODAL)
            .addAdditionalPath("share")
            .onSetup(() => {
                const conversation = this._conversation;
                if (!conversation?.id || conversation.readonly) return false;
                this.#sharePickerConversationId = conversation.id;
                return {
                    data: {
                        title:
                            conversation.title?.trim() ||
                            this.localize.term("uaiCopilotWorkspace_untitledConversation"),
                        hasAttachments: uaiShareHasAttachments(conversation.contextIds, conversation.resources),
                        hasMemory: uaiShareHasMemory(this._memories, this.#projectHasMemory),
                        hasChatMemory: uaiShareHasMemory(this._memories, false),
                        currentShares: this._shares,
                        excludedUserKeys: [this._currentUserKey, conversation.startedByUserKey].filter(
                            (key): key is string => !!key,
                        ),
                    },
                    // Nobody picked yet; the modal only submits once a person is chosen.
                    value: { recipientUserKey: "", scopeMode: UAI_DEFAULT_SHARE_SCOPE_MODE },
                };
            })
            .onSubmit((value) => this.#onShareSubmitted(value))
            .observeRouteBuilder((routeBuilder) => (this._sharePickerPath = routeBuilder({})));

        this.consumeContext(UMB_NOTIFICATION_CONTEXT, (context) => {
            this.#notificationContext = context;
        });

        this.consumeContext(UAI_OWNER_LEAVE_CONTEXT, (context) => (this.#ownerLeaveContext = context));
        new UaiAccessChangedController(
            this,
            "conversation",
            () => this.#sharedViewId,
            () => void this.#checkShareToLeave(),
        );

        this.consumeContext(UMB_CURRENT_USER_CONTEXT, (context) => {
            this.observe(context?.unique, (unique) => (this._currentUserKey = unique), "uaiShareCurrentUser");
        });

        // Someone else can add, remove or change a person, or hand the chat over, while it is open.
        this.consumeContext(UAI_COPILOT_WORKSPACE_HUB_CONTEXT, (hub) => {
            this.observe(hub?.connection.events$, (event) => this.#onHubEvent(event), "uaiShareHubEvents");
            this.observe(
                hub?.connection.connected$,
                (connected) => this.#onHubConnected(connected),
                "uaiShareHubConnected",
            );
        });

        this.consumeContext(UAI_CONVERSATION_WORKSPACE_CONTEXT, (store) => {
            this.#store = store;
            this.observe(store?.conversation$, (c) => {
                this._conversation = c;
                this.#syncShares(c);
                this.#syncMemory(c);
                this.#syncLeave(c);
            });
            this.observe(store?.project$, (p) => (this._project = p));
            this.observe(store?.isResolved$, (r) => (this._resolved = r ?? false));
        });
    }

    #memoryChangedTimer?: ReturnType<typeof setTimeout>;

    // A memory note in the chat saved or changed a memory. Load the list again, once for a burst of notes
    // (opening a chat's history mounts them all at once).
    #onMemoryChanged = () => {
        clearTimeout(this.#memoryChangedTimer);
        this.#memoryChangedTimer = setTimeout(() => {
            const id = this.#memoryConversationId;
            if (id) void this.#fetchMemory(id);
            if (this.#memoryProjectId) void this.#fetchProjectMemory(this.#memoryProjectId);
        }, 300);
    };

    override connectedCallback() {
        super.connectedCallback();
        window.addEventListener(UAI_MEMORY_CHANGED_EVENT, this.#onMemoryChanged);
    }

    override disconnectedCallback() {
        super.disconnectedCallback();
        window.removeEventListener(UAI_MEMORY_CHANGED_EVENT, this.#onMemoryChanged);
        clearTimeout(this.#memoryChangedTimer);
    }

    #onContextsChange(event: Event) {
        const value = ((event.target as UaiContextPickerElement).value as string[] | undefined) ?? [];
        this.#store?.setContexts(value);
    }

    #onResourcesChange(event: Event) {
        this.#store?.setResources([...(event.target as ResourceListElement).items]);
    }

    /** Fetches `GET .../shares` when the open chat, the user's role on it or its owner changes. */
    #syncShares(conversation?: UaiConversationDetailModel) {
        const id = uaiSharesConversationId(conversation);
        const key = uaiSharesKey(conversation);
        if (key === this.#sharesKey) return;
        if (id !== this.#sharesConversationId) this._shares = [];
        this.#sharesKey = key;
        this.#sharesConversationId = id;
        if (id) void this.#fetchShares(id);
    }

    // Changes made while the hub was away never arrived.
    #onHubConnected(connected?: boolean) {
        const reconnected = this.#hubConnected === false && connected === true;
        this.#hubConnected = connected;
        if (!reconnected) return;
        if (this.#sharesConversationId) void this.#fetchShares(this.#sharesConversationId);
        if (this.#memoryConversationId) void this.#fetchMemory(this.#memoryConversationId);
    }

    #onHubEvent(event?: UaiHubEvent) {
        if (event?.type !== "conversationChanged" || event.change !== "members") return;
        const id = this.#sharesConversationId;
        if (id && uaiSameKey(event.conversationId, id)) void this.#fetchShares(id);
        // A share can change without changing the role (Live to Snapshot), so the server is asked again.
        const memoryId = this.#memoryConversationId;
        if (memoryId && uaiSameKey(event.conversationId, memoryId)) void this.#fetchMemory(memoryId);
    }

    async #fetchShares(id: string) {
        const token = ++this.#sharesRequestToken;
        const { data } = await this.#shareRepository.getShares(id);
        if (token !== this.#sharesRequestToken) return; // superseded by a newer fetch
        if (id !== this.#sharesConversationId) return; // superseded by a newer open
        if (data) this._shares = uaiSortShares(data); // a failed read says nothing about who is on it
    }

    /**
     * Fetches the chat's memories (and, for the owner, its project's) when the open chat, the user's role on it
     * or its project changes.
     */
    #syncMemory(conversation?: UaiConversationDetailModel) {
        const id = conversation?.id;
        const access = conversation?.access;
        // Only the owner can share, so only they need to know about project memory: someone with just this
        // chat must never be sent the project's list.
        const isOwner = !conversation?.isShared && (access ?? "Owner") === "Owner";
        const projectId = isOwner ? conversation?.projectId : null;
        const chatChanged = id !== this.#memoryConversationId || access !== this.#memoryAccess;
        if (!chatChanged && projectId === this.#memoryProjectId) return;
        this.#memoryConversationId = id;
        this.#memoryAccess = access;
        this.#memoryProjectId = projectId;
        // Dropped at once: the old rows may hold more than the new role may see or change.
        if (chatChanged) this._memories = undefined;
        this.#projectHasMemory = false;
        if (!id) return;
        if (chatChanged) void this.#fetchMemory(id);
        if (projectId) void this.#fetchProjectMemory(projectId);
    }

    async #fetchMemory(id: string) {
        const token = ++this.#memoryRequestToken;
        const { data } = await this.#memoryRepository.getBySpace(UAI_CONVERSATION_MEMORY_SPACE_TYPE, id);
        if (token !== this.#memoryRequestToken || id !== this.#memoryConversationId) return; // superseded
        this._memories = data; // an error (404 for a Snapshot or revoked recipient) hides it
    }

    async #fetchProjectMemory(projectId: string) {
        const token = ++this.#projectMemoryRequestToken;
        const { data } = await this.#memoryRepository.getBySpace(UAI_PROJECT_MEMORY_SPACE_TYPE, projectId);
        if (token !== this.#projectMemoryRequestToken) return;
        this.#projectHasMemory = (data?.length ?? 0) > 0;
    }

    async #onShareSubmitted(result: UaiSharePickerModalValue | undefined) {
        const conversationId = this.#sharePickerConversationId;
        this.#sharePickerConversationId = undefined;
        if (!conversationId || !result?.recipientUserKey) return;

        await this.#shareRepository.share(conversationId, result.recipientUserKey, result.scopeMode);
        // Another chat may be open by now, and reading this one would discard what is being read for it.
        if (conversationId === this.#sharesConversationId) await this.#fetchShares(conversationId);
        if (conversationId === this.#memoryConversationId) await this.#fetchMemory(conversationId);
    }

    async #onRevokeShare(id: string, userKey: string) {
        const { error } = await this.#shareRepository.revokeShare(id, userKey);
        if (!error && id === this.#sharesConversationId) {
            this._shares = uaiRemoveShare(this._shares, userKey);
        }
    }

    async #onMakeOwner(id: string, userKey: string, inProject: boolean) {
        const { error } = await this.#shareRepository.makeOwner(id, userKey);
        if (error) {
            const message = this.localize.term(uaiMakeOwnerErrorKey(error, inProject));
            this.#notificationContext?.peek("danger", { data: { message } });
            return;
        }
        if (id === this.#sharesConversationId) await this.#fetchShares(id);
    }

    async #onStopSharing(id: string, standingIn: boolean) {
        try {
            await umbConfirmModal(this, {
                headline: this.localize.term("uaiCopilotWorkspace_shareStop"),
                content: this.localize.term(
                    standingIn ? "uaiCopilotWorkspace_shareStopConfirmStandIn" : "uaiCopilotWorkspace_shareStopConfirm",
                ),
                color: "danger",
                confirmLabel: this.localize.term("uaiCopilotWorkspace_shareStop"),
            });
        } catch {
            return; // Cancelled: nothing changes.
        }
        const { error } = await this.#shareRepository.stopSharing(id);
        if (!error && id === this.#sharesConversationId) this._shares = [];
    }

    /** What the leave flow needs to know about a shared view; undefined for a chat the user is a member of. */
    #sharedRow() {
        const conversation = this._conversation;
        if (!conversation?.isShared || !conversation.id) return undefined;
        return {
            id: conversation.id,
            title: conversation.title?.trim() || this.localize.term("uaiCopilotWorkspace_untitledConversation"),
            ownerName: conversation.ownerDisplayName ?? "",
        };
    }

    #syncLeave(conversation?: UaiConversationDetailModel) {
        const id = conversation?.isShared ? conversation.id : undefined;
        if (id === this.#sharedViewId) return;
        this.#sharedViewId = id;
        this._hasShareToLeave = false;
        if (id) void this.#checkShareToLeave();
    }

    // A project alone also gives a shared view, and then there is nothing to leave.
    async #checkShareToLeave() {
        const id = this.#sharedViewId;
        if (!id) return;
        const request = ++this.#leaveRequestToken;
        const target = await uaiResolveConversationLeave(this, id, { sharedRow: this.#sharedRow() });
        if (request === this.#leaveRequestToken && id === this.#sharedViewId) this._hasShareToLeave = !!target;
    }

    async #onLeave(id: string) {
        const conversation = this._conversation;
        if (!conversation) return;
        const sharedRow = this.#sharedRow();
        await uaiStartLeave(this, () => uaiResolveConversationLeave(this, id, { sharedRow }), this.#ownerLeaveContext);
    }

    #renderLeave() {
        const conversation = this._conversation;
        const id = conversation?.id;
        if (!id || !uaiChatLeaveKind(conversation, uaiCollaborators(this._shares).length)) return nothing;
        if (conversation.isShared && !this._hasShareToLeave) return nothing;
        return html`<div class="footer">
            <uui-button
                id="leave"
                look="secondary"
                label=${this.localize.term("uaiCopilotWorkspace_leaveChatButton")}
                @click=${() => void this.#onLeave(id)}
            ></uui-button>
        </div>`;
    }

    override render() {
        return html`
            <div class="header">
                <h3>${this.localize.term("uaiCopilotWorkspace_contextTitle")}</h3>
            </div>
            <div class="body">${this.#renderBody()}</div>
        `;
    }

    #renderBody() {
        if (!this._resolved) {
            return html`<uui-loader></uui-loader>`;
        }

        const project = this._project;
        const conversation = this._conversation;
        const instructions = project?.instructions?.trim();
        const projectContextIds = project?.contextIds ?? [];
        const projectResources = project ? [...project.resources].sort((a, b) => a.sortOrder - b.sortOrder) : [];

        return html`
            ${conversation && !conversation.readonly
                ? this.#renderBlock("uaiCopilotWorkspace_contextSharedHeading", this.#renderShared())
                : nothing}
            ${uaiShowMemorySection(conversation, this._shares, this._memories)
                ? this.#renderBlock("uaiCopilotWorkspace_contextMemoryHeading", this.#renderMemory(), true)
                : nothing}
            ${project
                ? this.#renderBlock(
                      "uaiCopilotWorkspace_contextInstructionsHeading",
                      instructions
                          ? html`<p class="instructions">${instructions}</p>`
                          : this.#renderEmpty("uaiCopilotWorkspace_contextNoInstructions"),
                  )
                : nothing}
            ${this.#renderBlock(
                "uaiCopilotWorkspace_contextContextsHeading",
                this.#renderContexts(projectContextIds, conversation),
            )}
            ${this.#renderBlock(
                "uaiCopilotWorkspace_contextResourcesHeading",
                this.#renderResources(projectResources, conversation),
            )}
            ${this.#renderLeave()}
        `;
    }

    #addedByText(
        added: { userKey?: string | null; name?: string | null },
        owner: { isCurrentUser: boolean; name?: string },
    ): string | undefined {
        const by = uaiAttachmentAddedBy(added, owner, this._currentUserKey);
        if (!by) return undefined;
        return by.you
            ? this.localize.term("uaiCopilotWorkspace_attachmentAddedByYou")
            : this.localize.term("uaiCopilotWorkspace_attachmentAddedBy", by.name);
    }

    /** The chat's owner is whoever started it, which a project's owner standing in didn't. */
    #chatOwner(conversation: UaiConversationDetailModel) {
        const starter = conversation.startedByUserKey;
        return {
            isCurrentUser: !starter || uaiSameKey(starter, this._currentUserKey),
            name: conversation.startedByName,
        };
    }

    #projectOwner(project?: ProjectResponseModel) {
        return { isCurrentUser: project?.access === "Owner", name: project?.ownerName };
    }

    #contextDetail(
        id: string,
        attributions: UaiConversationDetailModel["contextAttributions"],
        owner: { isCurrentUser: boolean; name?: string },
    ): string | undefined {
        const added = attributions?.find((a) => a.contextId === id);
        return this.#addedByText({ userKey: added?.addedByUserKey, name: added?.addedByName }, owner);
    }

    #resourceDetail(
        resource: UaiAttachedResource,
        owner: { isCurrentUser: boolean; name?: string },
    ): string | undefined {
        return this.#addedByText({ userKey: resource.addedByUserKey, name: resource.addedByName }, owner);
    }

    // Contexts and resources render as a single list per block: the project's items are shown locked
    // (read-only) above the conversation's own editable items and a slim add control. The divider is only
    // drawn when the editable picker actually has items (has-items class). When read-only, all read-only.
    // A shared view doesn't say who attached what, so it names nobody.
    #renderContexts(projectContextIds: Array<string>, conversation?: UaiConversationDetailModel) {
        if (projectContextIds.length === 0 && !conversation) {
            return this.#renderEmpty("uaiCopilotWorkspace_contextNoContexts");
        }
        const project = this._project;
        return html`
            ${projectContextIds.length > 0
                ? html`<uai-context-picker
                      readonly
                      multiple
                      .value=${projectContextIds}
                      .itemDetail=${(id: string) =>
                          this.#contextDetail(id, project?.contextAttributions, this.#projectOwner(project))}
                      .readonlyHint=${conversation?.readonly
                          ? undefined
                          : this.localize.term("uaiCopilotWorkspace_contextInheritedHint")}
                  ></uai-context-picker>`
                : nothing}
            ${conversation
                ? html`<uai-context-picker
                      class=${conversation.contextIds.length > 0 ? "has-items" : ""}
                      multiple
                      ?readonly=${conversation.readonly || !uaiCanAddAttachments(conversation.access)}
                      .value=${conversation.contextIds}
                      .itemDetail=${(id: string) =>
                          conversation.isShared
                              ? undefined
                              : this.#contextDetail(
                                    id,
                                    conversation.contextAttributions,
                                    this.#chatOwner(conversation),
                                )}
                      .canRemove=${(id: string) =>
                          uaiCanRemoveAttachment(
                              conversation.access,
                              conversation.contextAttributions?.find((a) => a.contextId === id)?.addedByUserKey,
                              this._currentUserKey,
                          )}
                      @change=${this.#onContextsChange}
                  ></uai-context-picker>`
                : nothing}
        `;
    }

    #renderResources(projectResources: Array<UaiAttachedResource>, conversation?: UaiConversationDetailModel) {
        if (projectResources.length === 0 && !conversation) {
            return this.#renderEmpty("uaiCopilotWorkspace_contextNoResources");
        }
        const project = this._project;
        return html`
            ${projectResources.length > 0
                ? html`<uai-resource-list
                      compact
                      readonly
                      .items=${projectResources}
                      .itemDetail=${(r: UaiAttachedResource) => this.#resourceDetail(r, this.#projectOwner(project))}
                      .readonlyHint=${conversation?.readonly
                          ? undefined
                          : this.localize.term("uaiCopilotWorkspace_contextInheritedHint")}
                  ></uai-resource-list>`
                : nothing}
            ${conversation
                ? html`<uai-resource-list
                      class=${conversation.resources.length > 0 ? "has-items" : ""}
                      compact
                      ?readonly=${conversation.readonly || !uaiCanAddAttachments(conversation.access)}
                      .items=${conversation.resources}
                      .itemDetail=${(r: UaiAttachedResource) =>
                          conversation.isShared ? undefined : this.#resourceDetail(r, this.#chatOwner(conversation))}
                      .canChange=${(r: UaiAttachedResource) =>
                          uaiCanRemoveAttachment(conversation.access, r.addedByUserKey, this._currentUserKey)}
                      @change=${this.#onResourcesChange}
                  ></uai-resource-list>`
                : nothing}
        `;
    }

    /** True when others read the chat through its project: it is shared, or the reader is one of its members. */
    #projectCanSee(conversation?: UaiConversationDetailModel): boolean {
        const project = this._project;
        if (!project || project.id !== conversation?.projectId) return false;
        return project.access !== "Owner" || project.hasActiveShares;
    }

    // Everyone who takes part sees who else does. Only the owner changes that; the server enforces it too.
    #renderShared() {
        const conversation = this._conversation;
        const id = conversation?.id;
        // A draft has no role yet, and is its creator's.
        const isOwner = (conversation?.access ?? "Owner") === "Owner";
        // Someone else started it: the reader is a collaborator, or the project's owner standing in.
        const ownerName = !isOwner || conversation?.isStandingIn ? conversation?.startedByName : undefined;
        const target: UaiShareTarget | undefined = id
            ? {
                  parent: { entityType: UAI_CONVERSATION_ENTITY_TYPE, unique: id },
                  isOwner,
                  canHandOver: isOwner && !conversation?.isStandingIn,
                  remove: (userKey) => this.#onRevokeShare(id, userKey),
                  makeOwner: (userKey) => this.#onMakeOwner(id, userKey, !!conversation?.projectId),
              }
            : undefined;

        return html`
            ${this._shares.length === 0 && !ownerName
                ? this.#renderEmpty(
                      this.#projectCanSee(conversation)
                          ? "uaiCopilotWorkspace_contextNoSharesInProject"
                          : "uaiCopilotWorkspace_contextNoShares",
                  )
                : nothing}
            <uai-share-list
                .shares=${this._shares}
                .ownerName=${ownerName}
                .currentUserKey=${this._currentUserKey}
                .target=${target}
            ></uai-share-list>
            ${isOwner ? this.#renderChooseButton() : nothing}
            ${isOwner && id && this._shares.length > 0
                ? html`<uui-button
                      id="stop-sharing"
                      look="secondary"
                      color="danger"
                      label=${this.localize.term("uaiCopilotWorkspace_shareStop")}
                      @click=${() => void this.#onStopSharing(id, !!conversation?.isStandingIn)}
                  ></uui-button>`
                : nothing}
        `;
    }

    async #editMemory(memory: UaiMemoryModel) {
        let result;
        try {
            result = await umbOpenModal(this, UAI_EDIT_MEMORY_MODAL, {
                data: { memory, location: this.localize.term("uaiCopilotWorkspace_contextMemoryThisChat") },
            });
        } catch {
            return; // Cancelled: the modal rejects, nothing changed.
        }
        this._memories = this._memories?.map((m) => (m.id === result.memory.id ? result.memory : m));
    }

    async #deleteMemory(memory: UaiMemoryModel) {
        try {
            await umbConfirmModal(this, {
                headline: this.localize.term("uaiMemory_deleteHeadline"),
                content: this.localize.term("uaiMemory_deleteConfirm", escapeForLocalizedHtml(memory.text)),
                color: "danger",
                confirmLabel: this.localize.term("general_delete"),
            });
        } catch {
            return; // Cancelled: the modal rejects, nothing is deleted.
        }
        const { error } = await this.#memoryRepository.delete(memory.id);
        if (error) return;
        this._memories = this._memories?.filter((m) => m.id !== memory.id);
    }

    #holdReasonText(reason?: string | null): string {
        const key = memoryHoldReasonKey(reason);
        return key ? this.localize.term(key) : "";
    }

    /** Makes a held memory active. On failure the row stays held and a toast says why. */
    async #keepMemory(memory: UaiMemoryModel) {
        const { data, error } = await this.#memoryRepository.keep(memory.id);
        if (error || !data) {
            const key = isMemoryLayerFull(error) ? "uaiMemory_layerFull" : "uaiMemory_keepFailed";
            this.#notificationContext?.peek("danger", { data: { message: this.localize.term(key) } });
            return;
        }
        this._memories = this._memories?.map((m) => (m.id === data.id ? data : m));
    }

    /** Discarding a held memory deletes it without asking: it was never in use. */
    async #discardMemory(memory: UaiMemoryModel) {
        const { error } = await this.#memoryRepository.delete(memory.id);
        if (error) return;
        this._memories = this._memories?.filter((m) => m.id !== memory.id);
    }

    // One one-line row per memory. The owner and collaborators get the actions, on the rows the server says they
    // can change; a Viewer's rows are readonly. Memory text is user data, so it only ever goes into attribute bindings, never localized or HTML.
    #renderMemory() {
        const memories = uaiSortHeldFirst(this._memories ?? []);
        if (memories.length === 0) return this.#renderEmpty("uaiCopilotWorkspace_contextNoMemory");
        const deletedUser = this.localize.term("uaiMemory_deletedUser");
        const mayChange = !this._conversation?.isShared && this._conversation?.access !== "Viewer";
        return html`
            <uui-ref-list class="memory-list">
                ${repeat(
                    memories,
                    (memory) => memory.id,
                    (memory) => html`
                        <uui-ref-node
                            class=${[
                                "memory-row",
                                mayChange && memory.canEdit ? "has-actions" : "",
                                uaiIsHeld(memory) ? "is-held" : "",
                            ]
                                .filter(Boolean)
                                .join(" ")}
                            title=${memory.text}
                            detail=${uaiMemoryRowDetail(memory, deletedUser, formatMemoryDate)}
                            ?readonly=${!mayChange}
                        >
                            <uui-icon slot="icon" name="icon-bookmark"></uui-icon>
                            <span slot="name" class="memory-text">${memory.text}</span>
                            ${uaiIsHeld(memory)
                                ? html`<uui-tag
                                      slot="tag"
                                      look="secondary"
                                      color="warning"
                                      title=${this.#holdReasonText(memory.holdReason)}
                                  >
                                      ${this.localize.term("uaiMemory_statusHeld")}
                                  </uui-tag>`
                                : nothing}
                            ${mayChange && memory.canEdit ? this.#renderMemoryActions(memory) : nothing}
                        </uui-ref-node>
                    `,
                )}
            </uui-ref-list>
        `;
    }

    #renderMemoryActions(memory: UaiMemoryModel) {
        if (uaiIsHeld(memory)) {
            return html`<uui-action-bar slot="actions">
                <uui-button
                    look="secondary"
                    label=${`${this.localize.term("uaiMemory_keep")}: ${memory.text}`}
                    @click=${(e: Event) => {
                        e.stopPropagation();
                        void this.#keepMemory(memory);
                    }}
                    >${this.localize.term("uaiMemory_keep")}</uui-button
                >
                <uui-button
                    look="secondary"
                    label=${`${this.localize.term("general_discard")}: ${memory.text}`}
                    @click=${(e: Event) => {
                        e.stopPropagation();
                        void this.#discardMemory(memory);
                    }}
                    >${this.localize.term("general_discard")}</uui-button
                >
            </uui-action-bar>`;
        }
        return html`<uui-action-bar slot="actions">
            <uui-button
                look="secondary"
                label=${`${this.localize.term("general_edit")}: ${memory.text}`}
                @click=${(e: Event) => {
                    e.stopPropagation();
                    void this.#editMemory(memory);
                }}
            >
                <uui-icon name="icon-edit"></uui-icon>
            </uui-button>
            <uui-button
                look="secondary"
                label=${`${this.localize.term("general_delete")}: ${memory.text}`}
                @click=${(e: Event) => {
                    e.stopPropagation();
                    void this.#deleteMemory(memory);
                }}
            >
                <uui-icon name="icon-trash"></uui-icon>
            </uui-button>
        </uui-action-bar>`;
    }

    #renderChooseButton() {
        return html`
            <uui-button id="share-choose" look="placeholder" href=${this._sharePickerPath ?? nothing}>
                ${this.localize.term("uaiCopilotWorkspace_contextShareChoose")}
            </uui-button>
        `;
    }

    /** An auto-open collapsible block with a localized heading and rotating chevron. */
    #renderBlock(headingKey: string, content: unknown, withInfo = false) {
        return html`
            <details class="block" open>
                <summary>
                    <uui-icon class="chevron" name="icon-navigation-right"></uui-icon>
                    <span>${this.localize.term(headingKey)}</span>
                    ${withInfo
                        ? html`<uui-icon
                              class="info"
                              name="icon-info"
                              title=${this.localize.term("uaiCopilotWorkspace_contextMemoryInfo")}
                              aria-label=${this.localize.term("uaiCopilotWorkspace_contextMemoryInfoLabel")}
                          ></uui-icon>`
                        : nothing}
                </summary>
                <div class="block-body">${content}</div>
            </details>
        `;
    }

    #renderEmpty(key: string) {
        return html`<p class="muted">${this.localize.term(key)}</p>`;
    }

    static override styles = [
        UmbTextStyles,
        css`
            :host {
                display: flex;
                flex-direction: column;
                height: 100%;
                background: var(--uui-color-surface);
            }
            /* Match the modal / workspace header: full header height, surface background, h3 headline,
               bottom border in the standard border color. */
            .header {
                display: flex;
                align-items: center;
                box-sizing: border-box;
                height: var(--umb-header-layout-height);
                /* Left padding matches the body content; right padding clears the layout's collapse toggle. */
                padding: 0 2.5rem 0 var(--uui-size-space-4);
                background: var(--uui-color-surface);
                border-bottom: 1px solid var(--uui-color-border);
            }
            .header h3 {
                margin: 0;
                overflow: hidden;
                text-overflow: ellipsis;
                white-space: nowrap;
            }
            /* No horizontal padding here — the header's and blocks' bottom borders run edge to edge;
               inner content carries its own horizontal padding instead. */
            .body {
                flex: 1;
                overflow-y: auto;
                padding: 0;
            }
            .body > .muted,
            .body > uui-loader {
                display: block;
                padding: var(--uui-size-space-4);
            }
            .block {
                border-bottom: 1px solid var(--uui-color-divider);
            }
            .block > summary {
                display: flex;
                align-items: center;
                gap: var(--uui-size-space-2);
                padding: var(--uui-size-space-3) var(--uui-size-space-4);
                cursor: pointer;
                list-style: none;
                user-select: none;
                font-weight: bold;
                color: var(--uui-color-text-alt);
                text-transform: uppercase;
                font-size: 0.75rem;
                letter-spacing: 0.04em;
            }
            /* Hide the native disclosure triangle (we render our own chevron). */
            .block > summary::-webkit-details-marker {
                display: none;
            }
            .block > summary:hover {
                color: var(--uui-color-text);
            }
            .chevron {
                transition: transform 120ms ease;
                font-size: 0.8em;
            }
            .block[open] > summary > .chevron {
                transform: rotate(90deg);
            }
            .info {
                font-size: 0.9em;
                cursor: help;
            }
            /* uui-ref-node doesn't cut its name, and inside it a nowrap line sizes to its full width (flex items
               and fit-content never go below min-content), so a percentage can't cap it. The row is a size
               container instead and the text is capped from the row's width minus what sits beside it (icon,
               padding, and the action bar when the row has one): one line, ellipsis, full text in the title. */
            .memory-row {
                container-type: inline-size;
                --memory-reserve: 4rem;
            }
            .memory-row.has-actions {
                --memory-reserve: 10rem;
            }
            .memory-row.is-held {
                --memory-reserve: 6rem;
            }
            .memory-row.is-held.has-actions {
                --memory-reserve: 16rem;
            }
            .memory-text {
                display: block;
                max-width: calc(100cqw - var(--memory-reserve));
                overflow: hidden;
                text-overflow: ellipsis;
                white-space: nowrap;
            }
            .memory-list {
                display: flex;
                flex-direction: column;
            }
            .block-body {
                padding: 0 var(--uui-size-space-4) var(--uui-size-space-4);
            }
            .block-body > uai-context-picker,
            .block-body > uai-resource-list {
                display: block;
            }
            /* "Shared with" list + the buttons beneath it, mirroring uai-resource-list's compact add-button
               convention (full-width, spaced below the list). */
            .block-body > uai-share-list {
                display: block;
                margin-bottom: var(--uui-size-space-3);
            }
            .footer {
                padding: var(--uui-size-space-4);
            }
            #leave {
                display: flex;
                width: 100%;
            }
            #stop-sharing {
                display: flex;
                width: 100%;
                margin-top: var(--uui-size-space-3);
            }
            /* flex, not block: as a link (href) the button's inner <a> is content-box, so block + 100%
               width spills its padding past the panel edge and adds a horizontal scrollbar. */
            .block-body > uui-button[look="placeholder"] {
                display: flex;
                width: 100%;
            }
            /* Divider between the inherited (project) layer and the conversation's own layer. Only drawn
               when the second (editable) picker actually has items — an empty one shows just its add
               control, where a boundary line would be noise. The has-items class is toggled reactively. */
            .block-body > uai-resource-list + uai-resource-list.has-items,
            .block-body > uai-context-picker + uai-context-picker.has-items {
                border-top: 1px solid var(--uui-color-border);
            }
            .instructions {
                margin: 0;
                white-space: pre-wrap;
            }
            .muted {
                margin: 0;
                color: var(--uui-color-text-alt);
                font-size: 0.9em;
            }
        `,
    ];
}

export default UaiCopilotWorkspaceConversationContextPanelElement;
