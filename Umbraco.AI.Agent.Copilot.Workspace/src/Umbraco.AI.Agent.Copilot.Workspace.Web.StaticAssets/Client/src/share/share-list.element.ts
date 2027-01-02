import { css, customElement, html, nothing, property, repeat } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { uaiSameKey } from "../hub/hub.types.js";
import type { UaiShare, UaiShareTarget } from "./share.entity.js";
import "./share-row.element.js";

/** The "Shared with" rows of a chat or project: the owner, when that is someone else, then each person. */
@customElement("uai-share-list")
export class UaiShareListElement extends UmbLitElement {
    @property({ attribute: false })
    shares: UaiShare[] = [];

    /** The owner's name, when the reader should see them listed. */
    @property({ attribute: false })
    ownerName?: string;

    @property({ attribute: false })
    currentUserKey?: string;

    @property({ attribute: false })
    target?: UaiShareTarget;

    override render() {
        if (!this.ownerName && this.shares.length === 0) return nothing;
        return html`
            <uui-ref-list>
                ${this.ownerName
                    ? html`<uui-ref-node
                          class="owner"
                          name=${this.ownerName}
                          detail=${this.localize.term("uaiCopilotWorkspace_shareRoleOwner")}
                          readonly
                      >
                          <uui-icon slot="icon" name="icon-user"></uui-icon>
                      </uui-ref-node>`
                    : nothing}
                ${repeat(
                    this.shares,
                    (share) => share.userKey,
                    (share) =>
                        html`<uai-share-row
                            .share=${share}
                            .target=${this.target}
                            ?isSelf=${uaiSameKey(share.userKey, this.currentUserKey)}
                        ></uai-share-row>`,
                )}
            </uui-ref-list>
        `;
    }

    static override styles = [
        css`
            :host {
                display: block;
            }
        `,
    ];
}

declare global {
    interface HTMLElementTagNameMap {
        "uai-share-list": UaiShareListElement;
    }
}
