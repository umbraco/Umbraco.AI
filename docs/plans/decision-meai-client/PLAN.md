# Plan: Decision on Microsoft's IDecisionClient

Branch: `v19/topic/decision-meai-client`, from `v19/dev`. T2 changes Core's public Decision
types, so TypeSafe, Web, Agent and Automate stop compiling until T7, T9, T11 and T12 land.
Tasks commit locally in order; the branch is first pushed after T12, so every pushed state
builds.

## Setup

- [x] **T1** - story: DEC-1 (AC1). Generate the v19 demo site in the worktree with
  `scripts/install-demo-site.sh` (no `demos/v19/` exists yet), start it, and check the seeded
  `anthropic-demo` connection plus a TypeSafe connection
  (`$Umbraco:AI:Secrets:TypeSafeApiKey`) and an OpenAI connection
  (`$Umbraco:AI:Secrets:OpenAIApiKey`) exist. Turn on `Umbraco:AI:Experimental:Decision`.
  Acceptance: the v19 demo site logs in, and a TypeSafe Decision profile answers a yes/no
  question through the current `decision/ask` endpoint (baseline before any change).
  depends-on: none

## Core

- [x] **T2** - story: DEC-1 (AC1-AC7), DEC-2 (AC1-AC7), DEC-3 (AC1, AC3-AC8), DEC-8 (AC1,
  AC2). Swap Core onto M.E.AI's decision types, per ARCHITECTURE "Decisions" and "What
  changes → Core":
  - Delete `IAIDecisionClient`, `AIDecisionRequest`, `AIDecisionResponse(<T>)`,
    `AIDecisionOptions`, `AIDecisionQuestion(<T>)`, `AIBinary/Choice/ScoreDecisionQuestion`,
    `AIDecisionOption`, `AIDecisionScoreLevel`, `AIDecisionAnswer`,
    `AIBinary/Choice/ScoreDecisionAnswer`.
  - `IAIDecisionService`: builder-only `GetDecisionAsync(configure, DecisionRequest, ct)` and
    `CreateDecisionClientAsync(configure, ct)`, mirroring `IAIChatService`; notifications and
    scopes as today. `AIDecisionBuilder.WithDecisionOptions(DecisionOptions)`.
  - `IAIDecisionClientFactory`, `IAIDecisionMiddleware.Apply`, `IAIDecisionCapability` and the
    `AIDecisionCapabilityBase` family return/take `IDecisionClient`;
    `ApplyCapabilitySettings(..., DecisionOptions)`.
  - Every wrapper (`Validating`, `ScopedProfile`, `ScopedInline`, `AIErrorClassifying`,
    `AITracking`, OpenTelemetry, `DeclaredSettings`, `CapabilitySettings`) derives from
    `DelegatingDecisionClient`.
  - `DecisionQuestionValidator` keeps its limits on M.E.AI types (SPEC R2);
    `DecisionAnswerChecker` checks ordered answers by `QuestionId` and `Kind`, candidate ids,
    level ids and 0-based `Score` (SPEC R3, R4).
  - Add `AIDecisionAnswerProperties.Confidence` (`"confidence"`).
  - Move `DecisionGuardrailEvaluator` and `DecisionJudgeGrader` to `BinaryDecisionQuestion`
    (behaviour unchanged here).
  - Update `Umbraco.AI.Tests.Common` fakes (`FakeDecisionClient`, `FakeDecisionCapability`)
    and every Core test to the new types. `Contents` is assigned, never added to.
  Acceptance: `dotnet build Umbraco.AI/Umbraco.AI.slnx` and `dotnet test` pass; DEC-1, DEC-2,
  DEC-3 and DEC-8 specs listed above go green.
  depends-on: T1

- [ ] **T3** - story: DEC-3 (AC2), DEC-5 (AC1-AC3). Let `UnansweredDecisionAnswer` with a
  matching `QuestionId` and `Kind` pass `DecisionAnswerChecker` (SPEC R5). Tracking records
  usage as today and writes unanswered answers with their reason in response data.
  Acceptance: DEC-3 AC2 and DEC-5 AC1-AC3 specs green; Core tests pass.
  depends-on: T2

- [ ] **T4** - story: DEC-4 (AC1-AC3), DEC-5 (AC4, AC5). `AIErrorClassifyingDecisionClient`
  maps `NotSupportedException` to `AIProviderException(InvalidRequest)` with the inner
  message (SPEC R6); other errors keep the provider's classification. Tracking prompt data
  lists each `Contents` item's media type, name and byte size, never data (SPEC R7). The
  OpenTelemetry middleware adds `gen_ai.decision.content_count`.
  Acceptance: DEC-4 and DEC-5 AC4-AC5 specs green; Core tests pass.
  depends-on: T3 (both edit `AITrackingDecisionClient`)

- [ ] **T5** - story: DEC-9 (AC3, AC4, AC7, AC8). `DecisionGuardrailEvaluator` treats
  unanswered as an evaluator error, using the rule's existing error path (SPEC R11).
  `DecisionJudgeGrader` returns an error result with `IsError` (SPEC R12). Probabilities
  behave as today.
  Acceptance: listed DEC-9 specs green; Core tests pass.
  depends-on: T3

## Providers

- [ ] **T6** - story: DEC-6 (AC1-AC7). `TypeSafeDecisionClient` implements `IDecisionClient`:
  JSON-string state sent as its text, other JSON as raw text; Jev `confidence` into
  `AdditionalProperties["confidence"]`; score levels mapped by position to level ids;
  answers returned in question order; `Contents` → `NotSupportedException` before any HTTP
  call; `DecisionClientMetadata` via `GetService`. `TypeSafeDecisionCapability` returns it;
  `TypeSafeProvider`'s connection probe uses `BinaryDecisionQuestion`.
  Acceptance: `dotnet build`/`dotnet test` for `Umbraco.AI.TypeSafe.slnx` pass; DEC-6 specs
  green.
  depends-on: T2. parallel-group: B

- [ ] **T7** - story: DEC-7 (AC1-AC4). Add `OpenAIDecisionCapability` in `Umbraco.AI.OpenAI`:
  models matching `^gpt-6-luna` from `GetAvailableModelIdsAsync`, default `gpt-6-luna`,
  client `OpenAIProvider.CreateOpenAIClient(settings).GetDecisionsClient()
  .AsIDecisionClient(modelId)`. Register with `WithCapability<OpenAIDecisionCapability>()`
  in `OpenAIProvider`, under a `UMBRACOAI_DECISION`/`MEAI001`/`OPENAI001` pragma, like image
  generation.
  Acceptance: `dotnet build`/`dotnet test` for `Umbraco.AI.OpenAI.slnx` pass; DEC-7 AC1 spec
  green (model filter). Live criteria are proven in T14.
  depends-on: T2. parallel-group: B

## Management API

- [ ] **T8** - story: DEC-12 (AC1-AC3, AC5, AC6). Rework `AskDecisionController` and its
  models to the SPEC endpoint shape: `trueDescription`/`falseDescription`, `candidates`
  (`id`, `description`), `levels` with optional ids (positional default), `selectedCandidateId`,
  string-keyed score probabilities, `confidence` from `AdditionalProperties`, and the
  `unanswered` response type. State sent as a JSON string.
  Acceptance: `dotnet test Umbraco.AI/Umbraco.AI.slnx` passes; listed DEC-12 specs green.
  depends-on: T3. parallel-group: B

## Agent

- [ ] **T9** - story: DEC-9 (AC1, AC2, AC5, AC6). Move `DecisionAgentSelector` and
  `DecisionMemorySaveCheck` to `ChoiceDecisionQuestion` via `GetDecisionAsync`; unanswered
  returns null so the next selector or check decides (SPEC R13).
  Acceptance: `dotnet build`/`dotnet test` for `Umbraco.AI.Agent.slnx` pass; listed DEC-9
  specs green.
  depends-on: T3. parallel-group: B

## Automate

- [ ] **T10** - story: DEC-10 (AC1-AC6). Move the four Decision actions to M.E.AI types
  with settings unchanged (SPEC R17): positional level ids, `Score ?? GetExpectedScore`,
  `Confidence` from `AdditionalProperties` (SPEC R18), state as a JSON string. Single-question
  actions fail a step on unanswered with a validation error (SPEC R9); Ask questions outputs
  `answered: false` with empty values and its output schema gains `answered` (SPEC R10).
  Acceptance: `dotnet build`/`dotnet test` for `Umbraco.AI.Automate.slnx` pass; DEC-10 specs
  green. After this task the whole local slnx builds: push the branch.
  depends-on: T3. parallel-group: B

- [ ] **T11** - story: DEC-11 (AC4-AC6). Extract `RunAgentAction.ResolveAttachmentsAsync`
  into internal `Media/AIMediaAttachmentResolver` (parse, authorize, resolve, 10 files /
  20 MB, optional images-only filter that rejects non-`image/*` media). `RunAgentAction`
  uses it with behaviour unchanged.
  Acceptance: existing `RunAgentAction` tests pass unchanged; resolver specs for DEC-11
  AC4-AC6 green.
  depends-on: T10

- [ ] **T12** - story: DEC-11 (AC1-AC3, AC7). Add the optional **Images** field (same
  `[Field]` shape as Run AI Agent's **Attachments**, bindings on) to the four Decision
  settings classes; actions resolve it images-only and assign it to `DecisionRequest.Contents`
  (SPEC R14-R16). Provider image errors surface as the step's failure message.
  Acceptance: DEC-11 AC1-AC3, AC7 specs green; Automate tests pass.
  depends-on: T4, T11

## Backoffice

- [ ] **T13** - story: DEC-12 (AC4). Regenerate the core OpenAPI client against the v19 demo
  site (`npm run generate-client`), then update `src/decision/types.ts`, the server data
  source and `UaiDecisionController` to the new shape, including `unanswered`.
  Acceptance: `npm run build:core` and `npm run test:core` pass; DEC-12 AC4 spec green.
  depends-on: T8, T1

## Wire

- [ ] **T14** - **wire: OpenAI and TypeSafe Decision capabilities into the v19 demo site.**
  story: DEC-6 (AC1, AC6), DEC-7 (AC1-AC4). On the running site: create an OpenAI Decision
  profile (model list shows `gpt-6-luna`), test the TypeSafe connection, and ask each
  profile a binary, choice, score and mixed batch through `POST decision/ask` and the
  service; ask OpenAI the red-image question; trigger a refusal.
  Acceptance: real requests through the running site return the expected answers; audit log
  entries show usage, the unanswered refusal and the image summary.
  depends-on: T6, T7, T8, T4, T13

- [ ] **T15** - **wire: Decision callers into the v19 demo site.** story: DEC-9 (AC1-AC4),
  DEC-10 (AC1-AC4), DEC-11 (AC1, AC2, AC7). On the running site: run an automation with
  each Decision action (one with two images on OpenAI, one bound to a trigger's media, one
  image on TypeSafe), a Copilot auto-mode turn that routes through the Decision selector, a
  memory save, a Decision guardrail rule and an AI test with the judge grader.
  Acceptance: each runs end to end with the expected outputs; the TypeSafe image step fails
  with the "doesn't accept images" message.
  depends-on: T5, T9, T10, T12, T14

## Docs

- [ ] **T16** - story: DEC-1 (AC1-AC4). Update the v19 Decision pages in UmbracoDocs
  (`19/ai-in-umbraco/`) for M.E.AI types, `GetDecisionAsync`/`CreateDecisionClientAsync`,
  unanswered answers, images and the OpenAI provider, via `umbraco-docs-pr` as a separate
  PR.
  Acceptance: docs PR opened with local Vale and link checks passing.
  depends-on: T15
