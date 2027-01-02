import { UmbConditionBase } from "@umbraco-cms/backoffice/extension-registry";
import type {
    UmbConditionConfigBase,
    UmbConditionControllerArguments,
    UmbExtensionCondition,
} from "@umbraco-cms/backoffice/extension-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UMB_ENTITY_CONTEXT } from "@umbraco-cms/backoffice/entity";
import { mergeObservables } from "@umbraco-cms/backoffice/observable-api";
import { UAI_CONVERSATION_ENTITY_CONTEXT } from "../../conversation/entity/conversation-entity.context.js";
import { UaiProjectRepository } from "../../project/repository/project.repository.js";
import { UAI_EMPTY_GUID } from "../../project/types.js";
import { uaiViewerModel } from "./leave.helpers.js";
import { UaiAccessChangedController } from "./access-changed.controller.js";
import { uaiResolveConversationLeave, uaiResolveProjectLeave, type UaiKnownConversation } from "./leave.flows.js";

export const UAI_CONVERSATION_LEAVE_CONDITION = "Uai.CopilotWorkspace.Condition.ConversationLeave";
export const UAI_PROJECT_ACCESS_CONDITION = "Uai.CopilotWorkspace.Condition.ProjectAccess";

/** Permits a chat's Leave action for those who have a leave to take. */
export class UaiConversationLeaveCondition
    extends UmbConditionBase<UmbConditionConfigBase>
    implements UmbExtensionCondition
{
    constructor(host: UmbControllerHost, args: UmbConditionControllerArguments<UmbConditionConfigBase>) {
        super(host, args);
        let asked = 0;
        let id: string | undefined;
        let row: UaiKnownConversation["sharedRow"];
        let viewerModel: UaiKnownConversation["model"];
        const ask = async (known: UaiKnownConversation) => {
            if (!id) return;
            const request = ++asked;
            const target = await uaiResolveConversationLeave(this, id, known);
            if (request === asked) this.permitted = !!target;
        };
        this.consumeContext(UAI_CONVERSATION_ENTITY_CONTEXT, (context) => {
            if (!context) return;
            this.observe(
                mergeObservables([context.model, context.sharedRow], ([model, sharedRow]) => ({ model, sharedRow })),
                ({ model, sharedRow }) => {
                    id = model?.id ?? sharedRow?.id;
                    row = sharedRow;
                    viewerModel = uaiViewerModel(model);
                    void ask({ model, sharedRow });
                },
                "uaiLeaveSubject",
            );
        });
        // Read from the server: the row's own copy may be older than the change.
        new UaiAccessChangedController(
            this,
            "conversation",
            () => id,
            () => void ask({ sharedRow: row, model: viewerModel }),
        );
    }
}

/** `owner`: only the owner. `writer`: the owner and collaborators. `leave`: anyone with a leave to take. */
export type UaiProjectAccessMatch = "owner" | "writer" | "leave";

export interface UaiProjectAccessConditionConfig extends UmbConditionConfigBase {
    match: UaiProjectAccessMatch;
}

// A project's actions are set up together, so they share one read. After a change, only a read started for
// that change will do.
const reading = new Map<string, { cause?: object; pending: Promise<unknown> }>();

function shared<T>(key: string, cause: object | undefined, read: () => Promise<T>): Promise<T> {
    const current = reading.get(key);
    if (current && (!cause || current.cause === cause)) return current.pending as Promise<T>;

    const entry = { cause, pending: undefined as unknown as Promise<T> };
    entry.pending = read().finally(() => {
        if (reading.get(key) === entry) reading.delete(key);
    });
    reading.set(key, entry);
    return entry.pending;
}

/** Permits a project's entity actions by what the user may do with it. */
export class UaiProjectAccessCondition
    extends UmbConditionBase<UaiProjectAccessConditionConfig>
    implements UmbExtensionCondition
{
    constructor(host: UmbControllerHost, args: UmbConditionControllerArguments<UaiProjectAccessConditionConfig>) {
        super(host, args);
        let asked = 0;
        let id: string | undefined;
        const ask = async (cause?: object) => {
            if (!id) return;
            // A project that isn't saved yet is its creator's, and there is nothing to read.
            if (id === UAI_EMPTY_GUID) {
                asked++;
                this.permitted = this.config.match !== "leave";
                return;
            }
            const request = ++asked;
            const permitted = await this.#isPermitted(id, cause);
            if (request === asked) this.permitted = permitted;
        };
        this.consumeContext(UMB_ENTITY_CONTEXT, (context) => {
            this.observe(
                context?.unique,
                (unique) => {
                    id = unique ?? undefined;
                    void ask();
                },
                "uaiProjectUnique",
            );
        });
        new UaiAccessChangedController(this, "project", () => id, ask);
    }

    async #isPermitted(id: string, cause?: object): Promise<boolean> {
        if (this.config.match === "leave") {
            return !!(await shared(`leave:${id}`, cause, () => uaiResolveProjectLeave(this, id)));
        }
        const { data } = await shared(`project:${id}`, cause, () =>
            new UaiProjectRepository(this).requestById(id, { disableNotifications: true }),
        );
        if (this.config.match === "owner") return data?.access === "Owner";
        return data?.access === "Owner" || data?.access === "Collaborator";
    }
}
