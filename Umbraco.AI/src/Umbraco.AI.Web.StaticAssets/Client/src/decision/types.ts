/**
 * A yes/no question, answered with a probability.
 * @public
 */
export interface UaiBinaryDecisionQuestion {
    kind: "binary";
    instructions: string;
    trueDescription?: string;
    falseDescription?: string;
}

/**
 * One selectable candidate for a {@link UaiChoiceDecisionQuestion}.
 * @public
 */
export interface UaiDecisionCandidate {
    id: string;
    description?: string;
}

/**
 * A pick-one-of-N question, answered with the chosen candidate's id.
 * @public
 */
export interface UaiChoiceDecisionQuestion {
    kind: "choice";
    instructions: string;
    candidates: UaiDecisionCandidate[];
}

/**
 * One level of a {@link UaiScoreDecisionQuestion}'s scale.
 * @public
 */
export interface UaiDecisionScoreLevel {
    /** Optional. A level with no id is identified by its position (`"0"`, `"1"`, ...). */
    id?: string;
    description: string;
}

/**
 * A question scored against an ordered list of levels (lowest first).
 * @public
 */
export interface UaiScoreDecisionQuestion {
    kind: "score";
    instructions: string;
    levels: UaiDecisionScoreLevel[];
}

/**
 * A question to ask a Decision-capable AI profile. The `kind` discriminates the shape of
 * both the question and its matching result.
 * @public
 */
export type UaiDecisionQuestion = UaiBinaryDecisionQuestion | UaiChoiceDecisionQuestion | UaiScoreDecisionQuestion;

/**
 * Token usage for a decision request.
 * @public
 */
export interface UaiDecisionUsage {
    inputTokens?: number | null;
    outputTokens?: number | null;
    totalTokens?: number | null;
}

/**
 * Result of a {@link UaiBinaryDecisionQuestion}.
 * @public
 */
export interface UaiBinaryDecisionResult {
    kind: "binary";
    trueProbability: number;
    modelId?: string | null;
    usage?: UaiDecisionUsage | null;
}

/**
 * Result of a {@link UaiChoiceDecisionQuestion}.
 * @public
 */
export interface UaiChoiceDecisionResult {
    kind: "choice";
    selectedCandidateId: string;
    probabilities: Record<string, number>;
    confidence?: number | null;
    modelId?: string | null;
    usage?: UaiDecisionUsage | null;
}

/**
 * Result of a {@link UaiScoreDecisionQuestion}. `score` is a 0-based position in the question's
 * levels. `probabilities` is keyed by level id (the level's position as a string, when the
 * level has no id).
 * @public
 */
export interface UaiScoreDecisionResult {
    kind: "score";
    score: number;
    probabilities: Record<string, number>;
    confidence?: number | null;
    modelId?: string | null;
    usage?: UaiDecisionUsage | null;
}

/**
 * The model declined or couldn't answer the question (for example a refusal). Any question
 * kind can come back as this instead of its usual result.
 * @public
 */
export interface UaiUnansweredDecisionResult {
    kind: "unanswered";
    /** The kind of the question that went unanswered. */
    questionKind: UaiDecisionQuestion["kind"];
    reason: string;
    modelId?: string | null;
    usage?: UaiDecisionUsage | null;
}

/**
 * Result of a decision request. Which shape comes back is determined by the question's
 * `kind`, or is {@link UaiUnansweredDecisionResult} when the model didn't answer.
 * @public
 */
export type UaiDecisionResult =
    | UaiBinaryDecisionResult
    | UaiChoiceDecisionResult
    | UaiScoreDecisionResult
    | UaiUnansweredDecisionResult;

/**
 * Options for a decision request (public API).
 * @public
 */
export interface UaiDecisionOptions {
    /** The content being judged. Optional; omitted means the question stands alone. */
    state?: string;
    /** Profile ID (GUID) or alias. If omitted, uses the default Decision profile. */
    profileIdOrAlias?: string;
    /** AbortSignal for cancellation. */
    signal?: AbortSignal;
}

/**
 * Internal request model for repository/data source.
 * @internal
 */
export interface UaiDecisionRequest {
    question: UaiDecisionQuestion;
    state?: string;
    profileIdOrAlias?: string | null;
    signal?: AbortSignal;
}
