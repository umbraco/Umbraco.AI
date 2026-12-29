import { UmbContextBase, UmbControllerBase } from "@umbraco-cms/backoffice/class-api";
import { UmbContextToken } from "@umbraco-cms/backoffice/context-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbModalRouteRegistrationController } from "@umbraco-cms/backoffice/router";
import {
    uaiHandOverAndLeave,
    uaiNotifyLeaveUnavailable,
    uaiResolveConversationLeave,
    uaiResolveProjectLeave,
    type UaiLeaveKind,
} from "./leave.flows.js";
import { UAI_OWNER_LEAVE_MODAL } from "./owner-leave-modal.token.js";

type OpenOwnerLeave = (kind: UaiLeaveKind, id: string) => void;

/**
 * Lets anything in the section open the owner's leave dialog, the sidebar included. The dialog is a routed
 * modal, so it is registered by the view that is open (see {@link UaiOwnerLeaveRouteController}) and keeps
 * that view's address underneath.
 */
export class UaiOwnerLeaveContext extends UmbContextBase {
    #openers: OpenOwnerLeave[] = [];

    constructor(host: UmbControllerHost) {
        super(host, UAI_OWNER_LEAVE_CONTEXT);
    }

    /** The newest view wins: an outgoing one can still be there while the next is set up. */
    addOpener(opener: OpenOwnerLeave): void {
        this.#openers.push(opener);
    }

    removeOpener(opener: OpenOwnerLeave): void {
        this.#openers = this.#openers.filter((x) => x !== opener);
    }

    /** False when no view is open that can show the dialog. */
    open(kind: UaiLeaveKind, id: string): boolean {
        const opener = this.#openers[this.#openers.length - 1];
        opener?.(kind, id);
        return !!opener;
    }
}

export const UAI_OWNER_LEAVE_CONTEXT = new UmbContextToken<UaiOwnerLeaveContext>("UaiOwnerLeaveContext");

/** Registers the owner's leave dialog under the routed view that creates this. */
export class UaiOwnerLeaveRouteController extends UmbControllerBase {
    #context?: UaiOwnerLeaveContext;
    #opener?: OpenOwnerLeave;

    constructor(host: UmbControllerHost) {
        super(host);
        new UmbModalRouteRegistrationController(host, UAI_OWNER_LEAVE_MODAL)
            .addAdditionalPath("leave/:kind/:id")
            .onSetup(async ({ kind, id }) => {
                // Read again, so the address works after a reload too.
                const target =
                    kind === "project"
                        ? await uaiResolveProjectLeave(this, id)
                        : await uaiResolveConversationLeave(this, id);
                if (target?.mode !== "handOver") {
                    void uaiNotifyLeaveUnavailable(this);
                    return false;
                }
                const { mode: _, ...data } = target;
                return { data, value: { userKey: "", stay: false } };
            })
            .onSubmit((value, data) => {
                if (data && value?.userKey) void uaiHandOverAndLeave(this, data, value);
            })
            .observeRouteBuilder((builder) => {
                this.#remove();
                this.#opener = (kind, id) => window.history.pushState({}, "", builder({ kind, id }));
                this.#context?.addOpener(this.#opener);
            });

        this.consumeContext(UAI_OWNER_LEAVE_CONTEXT, (context) => {
            this.#context = context;
            if (this.#opener) context?.addOpener(this.#opener);
        });
    }

    #remove(): void {
        if (this.#opener) this.#context?.removeOpener(this.#opener);
    }

    override destroy(): void {
        this.#remove();
        super.destroy();
    }
}
