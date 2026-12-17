# Architecture: Decision on Microsoft's IDecisionClient

Every Decision call now runs on Microsoft.Extensions.AI (M.E.AI) types from caller to provider.
Our own client, request, response, question and answer types are deleted. What stays ours is
what chat keeps too: a builder-based service that resolves the profile, a factory, and a stack
of wrappers, now built on M.E.AI's `DelegatingDecisionClient`.

![Decision pipeline](./diagrams/decision-pipeline.svg)

## Decisions

- **M.E.AI types everywhere**, not our own types wrapping theirs. One model to learn, and any
  M.E.AI decision client plugs straight in.
- **The service mirrors `IAIChatService`**, not the old `AskAsync`/profile overloads. Two
  methods: `GetDecisionAsync(configure, request)` and `CreateDecisionClientAsync(configure)`.
  The builder already carries profile id, alias and options. Typed answers come from M.E.AI's
  `DecisionDefinition<T>` on a client from `CreateDecisionClientAsync`. Embedding,
  speech-to-text and image generation follow the same shape.
- **Wrappers derive from `DelegatingDecisionClient`**, not hand-written pass-through classes.
  `IAIDecisionMiddleware.Apply` takes and returns `IDecisionClient`, as
  `IAIChatMiddleware.Apply` does with `IChatClient`.
- **Our validation limits stay** (2 to 255 candidates, 2 to 10 levels, unique non-blank ids),
  now checked on M.E.AI's types. M.E.AI doesn't enforce them and Jev does.
- **"Unanswered" passes the answer check** when its `QuestionId` and `Kind` match the
  question. Each caller decides what it means (SPEC, R9 to R13). It's never turned into an
  exception or a no.
- **Shared state is a JSON string for text callers.** Callers wrap their text with
  `JsonSerializer.SerializeToElement(text)`. The TypeSafe adapter sends a JSON string's value
  as Jev's plain-text state, and any other JSON as its raw text, so Jev sees exactly what it
  sees today.
- **Score levels get ids.** Automate and the API use positional ids (`"0"`, `"1"`, ...), so
  two levels with the same wording stay apart (the October bug). Callers read
  `answer.Score ?? answer.GetExpectedScore(question)`.
- **Confidence travels in `DecisionAnswer.AdditionalProperties["confidence"]`**, behind a
  constant, `AIDecisionAnswerProperties.Confidence`. M.E.AI's OpenAI adapter already writes
  that exact key for choice and score (probe, 16-12-2026); TypeSafe writes it from Jev.
- **`Score` is a 0-based position in the levels list**, not a level id (probe: levels `"1"`,
  `"2"`, `"3"` with all weight on `"3"` gave `Score` 2). Nearest-level labels in Automate
  work by position, as today.
- **Images ride on `DecisionRequest.Contents`** as `DataContent`. Nothing else in Core
  changes for them, apart from tracking and tracing.
- **A provider that can't take images throws `NotSupportedException`**, which our error
  classifier turns into an `InvalidRequest` error carrying the provider's message. No
  per-model "accepts images" flag until something can read it.
- **Automate shares one media resolver.** The media-key parsing, permission check, resolve and
  size limits move out of `RunAgentAction` into an internal helper that the Decision actions
  use too, with an images-only filter.
- **TypeSafe implements `IDecisionClient` directly** and reports `DecisionClientMetadata`
  (provider name, default model, all three kinds) through `GetService`.
- **OpenAI uses M.E.AI's `OpenAIDecisionClient`** through `CreateOpenAIClient(settings)
  .GetDecisionsClient().AsIDecisionClient(modelId)`. No adapter code of ours. Models are found
  by name (`^gpt-6-luna`), like OpenAI's speech-to-text capability finds `-transcribe` models,
  since OpenAI's model list doesn't say which models decide.
- **The M.E.AI version range stays `[11.1.0, 11.999.999)`.** We already ship on experimental
  M.E.AI types (`ISpeechToTextClient`, `MEAI001`) in a range. A tighter cap would block chat
  fixes and clash with packages that need a newer M.E.AI.
- **The experimental switch stays** (`Umbraco:AI:Experimental:Decision`), and so does our
  `UMBRACOAI_DECISION` diagnostic on what's left of ours (service, builder, factory,
  middleware, capability base classes).

## What changes

**Core (`Umbraco.AI/src/Umbraco.AI.Core`)**

```text
Decision/
  IAIDecisionService.cs              # GetDecisionAsync + CreateDecisionClientAsync, builder only
  AIDecisionService.cs               # notifications, scopes, profile resolution (as today)
  AIDecisionBuilder.cs               # WithDecisionOptions(DecisionOptions)
  IAIDecisionClientFactory.cs        # returns IDecisionClient
  AIDecisionClientFactory.cs
  IAIDecisionMiddleware.cs           # Apply(IDecisionClient)
  AIDecisionAnswerProperties.cs      # new: Confidence key
  ValidatingDecisionClient.cs        # DelegatingDecisionClient
  DecisionQuestionValidator.cs       # same limits, M.E.AI question types
  DecisionAnswerChecker.cs           # ordered answers, QuestionId, Kind, unanswered allowed
  AIErrorClassifyingDecisionClient.cs  # NotSupportedException → InvalidRequest
  ScopedProfileDecisionClient.cs
  ScopedInlineDecisionClient.cs
  AITrackingDecisionClient.cs        # content summary in prompt data, unanswered in response data
  AIOpenTelemetryDecisionMiddleware.cs  # + gen_ai.decision.content_count
  AIDecisionExceptionFactory.cs
  (deleted) IAIDecisionClient, AIDecisionRequest, AIDecisionResponse, AIDecisionOptions,
            AIDecisionQuestion, AIBinary/Choice/ScoreDecisionQuestion, AIDecisionOption,
            AIDecisionScoreLevel, AIDecisionAnswer, AIBinary/Choice/ScoreDecisionAnswer
Providers/
  IAICapability.cs                   # IAIDecisionCapability + base classes return IDecisionClient;
                                     # ApplyCapabilitySettings(..., DecisionOptions)
  DeclaredSettingsDecisionClient.cs  # DelegatingDecisionClient
  CapabilitySettingsDecisionClient.cs  # DelegatingDecisionClient
Guardrails/Evaluators/DecisionGuardrailEvaluator.cs   # BinaryDecisionQuestion, unanswered rule
Tests/Graders/DecisionJudgeGrader.cs                  # BinaryDecisionQuestion, unanswered rule
```

**Web (`Umbraco.AI/src/Umbraco.AI.Web`) and backoffice client**

```text
Api/Management/Decision/
  Controllers/AskDecisionController.cs   # maps the new wire shape (SPEC)
  Models/AskDecisionRequestModel.cs      # candidates, levels with ids, trueDescription
  Models/DecisionResponseModel.cs        # selectedCandidateId, + unanswered type
Web.StaticAssets/Client/src/decision/    # types.ts, data source, controller; regenerated client
```

**Agent (`Umbraco.AI.Agent/src/Umbraco.AI.Agent.Core`)**

```text
Agents/Selection/DecisionAgentSelector.cs   # ChoiceDecisionQuestion, candidates = agent ids
Memory/DecisionMemorySaveCheck.cs           # ChoiceDecisionQuestion
```

**Automate (`Umbraco.AI.Automate/src/Umbraco.AI.Automate`)**

```text
Actions/
  AskYesNoDecisionAction.cs, AskChoiceDecisionAction.cs,
  AskScoreDecisionAction.cs, AskDecisionsAction.cs   # M.E.AI types, Images, unanswered
  AskYesNo/Choice/Score/DecisionsSettings.cs         # + Images field
  RunAgentAction.cs                                  # uses the shared resolver
Media/AIMediaAttachmentResolver.cs                   # new, internal: parse, authorize,
                                                     # resolve, limits, optional images-only
```

**TypeSafe (`Umbraco.AI.TypeSafe/src/Umbraco.AI.TypeSafe`)**

```text
TypeSafeDecisionClient.cs      # IDecisionClient; JSON state → text; confidence → AdditionalProperties;
                               # Contents → NotSupportedException; metadata via GetService
TypeSafeDecisionCapability.cs  # returns IDecisionClient
TypeSafeProvider.cs            # connection probe on BinaryDecisionQuestion
```

**OpenAI (`Umbraco.AI.OpenAI/src/Umbraco.AI.OpenAI`)**

```text
OpenAIDecisionCapability.cs    # new: ^gpt-6-luna models, OpenAIDecisionClient
OpenAIProvider.cs              # WithCapability<OpenAIDecisionCapability>() (pragma, like image gen)
```

- **Audit and usage tracking:** prompt data lists each content item's media type, name and
  size, never its bytes. Response data records unanswered questions with their reason.
- **Tracing:** the `gen_ai.decision` activity adds `gen_ai.decision.content_count`.
- **Notifications:** `AIDecisionExecutingNotification` and `AIDecisionExecutedNotification`
  keep their shape.
- **Tests:** every test that builds our old types moves to M.E.AI's; the fake decision client
  and capability in `Umbraco.AI.Tests.Common` become `IDecisionClient` fakes.
- **Docs:** the v19 Decision pages in UmbracoDocs, as a separate PR.

Not touched: persistence and migrations (nothing stored changes shape), Deploy (it moves the
default Decision profile id, unchanged), Extraction (no M.E.AI equivalent; it keeps its own
types), Microsoft Foundry (no Decision capability yet), v17 and v18 (BRIEF).
