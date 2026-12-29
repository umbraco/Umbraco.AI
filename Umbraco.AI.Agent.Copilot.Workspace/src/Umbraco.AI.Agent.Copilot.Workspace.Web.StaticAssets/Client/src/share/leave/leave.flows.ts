import type { UmbClassInterface } from "@umbraco-cms/backoffice/class-api";
import { UMB_ACTION_EVENT_CONTEXT } from "@umbraco-cms/backoffice/action";
import { UmbLocalizationController } from "@umbraco-cms/backoffice/localization-api";
import { umbConfirmModal } from "@umbraco-cms/backoffice/modal";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import { escapeForLocalizedHtml } from "@umbraco-ai/agent";
import { UaiEntityActionEvent } from "@umbraco-ai/core";
import { UaiConversationRepository } from "../../conversation/repository/conversation.repository.js";
import { uaiMakeOwnerErrorKey } from "../../conversation/workspace/conversation-context-panel.helpers.js";
import type { ConversationResponseModel } from "../../conversation/types.js";
import { UaiProjectRepository } from "../../project/repository/project.repository.js";
import {
    copilotWorkspaceConversationPath,
    copilotWorkspaceProjectPath,
    navigateToWorkspacePath,
    UAI_COPILOT_WORKSPACE_SECTION_PATH,
} from "../../paths.js";
import { UAI_CONVERSATION_ENTITY_TYPE, UAI_PROJECT_ENTITY_TYPE } from "../../constants.js";
import { uaiSameKey } from "../../hub/hub.types.js";
import type { UaiShare } from "../share.entity.js";
import { uaiChatLeaveKind, uaiCollaborators, uaiProjectLeaveKind } from "./leave.helpers.js";
import { uaiCancelExpectedLoss, uaiExpectLoss } from "./leaving.js";

export type UaiLeaveKind = "conversation" | "project";

interface LeaveSubject {
    kind: UaiLeaveKind;
    id: string;
    name: string;
}

export interface UaiMemberLeaveTarget extends LeaveSubject {
    mode: "member";
    ownerName: string;
    /** They still read it through its project once their own share is gone. */
    keepsAccess?: boolean;
}

export interface UaiHandOverTarget extends LeaveSubject {
    mode: "handOver";
    collaborators: UaiShare[];
}

export type UaiLeaveTarget = UaiMemberLeaveTarget | UaiHandOverTarget;

/** What a sidebar row already knows about the chat. A "shared with me" row has no model. */
export interface UaiKnownConversation {
    model?: ConversationResponseModel;
    sharedRow?: { title: string; ownerName: string };
}

const SILENT = { disableNotifications: true };

const PAGE = 200;

/** Reads page after page until the chat turns up. */
async function findPaged<T>(
    read: (skip: number) => Promise<{ data?: { items: T[]; total: number } }>,
    isIt: (item: T) => boolean,
): Promise<T | undefined> {
    for (let skip = 0; ; skip += PAGE) {
        const { data } = await read(skip);
        const found = data?.items.find(isIt);
        if (found || !data || skip + PAGE >= data.total) return found;
    }
}

/** The user's own share of the chat, or undefined when they have none. */
function findShare(repository: UaiConversationRepository, id: string) {
    return findPaged(
        (skip) => repository.requestSharedWithMe(skip, PAGE),
        (share) => uaiSameKey(share.conversationId, id),
    );
}

// The user's chat list has the chats of their projects, and none that are only shared with them.
async function isListedInProject(repository: UaiConversationRepository, id: string, title?: string | null) {
    const found = await findPaged(
        (skip) => repository.requestCollection({ filter: title || undefined, includeArchived: true, skip, take: PAGE }),
        (chat) => uaiSameKey(chat.id, id),
    );
    return !!found?.projectId;
}

/** How the user can leave the chat, or undefined when they can't. */
export async function uaiResolveConversationLeave(
    host: UmbClassInterface,
    id: string,
    known: UaiKnownConversation = {},
): Promise<UaiLeaveTarget | undefined> {
    const repository = new UaiConversationRepository(host);

    if (known.sharedRow) {
        // A Viewer can't read the chat this way, and has no project. Someone who can may be in its project.
        const { data } = await repository.requestById(id, SILENT);
        if (data?.projectId) return undefined;
        // A shared view can also be reached through a project alone, and then there is no share to leave.
        const share = await findShare(repository, id);
        if (!share) return undefined;
        const { title, ownerName } = known.sharedRow;
        const target: UaiMemberLeaveTarget = { mode: "member", kind: "conversation", id, name: title, ownerName };
        return (await isListedInProject(repository, id, share.title)) ? { ...target, keepsAccess: true } : target;
    }

    const chat = known.model ?? (await repository.requestById(id, SILENT)).data;
    if (!chat) return undefined;

    const subject = {
        kind: "conversation" as const,
        id,
        name:
            chat.title?.trim() || new UmbLocalizationController(host).term("uaiCopilotWorkspace_untitledConversation"),
    };
    // A project's Viewer may also have a share of the chat itself, and can leave that.
    if (chat.access === "Viewer" && chat.projectId) {
        if (!(await findShare(repository, id))) return undefined;
        return { ...subject, mode: "member", ownerName: chat.startedByName, keepsAccess: true };
    }

    // Only an owner who could hand it over needs the list read.
    let collaborators: UaiShare[] = [];
    if (chat.hasActiveShares && uaiChatLeaveKind(chat, 1) === "handOver") {
        collaborators = uaiCollaborators((await repository.getShares(id)).data ?? []);
    }

    const mode = uaiChatLeaveKind(chat, collaborators.length);
    if (mode === "handOver") return { ...subject, mode, collaborators };
    return mode ? { ...subject, mode, ownerName: chat.startedByName } : undefined;
}

/** How the user can leave the project, or undefined when they can't. */
export async function uaiResolveProjectLeave(host: UmbClassInterface, id: string): Promise<UaiLeaveTarget | undefined> {
    const repository = new UaiProjectRepository(host);
    const { data: project } = await repository.requestById(id, SILENT);
    if (!project) return undefined;

    const subject = { kind: "project" as const, id, name: project.name };
    let collaborators: UaiShare[] = [];
    if (project.access === "Owner" && project.hasActiveShares) {
        collaborators = uaiCollaborators((await repository.getShares(id)).data ?? []);
    }

    const mode = uaiProjectLeaveKind(project.access, collaborators.length);
    if (mode === "handOver") return { ...subject, mode, collaborators };
    return mode ? { ...subject, mode, ownerName: project.ownerName } : undefined;
}

/** Says that leaving isn't on offer after all, so choosing it never does nothing. */
export async function uaiNotifyLeaveUnavailable(host: UmbClassInterface): Promise<void> {
    const localize = new UmbLocalizationController(host);
    const notifications = await host.getContext(UMB_NOTIFICATION_CONTEXT);
    notifications?.peek("warning", { data: { message: localize.term("uaiCopilotWorkspace_leaveUnavailable") } });
}

/** What the user chose to leave: a member is asked to confirm, an owner gets the dialog for handing it over. */
export async function uaiStartLeave(
    host: UmbClassInterface,
    resolve: () => Promise<UaiLeaveTarget | undefined>,
    ownerLeave?: { open(kind: UaiLeaveKind, id: string): boolean },
): Promise<void> {
    const target = await resolve();
    if (target?.mode === "member") return uaiLeaveAsMember(host, target);
    if (target && ownerLeave?.open(target.kind, target.id)) return;
    await uaiNotifyLeaveUnavailable(host);
}

/** Asks, then takes the user's own access away. */
export async function uaiLeaveAsMember(host: UmbClassInterface, target: UaiMemberLeaveTarget): Promise<void> {
    const localize = new UmbLocalizationController(host);
    const context = await contextsFor(host);
    const { notifications } = context;
    const isChat = target.kind === "conversation";

    try {
        await umbConfirmModal(host, {
            headline: localize.term(
                isChat ? "uaiCopilotWorkspace_leaveChatHeadline" : "uaiCopilotWorkspace_leaveProjectHeadline",
            ),
            // The dialog renders its content as HTML.
            content: isChat
                ? localize.term(
                      target.keepsAccess
                          ? "uaiCopilotWorkspace_leaveChatConfirmInProject"
                          : "uaiCopilotWorkspace_leaveChatConfirm",
                      escapeForLocalizedHtml(target.name),
                      escapeForLocalizedHtml(target.ownerName),
                  )
                : localize.term("uaiCopilotWorkspace_leaveProjectConfirm", escapeForLocalizedHtml(target.name)),
            color: "danger",
            confirmLabel: localize.term("uaiCopilotWorkspace_leave"),
        });
    } catch {
        return; // Cancelled: nothing changes.
    }

    if (!target.keepsAccess) uaiExpectLoss(target.id);
    const repository = isChat ? new UaiConversationRepository(host) : new UaiProjectRepository(host);
    const { error } = await repository.leave(target.id);
    if (error) {
        uaiCancelExpectedLoss(target.id);
        notifications?.peek("danger", {
            data: { message: localize.term("uaiCopilotWorkspace_leaveFailed", target.name) },
        });
        return;
    }

    notifications?.peek("positive", {
        data: { message: localize.term("uaiCopilotWorkspace_leftNotice", target.name) },
    });
    if (target.keepsAccess) {
        // Still readable, so nothing closes; the lists read again.
        context.actions?.dispatchEvent(UaiEntityActionEvent.updated(target.id, entityTypeOf(target.kind)));
        return;
    }
    await gone(context, target);
}

/** Hands the chat or project to a collaborator, and leaves unless the owner asked to stay. */
export async function uaiHandOverAndLeave(
    host: UmbClassInterface,
    target: Omit<UaiHandOverTarget, "mode">,
    choice: { userKey: string; stay: boolean },
): Promise<void> {
    const localize = new UmbLocalizationController(host);
    const context = await contextsFor(host);
    const { notifications } = context;
    const isChat = target.kind === "conversation";

    if (!choice.stay) uaiExpectLoss(target.id);
    const repository = isChat ? new UaiConversationRepository(host) : new UaiProjectRepository(host);
    const { error } = await repository.transferOwner(target.id, choice.userKey, !choice.stay);
    if (error) {
        uaiCancelExpectedLoss(target.id);
        // The collaborators were picked from, so a chat's project never comes into it.
        notifications?.peek("danger", { data: { message: localize.term(uaiMakeOwnerErrorKey(error, false)) } });
        return;
    }

    const newOwner = target.collaborators.find((share) => share.userKey === choice.userKey)?.userName ?? "";
    notifications?.peek("positive", {
        data: {
            message: choice.stay
                ? localize.term("uaiCopilotWorkspace_handedOverNotice", newOwner, target.name)
                : localize.term("uaiCopilotWorkspace_leftNotice", target.name),
        },
    });

    if (choice.stay) {
        context.actions?.dispatchEvent(UaiEntityActionEvent.updated(target.id, entityTypeOf(target.kind)));
        return;
    }
    await gone(context, target);
}

function entityTypeOf(kind: UaiLeaveKind): string {
    return kind === "conversation" ? UAI_CONVERSATION_ENTITY_TYPE : UAI_PROJECT_ENTITY_TYPE;
}

/**
 * What is needed after the request, all taken before it. The server can say access went before it answers, which
 * closes the view this started from, and a closed view can look nothing up.
 */
async function contextsFor(host: UmbClassInterface) {
    return {
        notifications: await host.getContext(UMB_NOTIFICATION_CONTEXT),
        actions: await host.getContext(UMB_ACTION_EVENT_CONTEXT),
        chats: new UaiConversationRepository(host),
    };
}

/** The user has no access any more: the sidebar drops it, and what was open of it closes. */
async function gone({ actions, chats }: Awaited<ReturnType<typeof contextsFor>>, subject: LeaveSubject): Promise<void> {
    const wasOpen = await isShowing(chats, subject);
    // The lists read again, and an open project editor redirects itself.
    actions?.dispatchEvent(UaiEntityActionEvent.deleted(subject.id, entityTypeOf(subject.kind)));
    // An open project editor may have got there already.
    if (wasOpen && window.location.pathname !== UAI_COPILOT_WORKSPACE_SECTION_PATH) {
        navigateToWorkspacePath(UAI_COPILOT_WORKSPACE_SECTION_PATH);
    }
}

async function isShowing(repository: UaiConversationRepository, { kind, id }: LeaveSubject): Promise<boolean> {
    const { pathname, search } = window.location;
    if (kind === "conversation") return pathname.includes(copilotWorkspaceConversationPath(id));
    if (pathname.includes(copilotWorkspaceProjectPath(id))) return true;
    if (new URLSearchParams(search).get("projectId") === id) return true; // a draft in the project

    // A chat in the project goes with it, unless it is also shared with them directly.
    const openChat = new RegExp(`${copilotWorkspaceConversationPath("")}(?!create)([^/]+)`).exec(pathname)?.[1];
    if (!openChat) return false;
    const chatId = decodeURIComponent(openChat);
    if ((await repository.requestById(chatId, SILENT)).data) return false;
    return !(await repository.requestSharedView(chatId, SILENT)).data;
}
