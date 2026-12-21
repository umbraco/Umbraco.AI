import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { tryExecute } from "@umbraco-cms/backoffice/resources";
import { DecisionService } from "../../api/sdk.gen.js";
// On v17, the generated `DecisionQuestionModel`/`DecisionResponseModel` aliases are plain base
// types with no `$type` discriminator, so they can't be narrowed by kind. This uses the concrete
// Binary/Choice/Score/Unanswered member types (and `AskResponse`) directly instead.
import type {
    AskResponse,
    BinaryDecisionQuestionModel,
    ChoiceDecisionQuestionModel,
    ScoreDecisionQuestionModel,
} from "../../api/types.gen.js";
import type { UaiDecisionQuestion, UaiDecisionRequest, UaiDecisionResult } from "../types.js";

function toQuestionModel(
    question: UaiDecisionQuestion,
): BinaryDecisionQuestionModel | ChoiceDecisionQuestionModel | ScoreDecisionQuestionModel {
    switch (question.kind) {
        case "binary":
            return {
                $type: "binary",
                instructions: question.instructions,
                trueDescription: question.trueDescription ?? undefined,
                falseDescription: question.falseDescription ?? undefined,
            };
        case "choice":
            return {
                $type: "choice",
                instructions: question.instructions,
                candidates: question.candidates,
            };
        case "score":
            return {
                $type: "score",
                instructions: question.instructions,
                levels: question.levels,
            };
    }
}

/** Omits `confidence` entirely when the wire didn't send one, rather than setting it to `undefined`. */
function toOptionalConfidence(confidence: number | null | undefined): { confidence: number } | Record<string, never> {
    return confidence == null ? {} : { confidence };
}

function toQuestionKind(kind: string): UaiDecisionQuestion["kind"] | undefined {
    return kind === "binary" || kind === "choice" || kind === "score" ? kind : undefined;
}

function toResult(response: AskResponse): { data?: UaiDecisionResult; error?: unknown } {
    switch (response.$type) {
        case "binary":
            return {
                data: {
                    kind: "binary",
                    trueProbability: response.trueProbability,
                    modelId: response.modelId ?? undefined,
                    usage: response.usage ?? undefined,
                },
            };
        case "choice":
            return {
                data: {
                    kind: "choice",
                    selectedCandidateId: response.selectedCandidateId,
                    probabilities: response.probabilities,
                    ...toOptionalConfidence(response.confidence),
                    modelId: response.modelId ?? undefined,
                    usage: response.usage ?? undefined,
                },
            };
        case "score":
            return {
                data: {
                    kind: "score",
                    score: response.score,
                    probabilities: response.probabilities,
                    ...toOptionalConfidence(response.confidence),
                    modelId: response.modelId ?? undefined,
                    usage: response.usage ?? undefined,
                },
            };
        case "unanswered": {
            const questionKind = toQuestionKind(response.kind);
            if (!questionKind) {
                return { error: new Error(`Unknown decision question kind: ${response.kind}`) };
            }
            return {
                data: {
                    kind: "unanswered",
                    questionKind,
                    reason: response.reason,
                    modelId: response.modelId ?? undefined,
                    usage: response.usage ?? undefined,
                },
            };
        }
        default: {
            // Exhaustiveness check: adding a new response $type to the union without a
            // matching case above fails the build here rather than silently dropping data.
            const exhaustiveCheck: never = response;
            const unrecognized = exhaustiveCheck as { $type?: unknown };
            return { error: new Error(`Unknown decision response $type: ${String(unrecognized.$type)}`) };
        }
    }
}

/**
 * Server data source for decision operations.
 */
export class UaiDecisionServerDataSource {
    #host: UmbControllerHost;

    constructor(host: UmbControllerHost) {
        this.#host = host;
    }

    /**
     * Asks a Decision-capable AI profile a typed question.
     */
    async ask(request: UaiDecisionRequest): Promise<{ data?: UaiDecisionResult; error?: unknown }> {
        const { data, error } = await tryExecute(
            this.#host,
            DecisionService.ask({
                body: {
                    profileIdOrAlias: request.profileIdOrAlias ?? undefined,
                    state: request.state ?? undefined,
                    question: toQuestionModel(request.question),
                },
                signal: request.signal,
            }),
        );

        if (error || !data) {
            return { error };
        }

        return toResult(data);
    }
}
