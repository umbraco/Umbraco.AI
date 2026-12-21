import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import { myMemoryStore } from "./my-memory.store.js";
import type { UaiMemoryGroupModel, UaiMemoryModel, UaiMemoryMoveOption, UaiMyMemoryModel } from "../types.js";

const elementName = "uai-my-memory-user-profile-app";

/**
 * The "Your AI memory" user profile app: everything agents remember about the signed-in user, grouped
 * into "About you" and one group per agent, with edit and delete. The personal switch is a row in
 * core's "Your AI" box above (`uaiUserProfileProperty`), not here.
 */
@customElement(elementName)
export class UaiMyMemoryUserProfileAppElement extends UmbLitElement {
    #notificationContext?: typeof UMB_NOTIFICATION_CONTEXT.TYPE;

    @state() private _model?: UaiMyMemoryModel;

    constructor() {
        super();
        this.consumeContext(UMB_NOTIFICATION_CONTEXT, (context) => {
            this.#notificationContext = context;
        });
        this.observe(myMemoryStore.model, (model) => (this._model = model));
        void this.#load();
    }

    async #load() {
        const { error } = await myMemoryStore.load(this);
        if (error) {
            this.#notificationContext?.peek("danger", {
                data: { message: this.localize.term("uaiMemory_loadFailed") },
            });
        }
    }

    #groups(model: UaiMyMemoryModel): UaiMemoryGroupModel[] {
        const groups: UaiMemoryGroupModel[] = [];
        if (model.aboutYou.length > 0) {
            groups.push({
                key: "about-you",
                headline: this.localize.term("uaiMemory_aboutYouGroup"),
                note: this.localize.term(
                    model.aboutYouEnabled ? "uaiMemory_aboutYouNote" : "uaiMemory_aboutYouNotePaused",
                ),
                memories: model.aboutYou,
            });
        }
        for (const agent of model.agents) {
            if (agent.memories.length === 0) continue;
            groups.push({
                key: agent.agentId,
                headline: agent.agentName,
                note: this.localize.term(agent.memoryOff ? "uaiMemory_agentGroupNoteOff" : "uaiMemory_agentGroupNote"),
                memories: agent.memories,
            });
        }
        return groups;
    }

    #onUpdated(event: Event) {
        myMemoryStore.replaceMemory((event as CustomEvent<UaiMemoryModel>).detail);
    }

    #onDeleted(event: Event) {
        myMemoryStore.removeMemory((event as CustomEvent<string>).detail);
    }

    // A move changes which group the memory is in, so load the groups again from the server.
    #onMoved() {
        void this.#load();
    }

    /**
     * Facts move between "About you" and agent memory. Agent memory can go to About you while the user's
     * personal memory is on; About you can go to any listed agent whose memory isn't off. Lessons stay put,
     * and the server still checks the agent allows "About you".
     */
    // Who uses the memory now: "Every agent" for About you, "<agent> only" for one agent's memory.
    #currentPlace = (memory: UaiMemoryModel): string => {
        if (memory.spaceType.toLowerCase() === "user") return this.localize.term("uaiMemory_usedByEveryAgent");
        const agent = this._model?.agents.find((a) => a.agentId === memory.agentId);
        return agent?.agentName
            ? this.localize.term("uaiMemory_usedByAgentOnly", agent.agentName)
            : this.localize.term("uaiMemory_usedByOneAgent");
    };

    #moveOptions = (memory: UaiMemoryModel): UaiMemoryMoveOption[] => {
        const model = this._model;
        if (!model || memory.kind.toLowerCase() !== "fact" || memory.status.toLowerCase() !== "active") return [];
        if (memory.spaceType.toLowerCase() === "user-agent") {
            const personalOn = model.aboutYouEnabled && model.personalMemoryPolicy !== "notAllowed";
            return personalOn
                ? [
                      {
                          label: this.localize.term("uaiMemory_usedByEveryAgent"),
                          target: { spaceType: "user", spaceKey: memory.spaceKey, agentId: memory.agentId },
                      },
                  ]
                : [];
        }
        if (memory.spaceType.toLowerCase() === "user") {
            return model.agents
                .filter((agent) => !agent.memoryOff)
                .map((agent) => ({
                    label: this.localize.term("uaiMemory_usedByAgentOnly", agent.agentName),
                    target: { spaceType: "user-agent", spaceKey: memory.spaceKey, agentId: agent.agentId },
                }));
        }
        return [];
    };

    override render() {
        if (!this._model) return html`<uui-loader-bar></uui-loader-bar>`;
        const groups = this.#groups(this._model);
        return html`
            ${this._model.siteMemoryEnabled
                ? nothing
                : html`<p id="site-off-note">${this.localize.term("uaiMemory_siteOffNote")}</p>`}
            <uui-box headline=${this.localize.term("uaiMemory_myMemoryHeadline")}>
                ${groups.length === 0
                    ? html`<p id="empty">${this.localize.term("uaiMemory_emptyState")}</p>`
                    : html`<uai-memory-list
                          .groups=${groups}
                          stacked
                          hide-status
                          hide-saved-by
                          @uai-memory-updated=${this.#onUpdated}
                          @uai-memory-deleted=${this.#onDeleted}
                          @uai-memory-moved=${this.#onMoved}
                          .moveOptions=${this.#moveOptions}
                          .currentPlace=${this.#currentPlace}
                      ></uai-memory-list>`}
            </uui-box>
        `;
    }

    static override styles = [
        UmbTextStyles,
        css`
            :host {
                display: block;
            }

            #site-off-note {
                margin: 0 0 var(--uui-size-space-4);
                color: var(--uui-color-text-alt);
            }

            uui-box {
                --uui-box-default-padding: 0;
                /* Clip the list's group bands to the box's rounded corners. */
                overflow: hidden;
            }

            #empty {
                margin: 0;
                padding: var(--uui-size-space-5);
                color: var(--uui-color-text-alt);
            }
        `,
    ];
}

export default UaiMyMemoryUserProfileAppElement;

declare global {
    interface HTMLElementTagNameMap {
        [elementName]: UaiMyMemoryUserProfileAppElement;
    }
}
