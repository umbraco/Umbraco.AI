import { UmbSubmittableWorkspaceContextBase } from "@umbraco-cms/backoffice/workspace";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbBasicState, UmbObjectState } from "@umbraco-cms/backoffice/observable-api";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import { UAI_SETTINGS_ROOT_WORKSPACE_ALIAS } from "../../constants.js";
import { UAI_SETTINGS_ROOT_ENTITY_TYPE } from "../../entity.js";
import { settingsRepository } from "../../repository/settings.repository.js";
import type { UaiSettingsModel } from "../../types.js";
import { UaiCommandStore } from "../../../core/command/command.store.js";
import { UAI_DISCLOSURE_CONTEXT } from "../../../disclosure/disclosure.context.js";
import { UaiCommandBase, type UaiCommand } from "../../../core/command/command.base.js";

class UaiAdditionalValueCommand extends UaiCommandBase<UaiSettingsModel> {
    constructor(
        private readonly _key: string,
        private readonly _value: unknown,
    ) {
        super(`additional:${_key}`);
    }

    execute(model: UaiSettingsModel): void {
        model.additional = { ...model.additional, [this._key]: this._value };
    }
}

export type { UaiSettingsModel } from "../../types.js";

/**
 * Workspace context for editing AI Settings.
 * Handles state management and saving.
 */
export class UaiSettingsWorkspaceContext extends UmbSubmittableWorkspaceContextBase<UaiSettingsModel> {
    public readonly IS_SETTINGS_WORKSPACE_CONTEXT = true;

    #notificationContext?: typeof UMB_NOTIFICATION_CONTEXT.TYPE;
    #disclosureContext?: typeof UAI_DISCLOSURE_CONTEXT.TYPE;
    #commandStore = new UaiCommandStore();

    // Required by UmbSubmittableWorkspaceContextBase - settings is a singleton
    #unique = new UmbBasicState<string>("settings");
    readonly unique = this.#unique.asObservable();

    #model = new UmbObjectState<UaiSettingsModel>({
        defaultChatProfileId: null,
        defaultEmbeddingProfileId: null,
        defaultSpeechToTextProfileId: null,
        defaultImageGenerationProfileId: null,
        defaultDecisionProfileId: null,
        defaultExtractionProfileId: null,
        classifierChatProfileId: null,
        disclosureNoticeMode: "Always",
        personalContextEnabled: true,
        additional: {},
    });
    readonly model = this.#model.asObservable();

    #loading = new UmbObjectState<boolean>(true);
    readonly loading = this.#loading.asObservable();

    constructor(host: UmbControllerHost) {
        super(host, UAI_SETTINGS_ROOT_WORKSPACE_ALIAS);

        this.consumeContext(UMB_NOTIFICATION_CONTEXT, (context) => {
            this.#notificationContext = context;
        });

        this.consumeContext(UAI_DISCLOSURE_CONTEXT, (context) => {
            this.#disclosureContext = context;
        });

        this.#loadSettings();
    }

    async #loadSettings(): Promise<void> {
        this.#loading.setValue(true);

        try {
            const model = await settingsRepository.get();
            this.#model.setValue(model);
        } catch {
            this.#notificationContext?.peek("danger", {
                data: { message: "Failed to load settings" },
            });
        } finally {
            this.#loading.setValue(false);
        }
    }

    /**
     * Handles a command to update the model.
     * Commands are tracked for replay after model refresh.
     */
    handleCommand(command: UaiCommand): void {
        const currentValue = this.#model.getValue();
        if (currentValue) {
            const newValue = structuredClone(currentValue);
            command.execute(newValue);
            this.#model.setValue(newValue);
            this.#commandStore.add(command);
        }
    }

    /**
     * Gets the current value of an add-on setting.
     * @param key The setting key, as registered by the add-on.
     */
    getAdditionalValue<T = unknown>(key: string): T | undefined {
        return this.#model.getValue().additional?.[key] as T | undefined;
    }

    /**
     * Sets an add-on setting. It is saved with the rest of the settings when the admin clicks Save.
     * @param key The setting key, as registered by the add-on.
     * @param value The new value.
     */
    setAdditionalValue(key: string, value: unknown): void {
        this.handleCommand(new UaiAdditionalValueCommand(key, value));
    }

    getData(): UaiSettingsModel {
        return this.#model.getValue();
    }

    getUnique(): string {
        return "settings";
    }

    getEntityType(): string {
        return UAI_SETTINGS_ROOT_ENTITY_TYPE;
    }

    async submit(): Promise<void> {
        const model = this.#model.getValue();

        // Mute command store during submit to prevent commands from being added
        this.#commandStore.mute();

        try {
            const saved = await settingsRepository.save(model);
            this.#model.setValue(saved);
            this.#commandStore.reset();
            // Apply straight away so open chats and prompts don't need a reload.
            this.#disclosureContext?.setMode(saved.disclosureNoticeMode);
        } catch {
            this.#commandStore.unmute();
            this.#notificationContext?.peek("danger", {
                data: { message: "Failed to save settings" },
            });
            throw new Error("Failed to save settings");
        }
    }
}

export { UaiSettingsWorkspaceContext as api };
