# Specs: Decision on Microsoft's IDecisionClient

Pending, executable BDD specs for [STORIES.md](../STORIES.md). **17 files, 137 tests**, every one
marked pending (`[Fact(Skip = "Pending")]` in xUnit, `it.skip("pending: ...")` in Vitest), one
assertion each.

Each file here mirrors its target path in the repo on `v19/dev`. They are new files only: none
replaces or edits an existing test file. The builder for the named task copies the file into place,
removes `Skip = "Pending"` (or `.skip`) from the specs that task turns green, and fixes anything an
`ASSUMPTION` comment at the top of the file got wrong.

## Files

| Spec file (under `specs/`) | Stories and criteria | Tests | Turned green by |
|---|---|---|---|
| `Umbraco.AI/tests/Umbraco.AI.Tests.Unit/Decision/AskDecisionsWithMeaiTypesTests.cs` | DEC-1 AC1-AC7 | 12 | T2 |
| `Umbraco.AI/tests/Umbraco.AI.Tests.Unit/Decision/BadDecisionQuestionsTests.cs` | DEC-2 AC1-AC7 | 18 | T2 |
| `Umbraco.AI/tests/Umbraco.AI.Tests.Unit/Decision/ProviderAnswerOrderAndKindChecksTests.cs` | DEC-3 AC1-AC8 | 16 | T2 (AC1, AC3-AC8), T3 (AC2) |
| `Umbraco.AI/tests/Umbraco.AI.Tests.Unit/Decision/JudgeImagesAlongsideTextTests.cs` | DEC-4 AC1-AC3 | 5 | T4 (AC1 and AC3 may already pass after T2) |
| `Umbraco.AI/tests/Umbraco.AI.Tests.Unit/Middleware/DecisionTrackingAndTracingTests.cs` | DEC-5 AC1-AC5 | 11 | T3 (AC1-AC3), T4 (AC4, AC5) |
| `Umbraco.AI/tests/Umbraco.AI.Tests.Unit/Decision/PlugInAnyDecisionClientTests.cs` | DEC-8 AC1-AC2 | 2 | T2 |
| `Umbraco.AI/tests/Umbraco.AI.Tests.Unit/Guardrails/Evaluators/DecisionGuardrailOnMeaiTypesTests.cs` | DEC-9 AC3, AC7 | 5 | T2 (AC3), T5 (AC7) |
| `Umbraco.AI/tests/Umbraco.AI.Tests.Unit/Tests/Graders/DecisionJudgeGraderOnMeaiTypesTests.cs` | DEC-9 AC4, AC8 | 4 | T2 (AC4), T5 (AC8) |
| `Umbraco.AI/tests/Umbraco.AI.Tests.Unit/Api/Management/Decision/AskDecisionMeaiShapeTests.cs` | DEC-12 AC1-AC3, AC5, AC6 | 9 | T8 |
| `Umbraco.AI/src/Umbraco.AI.Web.StaticAssets/Client/src/decision/controllers/decision.controller.meai-shape.test.ts` | DEC-12 AC4 | 1 | T13 |
| `Umbraco.AI.Agent/tests/Umbraco.AI.Agent.Tests.Unit/Agents/Selection/DecisionAgentSelectorOnMeaiTypesTests.cs` | DEC-9 AC1, AC5 | 2 | T9 |
| `Umbraco.AI.Agent/tests/Umbraco.AI.Agent.Tests.Unit/Memory/DecisionMemorySaveCheckOnMeaiTypesTests.cs` | DEC-9 AC2, AC6 | 2 | T9 |
| `Umbraco.AI.TypeSafe/tests/Umbraco.AI.TypeSafe.Tests.Unit/TypeSafeDecisionClientOnMeaiTypesTests.cs` | DEC-6 AC1-AC7 | 16 | T6 |
| `Umbraco.AI.OpenAI/tests/Umbraco.AI.OpenAI.Tests.Unit/OpenAIDecisionCapabilityTests.cs` | DEC-7 AC1 | 2 | T7 |
| `Umbraco.AI.Automate/tests/Umbraco.AI.Automate.Tests.Unit/Actions/SavedDecisionStepsTests.cs` | DEC-10 AC1-AC6 | 18 | T10 |
| `Umbraco.AI.Automate/tests/Umbraco.AI.Automate.Tests.Unit/Media/AIMediaAttachmentResolverTests.cs` | DEC-11 AC4-AC6 | 6 | T11 |
| `Umbraco.AI.Automate/tests/Umbraco.AI.Automate.Tests.Unit/Actions/DecisionActionImagesTests.cs` | DEC-11 AC1-AC3, AC7 | 8 | T12 |

Tests per story: DEC-1 12, DEC-2 18, DEC-3 16, DEC-4 5, DEC-5 11, DEC-6 16, DEC-7 2, DEC-8 2,
DEC-9 13, DEC-10 18, DEC-11 14, DEC-12 10.

Real entry point per story: the service from the real factory pipeline (DEC-1, -2, -4, -8), the
factory client with a real tracker (DEC-3, -5), the real evaluator, grader, selector and memory check
(DEC-9), the real TypeSafe provider and capability over a scripted HTTP handler (DEC-6), the real
OpenAI provider (DEC-7), the real Automate actions (DEC-10, -11), the real controller action and the
real `UaiDecisionController` → repository → data source chain (DEC-12).

## Fake and harness changes assumed

T2 rewrites these onto M.E.AI types. The specs rely on these exact members:

- **`FakeDecisionClient`** (`Umbraco.AI.Tests.Common/Fakes`): implements `IDecisionClient`; constructor
  takes `Func<DecisionRequest, DecisionResponse>?`; `ReceivedRequests` is
  `List<(DecisionRequest Request, DecisionOptions? Options)>`, added **before** the response func runs
  (so a func that throws still records the call).
- **`DecisionPipelineHarness`** (`Umbraco.AI.Tests.Unit/Decision`): takes an `IDecisionClient`. New
  optional parameters `string profileAlias = ProfileAlias` (DEC-1 AC2 needs `strict-judge`) and
  `bool decisionEnabled = true` (DEC-1 AC6). New property `CreatedForModelId`: the model id the harness's
  capability was asked to create a client for (DEC-1 AC1).
- **`DecisionTrackingAndChecksHarness`** (`Umbraco.AI.Tests.Unit/Decision`): `CreateAsync` takes an
  `IDecisionClient`; `Client` is an `IDecisionClient`. New property `UsageRecordFactoryMock` exposing the
  `Mock<IAIUsageRecordFactory>` it already builds (DEC-5 AC1 reads the `AIUsageRecordResult`).
- **`TypeSafeTestHost.CreateClientAsync`** (TypeSafe tests `Fakes`): returns `IDecisionClient`.
- `FakeDecisionCapability` is not used by these specs.

Production shapes the specs assume (each file's header says which; the builder adjusts the spec if
the real shape differs):

- `IAIDecisionService.GetDecisionAsync(Action<AIDecisionBuilder>, DecisionRequest, CancellationToken)`
  and `CreateDecisionClientAsync(Action<AIDecisionBuilder>, CancellationToken)`. Every caller mock in
  DEC-9, DEC-10, DEC-11 and DEC-12 sets up `GetDecisionAsync`.
- Audit data (DEC-5): prompt data keeps `Questions[].Id` and gains `Contents[]` with `MediaType`, `Name`
  and `Size` (bytes); response data keeps `Answers` keyed by question id, with `Kind` `"unanswered"` and
  `Reason` for an unanswered answer.
- Automate (DEC-11): settings gain `string? Images` with a bindable `[Field]`; each Decision action
  gains a public constructor that also takes `IMediaService`, `IAIUmbracoMediaResolver` and
  `IAutomationActionAuthorizer`, like `RunAgentAction`; internal
  `Umbraco.AI.Automate.Media.AIMediaAttachmentResolver` has
  `ResolveAsync(string? references, bool imagesOnly, CancellationToken)` returning
  `(IReadOnlyList<AIContent> Attachments, ActionResult? Failure)`.
- DEC-7 seeds `OpenAIProvider`'s model list through its `IMemoryCache`, using the key format in
  `OpenAIProvider.GetCacheKey`. If T7 changes that key, update the spec.

## Verified by the T14/T15 smoke, not faked

These depend on what a real model answers, so no fake can prove them:

- DEC-6 AC1, second half: TypeSafe answers pass Core's answer checks against real Jev (the spec pins
  kinds, ids and order over a scripted Jev response; the checker is internal to Core). T14.
- DEC-7 AC2: OpenAI answers all three kinds and a mixed batch. T14.
- DEC-7 AC3: OpenAI's `TrueProbability` for "Is the image mostly red?" on a solid-red PNG is at least
  0.5. T14.
- DEC-7 AC4: an OpenAI refusal comes back as `UnansweredDecisionAnswer` (M.E.AI's
  `OpenAIDecisionClient` does the mapping). T14.
- DEC-9 AC1-AC4 end to end on the demo site (Copilot auto mode, a memory save, a guardrail rule, an AI
  test). The unit specs cover the logic; T15 covers the wiring.
- DEC-10 AC1 with real saved automations in the database. The unit spec covers the saved JSON shape.
- DEC-11 AC1 on an OpenAI profile, AC2 with a real trigger binding, AC7 on a real TypeSafe profile.
  The unit specs cover the action with the provider mocked. T15.

## Ambiguities

- **DEC-10 AC5 "naming the question".** A single-question step has no alias. The spec takes its
  **Instructions** text as the question's name.
- **DEC-10 AC6 "empty values".** The spec takes JSON `null` for the unanswered question's `choice` and
  `confidence`, not an empty string or 0.
- **DEC-11 unreadable media** (resolved 16-12-2026): an Authentication error for every caller,
  as Run AI Agent reports it today. STORIES.md now splits it into AC4 (missing, Validation) and
  AC5 (unreadable, Authentication).
- **DEC-8 AC2 "a profile on it is asked a question".** Proven through the capability's
  `CreateClientAsync(settings, capabilitySettings, ...)`, which is what the factory calls for a profile
  with capability settings. The harness's model resolver mock returns no capability settings, so a
  profile-level spec would need another harness change.
- **DEC-9 AC2 "Always reply in French".** The rules check also holds that text, so the spec runs the
  Decision check on its own to prove the Decision answer is what holds it.
- **Message wording.** Where a criterion says an error "says" something, the spec checks a short,
  wording-tolerant fragment: `"turned off"`, `"support decision"`, `"255"`, `"10"`, `"description"`,
  `"range"`, `"an image"`, `"accept images"`, `"candidate"`, `"20 MB"`. DEC-3 AC8 (`"range"`) and DEC-11
  AC3 (`"an image"`) need new or changed messages.

## Conventions chosen

- xUnit + Shouldly + Moq, matching every existing test project. Nested `Given...` classes per scenario,
  `#region Happy path` / `#region Sad path`, as `ProviderAnswerChecksTests` and
  `AskDecisionReworkedShapeTests` do.
- Class names end in `Tests` like the rest of the repo, not `Specs`.
- "Throws X" and "the message says Y" are separate specs. Message specs read the exception with
  `Record.ExceptionAsync`, so each test has one assertion.
- The DEC-12 backend specs build requests from SPEC.md's JSON and read the response as JSON, so they
  pin the wire shape rather than C# model names.
- The frontend spec stubs only the generated SDK call, so the real controller, repository and data
  source all run. It is named `decision.controller.meai-shape.test.ts`, following
  `decision.server.data-source.state.test.ts`.
