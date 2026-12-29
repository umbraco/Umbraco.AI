import { UmbEntityActionBase, type UmbEntityActionArgs } from "@umbraco-cms/backoffice/entity-action";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { umbConfirmModal, umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { UmbLocalizationController } from "@umbraco-cms/backoffice/localization-api";
import { UaiConversationRepository } from "../repository/conversation.repository.js";
import { UaiProjectRepository } from "../../project/repository/project.repository.js";
import {
    UAI_CONVERSATION_ENTITY_CONTEXT,
    type UaiConversationEntityContext,
} from "../entity/conversation-entity.context.js";
import { UAI_RENAME_CONVERSATION_MODAL } from "../modal/rename-conversation-modal.token.js";
import { UAI_PROJECT_PICKER_MODAL } from "../modal/project-picker-modal.token.js";
import { UAI_ARCHIVE_CONVERSATION_MODAL } from "../modal/archive-conversation-modal.token.js";
import { uaiIsSharedProject, uaiOthersCanSee } from "../archive.helpers.js";
import type { ConversationResponseModel } from "../types.js";

/**
 * Base for conversation entity actions (shown in each sidebar tree item's ⋯ menu). Resolves the
 * conversation from the per-node {@link UaiConversationEntityContext} (falling back to a fetch) and
 * runs the mutation through the repository, which dispatches a `UaiEntityActionEvent` on the shared
 * action-event bus so the sidebar refreshes. Toggle pairs (Pin/Unpin, Archive/Unarchive) are gated by
 * the state conditions, not by execute().
 */
abstract class UaiConversationActionBase extends UmbEntityActionBase<never> {
    protected repository = new UaiConversationRepository(this);
    #context?: UaiConversationEntityContext;

    constructor(host: UmbControllerHost, args: UmbEntityActionArgs<never>) {
        super(host, args);
        this.consumeContext(UAI_CONVERSATION_ENTITY_CONTEXT, (context) => {
            this.#context = context;
        });
    }

    /** The row's chat. A "shared with me" row has none. */
    protected getRowModel(): ConversationResponseModel | undefined {
        return this.#context?.getModel();
    }

    /** Prefer the live model from the node context; fall back to a fetch by unique. */
    protected async resolveConversation(): Promise<ConversationResponseModel | undefined> {
        const fromContext = this.#context?.getModel();
        if (fromContext) return fromContext;
        if (!this.args.unique) return undefined;
        const { data } = await this.repository.requestById(this.args.unique);
        return data ?? undefined;
    }
}

export class UaiConversationPinAction extends UaiConversationActionBase {
    override async execute(): Promise<void> {
        if (this.args.unique) await this.repository.setPinned(this.args.unique, true);
    }
}

export class UaiConversationUnpinAction extends UaiConversationActionBase {
    override async execute(): Promise<void> {
        if (this.args.unique) await this.repository.setPinned(this.args.unique, false);
    }
}

/**
 * Archives a chat. Its owner, while others can see it, is asked who it is for. Anyone else archives it for
 * themselves, and the owner of a chat nobody else can see archives it outright.
 */
export class UaiConversationArchiveAction extends UaiConversationActionBase {
    override async execute(): Promise<void> {
        const id = this.args.unique;
        if (!id) return;
        const forEveryone = await this.#forEveryone(id);
        if (forEveryone === undefined) return;
        await this.repository.setArchived(id, true, forEveryone);
    }

    /** Undefined when the user cancels. */
    async #forEveryone(id: string): Promise<boolean | undefined> {
        const row = this.getRowModel();
        if (row && row.access !== "Owner") return false;

        // Read again: the row may be older than who has access now, and a "shared with me" row doesn't say
        // whether its user is standing in for the owner.
        const { data } = await this.repository.requestById(id, { disableNotifications: true });
        const chat = data ?? row;
        if (chat?.access !== "Owner") return false;

        let project;
        if (chat.projectId) {
            const projects = new UaiProjectRepository(this);
            ({ data: project } = await projects.requestById(chat.projectId, { disableNotifications: true }));
        }
        if (!uaiOthersCanSee(chat, project && uaiIsSharedProject(project))) return true;

        const choice = await umbOpenModal(this, UAI_ARCHIVE_CONVERSATION_MODAL, {
            value: { forEveryone: false },
        }).catch(() => undefined);
        return choice?.forEveryone;
    }
}

/** Restores a chat. The owner restores it for everyone, which also ends their own archive. */
export class UaiConversationUnarchiveAction extends UaiConversationActionBase {
    override async execute(): Promise<void> {
        const id = this.args.unique;
        if (!id) return;
        await this.repository.setArchived(id, false, this.getRowModel()?.access === "Owner");
    }
}

export class UaiConversationRenameAction extends UaiConversationActionBase {
    override async execute(): Promise<void> {
        const conversation = await this.resolveConversation();
        if (!conversation) return;
        const result = await umbOpenModal(this, UAI_RENAME_CONVERSATION_MODAL, {
            data: { value: conversation.title ?? "" },
        }).catch(() => undefined);
        const title = result?.name?.trim();
        if (!title || title === (conversation.title ?? "")) return;
        await this.repository.rename(conversation, title);
    }
}

export class UaiConversationMoveAction extends UaiConversationActionBase {
    override async execute(): Promise<void> {
        const conversation = await this.resolveConversation();
        if (!conversation) return;

        const localize = new UmbLocalizationController(this);
        const { data } = await new UaiProjectRepository(this).requestCollection();

        const chosen = await umbOpenModal(this, UAI_PROJECT_PICKER_MODAL, {
            data: {
                headline: localize.term("uaiCopilotWorkspace_moveHeadline"),
                noProjectLabel: localize.term("uaiCopilotWorkspace_moveNoProject"),
                projects: (data?.items ?? []).map((p) => ({ id: p.id, name: p.name, description: p.description })),
            },
        }).catch(() => undefined);
        if (!chosen) return;

        const projectId = chosen.projectId;
        if ((conversation.projectId ?? null) === projectId) return;
        await this.repository.moveToProject(conversation, projectId);
    }
}

export class UaiConversationDeleteAction extends UaiConversationActionBase {
    override async execute(): Promise<void> {
        const unique = this.args.unique;
        if (!unique) return;
        await umbConfirmModal(this, {
            headline: "#uaiCopilotWorkspace_deleteConfirmTitle",
            content: "#uaiCopilotWorkspace_deleteConfirmMessage",
            color: "danger",
            confirmLabel: "#uaiCopilotWorkspace_actionDelete",
        });
        const { error } = await this.repository.delete(unique);
        if (error) return;
    }
}
