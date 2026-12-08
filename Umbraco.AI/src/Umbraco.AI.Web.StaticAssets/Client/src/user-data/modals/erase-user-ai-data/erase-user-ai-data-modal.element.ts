import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import { UAI_USER_DATA_ERASE_ITEM_EXTENSION_TYPE } from "../../extensions/uai-user-data-erase-item.extension.js";
import type { ManifestUaiUserDataEraseItem } from "../../extensions/uai-user-data-erase-item.extension.js";
import { UaiUserDataRepository } from "../../repository/user-data.repository.js";
import type { UaiEraseUserAiDataModalData } from "./erase-user-ai-data-modal.token.js";

// Intl.ListFormat is in every supported browser but not in this project's TypeScript lib target.
const ListFormat = (
    Intl as unknown as {
        ListFormat: new (
            locale: string,
            options: { style: string; type: string },
        ) => { format(items: string[]): string };
    }
).ListFormat;

/**
 * Danger confirm dialog for erasing a user's AI data. It runs the erase itself, so a failed call
 * shows an error and leaves the dialog open to try again.
 *
 * @element uai-erase-user-ai-data-modal
 */
@customElement("uai-erase-user-ai-data-modal")
export class UaiEraseUserAiDataModalElement extends UmbModalBaseElement<UaiEraseUserAiDataModalData, undefined> {
    #notificationContext?: typeof UMB_NOTIFICATION_CONTEXT.TYPE;

    @state()
    private _items: Array<ManifestUaiUserDataEraseItem> = [];

    @state()
    private _erasing = false;

    constructor() {
        super();
        this.consumeContext(UMB_NOTIFICATION_CONTEXT, (context) => {
            this.#notificationContext = context;
        });
        this.observe(umbExtensionsRegistry.byType(UAI_USER_DATA_ERASE_ITEM_EXTENSION_TYPE), (items) => {
            this._items = [...items].sort((a, b) => (a.weight ?? 0) - (b.weight ?? 0));
        });
    }

    async #onErase() {
        if (!this.data || this._erasing) return;
        this._erasing = true;
        const { userKey, userName } = this.data;

        const { error } = await new UaiUserDataRepository(this).erase(userKey);
        this._erasing = false;

        if (error) {
            this.#notificationContext?.peek("danger", {
                data: { message: this.localize.term("uaiUserData_eraseFailed", userName) },
            });
            return;
        }

        this.#notificationContext?.peek("positive", {
            data: { message: this.localize.term("uaiUserData_erased", userName) },
        });
        this._submitModal();
    }

    /** The labels each installed package registered, joined as a readable list. */
    #itemsText() {
        const labels = this._items.map((item) => this.localize.string(item.meta.label));
        return new ListFormat(this.localize.lang(), { style: "long", type: "conjunction" }).format(labels);
    }

    /** The notes the registered items add, in item order, each shown once. */
    #notes() {
        const notes = this._items.flatMap((item) => (item.meta.note ? [this.localize.string(item.meta.note)] : []));
        return [...new Set(notes)];
    }

    override render() {
        if (!this.data) return nothing;

        // umb-localize escapes its arguments, so the user's name and the labels never render as markup.
        return html`
            <uui-dialog-layout class="uui-text" headline=${this.localize.term("uaiUserData_eraseHeadline")}>
                <p>
                    <umb-localize
                        key="uaiUserData_eraseConfirm"
                        .args=${[this.data.userName, this.#itemsText()]}
                    ></umb-localize>
                </p>
                <p>${this.#notes().map((note) => `${note} `)} ${this.localize.term("uaiUserData_eraseIrreversible")}</p>
                <uui-button
                    slot="actions"
                    id="cancel"
                    label=${this.localize.term("general_cancel")}
                    ?disabled=${this._erasing}
                    @click=${this._rejectModal}
                ></uui-button>
                <uui-button
                    slot="actions"
                    id="erase"
                    color="danger"
                    look="primary"
                    label=${this.localize.term("uaiUserData_eraseButton")}
                    .state=${this._erasing ? "waiting" : undefined}
                    @click=${this.#onErase}
                ></uui-button>
            </uui-dialog-layout>
        `;
    }

    static override styles = [
        UmbTextStyles,
        css`
            uui-dialog-layout {
                max-inline-size: 60ch;
            }
        `,
    ];
}

export default UaiEraseUserAiDataModalElement;

declare global {
    interface HTMLElementTagNameMap {
        "uai-erase-user-ai-data-modal": UaiEraseUserAiDataModalElement;
    }
}
