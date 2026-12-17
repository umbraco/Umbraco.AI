// DEC-12 — The decision/ask endpoint on the new shape (AC4)
import { beforeEach, describe, expect, it, vi } from "vitest";
import { UmbElementControllerHost } from "../../testing/element-controller-host.js";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";

// Stub at the outermost boundary: the regenerated OpenAPI SDK call. Unlike decision.controller.test.ts,
// the repository and server data source are the real ones, so this pins the whole frontend path from
// UaiDecisionController to the wire shape the regenerated client returns.
const sdkAsk = vi.fn();
vi.mock("../../api/sdk.gen.js", () => ({
    DecisionService: { ask: (...args: unknown[]) => sdkAsk(...args) },
}));
vi.mock("@umbraco-cms/backoffice/resources", () => ({
    tryExecute: async (_host: unknown, promise: Promise<unknown>) => promise,
}));

import { UaiDecisionController } from "./decision.controller.js";
import type { UaiBinaryDecisionResult, UaiUnansweredDecisionResult } from "../types.js";

function createHost(): UmbControllerHost {
    const element = document.createElement("div");
    document.body.appendChild(element);
    const host = new UmbElementControllerHost(element);
    host.hostConnected();
    return host;
}

describe("Feature: UaiDecisionController on the regenerated client", () => {
    describe("Scenario: a binary question is asked", () => {
        let result: { data?: UaiBinaryDecisionResult | UaiUnansweredDecisionResult; error?: unknown };

        beforeEach(async () => {
            sdkAsk.mockReset();
            sdkAsk.mockResolvedValue({
                data: { $type: "binary", trueProbability: 0.97, modelId: "jev-latest" },
            });
            const controller = new UaiDecisionController(createHost());
            result = await controller.ask({ kind: "binary", instructions: "Is this spam?" });
        });

        it("returns the binary response with trueProbability", () => {
            expect(result.data).toMatchObject({ kind: "binary", trueProbability: 0.97 });
        });
    });

    describe("Scenario: the model declines a binary question", () => {
        let result: { data?: UaiBinaryDecisionResult | UaiUnansweredDecisionResult; error?: unknown };

        beforeEach(async () => {
            sdkAsk.mockReset();
            sdkAsk.mockResolvedValue({
                data: { $type: "unanswered", kind: "binary", reason: "The model refused." },
            });
            const controller = new UaiDecisionController(createHost());
            result = await controller.ask({ kind: "binary", instructions: "Is this spam?" });
        });

        it("returns an unanswered result carrying the question kind and reason", () => {
            expect(result.data).toMatchObject({
                kind: "unanswered",
                questionKind: "binary",
                reason: "The model refused.",
            });
        });
    });
});
