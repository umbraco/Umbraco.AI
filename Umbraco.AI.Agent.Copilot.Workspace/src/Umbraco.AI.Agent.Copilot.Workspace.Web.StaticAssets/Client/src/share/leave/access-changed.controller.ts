import { UmbControllerBase } from "@umbraco-cms/backoffice/class-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UMB_ACTION_EVENT_CONTEXT } from "@umbraco-cms/backoffice/action";
import { UaiEntityActionEvent } from "@umbraco-ai/core";
import { UAI_COPILOT_WORKSPACE_HUB_CONTEXT } from "../../hub/copilot-workspace-hub.context.js";
import { uaiSameKey, type UaiHubEvent } from "../../hub/hub.types.js";
import { UAI_CONVERSATION_ENTITY_TYPE, UAI_PROJECT_ENTITY_TYPE } from "../../constants.js";

/**
 * Says when who has access to one chat or project may have changed: it was updated in this tab, or the hub
 * says so. The cause is the same object for everyone listening, so they can share what they read next.
 */
export class UaiAccessChangedController extends UmbControllerBase {
    #actions?: EventTarget;
    readonly #entityType: string;
    readonly #getId: () => string | undefined;
    readonly #onChanged: (cause: object) => void;

    constructor(
        host: UmbControllerHost,
        kind: "conversation" | "project",
        getId: () => string | undefined,
        onChanged: (cause: object) => void,
    ) {
        super(host);
        this.#entityType = kind === "conversation" ? UAI_CONVERSATION_ENTITY_TYPE : UAI_PROJECT_ENTITY_TYPE;
        this.#getId = getId;
        this.#onChanged = onChanged;

        this.consumeContext(UMB_ACTION_EVENT_CONTEXT, (context) => {
            this.#actions?.removeEventListener(UaiEntityActionEvent.UPDATED, this.#onUpdated as EventListener);
            this.#actions = context ?? undefined;
            context?.addEventListener(UaiEntityActionEvent.UPDATED, this.#onUpdated as EventListener);
        });
        this.consumeContext(UAI_COPILOT_WORKSPACE_HUB_CONTEXT, (hub) => {
            this.observe(
                hub?.connection.events$,
                (event) => {
                    if (event && uaiSameKey(this.#changedId(event), this.#getId())) this.#onChanged(event);
                },
                "uaiAccessHubEvents",
            );
        });
    }

    /** The chat or project of this kind whose access the event is about. */
    #changedId(event: UaiHubEvent): string | undefined {
        if (this.#entityType === UAI_PROJECT_ENTITY_TYPE) {
            return event.type === "projectChanged" && event.change === "members" ? event.projectId : undefined;
        }
        // A chat moved into a project is left by leaving the project.
        return event.type === "conversationChanged" && (event.change === "members" || event.change === "project")
            ? event.conversationId
            : undefined;
    }

    #onUpdated = (event: UaiEntityActionEvent) => {
        if (event.getEntityType() === this.#entityType && event.getUnique() === this.#getId()) this.#onChanged(event);
    };

    override destroy(): void {
        this.#actions?.removeEventListener(UaiEntityActionEvent.UPDATED, this.#onUpdated as EventListener);
        super.destroy();
    }
}
