// DR-5 — Ask decisions from TypeScript (AC1-AC3, AC7)
import { beforeEach, describe, expect, it, vi } from "vitest";
import { UmbControllerHostElementMixin } from "@umbraco-cms/backoffice/controller-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";

// Stub at the real boundary: the generated OpenAPI SDK call.
// ASSUMPTION: T13's regenerated client exposes `DecisionService.ask`; rename here if the generator
// names it differently.
const sdkAsk = vi.fn();
vi.mock("../../api/sdk.gen.js", () => ({
    DecisionService: { ask: (...args: unknown[]) => sdkAsk(...args) },
}));
vi.mock("@umbraco-cms/backoffice/resources", () => ({
    tryExecute: async (_host: unknown, promise: Promise<unknown>) => promise,
}));

import { UaiDecisionServerDataSource } from "./decision.server.data-source.js";

const TEST_HOST_TAG = "uai-decision-data-source-test-host";
if (!customElements.get(TEST_HOST_TAG)) {
    customElements.define(TEST_HOST_TAG, class extends UmbControllerHostElementMixin(HTMLElement) {});
}

function createHost(): UmbControllerHost {
    const element = document.createElement(TEST_HOST_TAG);
    document.body.appendChild(element);
    return element as unknown as UmbControllerHost;
}

describe("Feature: decision server data source", () => {
    describe("Scenario: a choice question is sent with a profile alias", () => {
        beforeEach(async () => {
            sdkAsk.mockReset();
            sdkAsk.mockResolvedValue({
                data: { $type: "choice", selectedCandidateId: "a", confidence: 0.6, probabilities: {} },
            });
            const dataSource = new UaiDecisionServerDataSource(createHost());
            await dataSource.ask({
                question: { kind: "choice", instructions: "Pick one", candidates: [{ id: "a" }, { id: "b" }] },
                profileIdOrAlias: "spam-check",
            });
        });

        it("sends the question kind as the API's $type", () => {
            expect(sdkAsk.mock.calls[0][0].body.question.$type).toBe("choice");
        });

        it("forwards the profile id or alias", () => {
            expect(sdkAsk.mock.calls[0][0].body.profileIdOrAlias).toBe("spam-check");
        });
    });

    describe("Scenario: a response comes back from the API", () => {
        let result: Awaited<ReturnType<UaiDecisionServerDataSource["ask"]>>;

        beforeEach(async () => {
            sdkAsk.mockReset();
            sdkAsk.mockResolvedValue({ data: { $type: "binary", trueProbability: 0.2 } });
            const dataSource = new UaiDecisionServerDataSource(createHost());
            result = await dataSource.ask({ question: { kind: "binary", instructions: "Is this spam?" } });
        });

        it("maps the API's $type back to kind", () => {
            expect(result.data?.kind).toBe("binary");
        });
    });

    describe("Scenario: the server returns a response with an unrecognized $type", () => {
        let result: Awaited<ReturnType<UaiDecisionServerDataSource["ask"]>>;

        beforeEach(async () => {
            sdkAsk.mockReset();
            sdkAsk.mockResolvedValue({ data: { $type: "ranking", confidence: 0.5 } });
            const dataSource = new UaiDecisionServerDataSource(createHost());
            result = await dataSource.ask({ question: { kind: "binary", instructions: "Is this spam?" } });
        });

        it("returns an explicit error instead of silently dropping the data", () => {
            expect(result).toEqual({ error: expect.any(Error) });
        });
    });

    describe("Scenario: a binary response comes back with no confidence field on the wire", () => {
        let result: Awaited<ReturnType<UaiDecisionServerDataSource["ask"]>>;

        beforeEach(async () => {
            sdkAsk.mockReset();
            sdkAsk.mockResolvedValue({ data: { $type: "binary", trueProbability: 0.97 } });
            const dataSource = new UaiDecisionServerDataSource(createHost());
            result = await dataSource.ask({ question: { kind: "binary", instructions: "Is this spam?" } });
        });

        it("maps the wire's trueProbability onto the result", () => {
            expect(result.data).toMatchObject({ trueProbability: 0.97 });
        });

        it("has no answer field", () => {
            expect(result.data).not.toHaveProperty("answer");
        });
    });

    describe("Scenario: a choice response comes back with no confidence field on the wire", () => {
        let result: Awaited<ReturnType<UaiDecisionServerDataSource["ask"]>>;

        beforeEach(async () => {
            sdkAsk.mockReset();
            sdkAsk.mockResolvedValue({ data: { $type: "choice", selectedCandidateId: "a", probabilities: { a: 1 } } });
            const dataSource = new UaiDecisionServerDataSource(createHost());
            result = await dataSource.ask({
                question: { kind: "choice", instructions: "Pick one", candidates: [{ id: "a" }] },
            });
        });

        it("omits confidence entirely rather than sending it as undefined", () => {
            expect(result.data).not.toHaveProperty("confidence");
        });
    });

    describe("Scenario: a choice response comes back with a confidence field on the wire", () => {
        let result: Awaited<ReturnType<UaiDecisionServerDataSource["ask"]>>;

        beforeEach(async () => {
            sdkAsk.mockReset();
            sdkAsk.mockResolvedValue({
                data: { $type: "choice", selectedCandidateId: "a", confidence: 0.6, probabilities: { a: 1 } },
            });
            const dataSource = new UaiDecisionServerDataSource(createHost());
            result = await dataSource.ask({
                question: { kind: "choice", instructions: "Pick one", candidates: [{ id: "a" }] },
            });
        });

        it("maps the wire's confidence onto the result", () => {
            expect(result.data).toMatchObject({ confidence: 0.6 });
        });
    });

    describe("Scenario: a score response comes back with no confidence field on the wire", () => {
        let result: Awaited<ReturnType<UaiDecisionServerDataSource["ask"]>>;

        beforeEach(async () => {
            sdkAsk.mockReset();
            sdkAsk.mockResolvedValue({
                data: { $type: "score", score: 1.8, probabilities: { "0": 0.05, "1": 0.15, "2": 0.8 } },
            });
            const dataSource = new UaiDecisionServerDataSource(createHost());
            result = await dataSource.ask({
                question: {
                    kind: "score",
                    instructions: "How good?",
                    levels: [{ description: "poor" }, { description: "ok" }, { description: "good" }],
                },
            });
        });

        it("maps the wire's score onto the result", () => {
            expect(result.data).toMatchObject({ score: 1.8 });
        });

        it("keys probabilities by level id", () => {
            expect((result.data as { probabilities?: Record<string, number> } | undefined)?.probabilities?.["2"]).toBe(
                0.8,
            );
        });

        it("has no level field", () => {
            expect(result.data).not.toHaveProperty("level");
        });

        it("omits confidence entirely rather than sending it as undefined", () => {
            expect(result.data).not.toHaveProperty("confidence");
        });
    });

    describe("Scenario: a score response comes back with a confidence field on the wire", () => {
        let result: Awaited<ReturnType<UaiDecisionServerDataSource["ask"]>>;

        beforeEach(async () => {
            sdkAsk.mockReset();
            sdkAsk.mockResolvedValue({
                data: {
                    $type: "score",
                    score: 1.8,
                    confidence: 0.8,
                    probabilities: { "0": 0.05, "1": 0.15, "2": 0.8 },
                },
            });
            const dataSource = new UaiDecisionServerDataSource(createHost());
            result = await dataSource.ask({
                question: {
                    kind: "score",
                    instructions: "How good?",
                    levels: [{ description: "poor" }, { description: "ok" }, { description: "good" }],
                },
            });
        });

        it("maps the wire's confidence onto the result", () => {
            expect(result.data).toMatchObject({ confidence: 0.8 });
        });
    });

    describe("Scenario: a score response's probabilities are keyed by caller-supplied level ids", () => {
        let result: Awaited<ReturnType<UaiDecisionServerDataSource["ask"]>>;

        beforeEach(async () => {
            sdkAsk.mockReset();
            sdkAsk.mockResolvedValue({
                data: { $type: "score", score: 1, probabilities: { poor: 0.1, good: 0.9 } },
            });
            const dataSource = new UaiDecisionServerDataSource(createHost());
            result = await dataSource.ask({
                question: {
                    kind: "score",
                    instructions: "How good?",
                    levels: [
                        { id: "poor", description: "poor" },
                        { id: "good", description: "good" },
                    ],
                },
            });
        });

        it("sends the level ids", () => {
            expect(sdkAsk.mock.calls[0][0].body.question.levels[0].id).toBe("poor");
        });

        it("keeps the ids as the probability keys", () => {
            expect(result.data).toMatchObject({ probabilities: { poor: 0.1, good: 0.9 } });
        });
    });

    describe("Scenario: the model does not answer the question", () => {
        let result: Awaited<ReturnType<UaiDecisionServerDataSource["ask"]>>;

        beforeEach(async () => {
            sdkAsk.mockReset();
            sdkAsk.mockResolvedValue({
                data: { $type: "unanswered", kind: "choice", reason: "The model refused.", modelId: "m" },
            });
            const dataSource = new UaiDecisionServerDataSource(createHost());
            result = await dataSource.ask({
                question: { kind: "choice", instructions: "Pick one", candidates: [{ id: "a" }, { id: "b" }] },
            });
        });

        it("returns an unanswered result with the question kind and reason", () => {
            expect(result.data).toMatchObject({
                kind: "unanswered",
                questionKind: "choice",
                reason: "The model refused.",
                modelId: "m",
            });
        });
    });

    describe("Scenario: a binary question is sent with true and false descriptions", () => {
        beforeEach(async () => {
            sdkAsk.mockReset();
            sdkAsk.mockResolvedValue({ data: { $type: "binary", trueProbability: 0.5 } });
            const dataSource = new UaiDecisionServerDataSource(createHost());
            await dataSource.ask({
                question: { kind: "binary", instructions: "Spam?", trueDescription: "t", falseDescription: "f" },
            });
        });

        it("sends them under the wire's names", () => {
            expect(sdkAsk.mock.calls[0][0].body.question).toMatchObject({
                trueDescription: "t",
                falseDescription: "f",
            });
        });
    });

    describe("Scenario: an unanswered response names a question kind the client does not know", () => {
        let result: Awaited<ReturnType<UaiDecisionServerDataSource["ask"]>>;

        beforeEach(async () => {
            sdkAsk.mockReset();
            sdkAsk.mockResolvedValue({ data: { $type: "unanswered", kind: "ranking", reason: "Refusal" } });
            const dataSource = new UaiDecisionServerDataSource(createHost());
            result = await dataSource.ask({ question: { kind: "binary", instructions: "Is this spam?" } });
        });

        it("returns an error naming the unknown kind", () => {
            expect((result.error as Error).message).toBe("Unknown decision question kind: ranking");
        });

        it("returns no data", () => {
            expect(result.data).toBeUndefined();
        });
    });
});
