[Plan folder](https://github.com/umbraco/Umbraco.AI/blob/b44ed6fb9e55d59a52aedca79f1865a6f0b8dc5f/docs/archive/decision-meai-client) | Docs: umbraco/UmbracoDocs#8917, umbraco/UmbracoDocs#8918 | Ports: #889 (v18), #890 (v17)

> [!IMPORTANT]
> **7 choices were made without you.** Please check each one.
>
> **1. Design: older add-ons break against the new Core**\
> Plan said: ship in a 19.x minor, with the break called out in the changelog\
> Built: [Core, Web and Startup floor raised to 19.2.0](https://github.com/umbraco/Umbraco.AI/blob/b44ed6fb9e55d59a52aedca79f1865a6f0b8dc5f/Directory.Packages.props#L66). The published TypeSafe, Agent and Automate 19.0.x packages accept any Core 19.x, so a site that updates only Core gets missing-type errors at run time.
>
> - **A. Release Core, TypeSafe, OpenAI, Agent and Automate together, and say in the release notes they must be updated together** *(recommended: published ranges can't be changed)*
> - B. Hold the Core release until a later batch, and ship nothing of this until then
>
> **2. Design: public frontend Decision types renamed with no shims**\
> Plan said: `decision/ask` may change shape; nothing about the `@public` TypeScript types\
> Built: [types follow the new wire names](https://github.com/umbraco/Umbraco.AI/blob/b44ed6fb9e55d59a52aedca79f1865a6f0b8dc5f/Umbraco.AI/src/Umbraco.AI.Web.StaticAssets/Client/src/decision/types.ts#L16): `UaiDecisionOption` is now `UaiDecisionCandidate`, `trueCriteria`/`falseCriteria` are `trueDescription`/`falseDescription`, choice results use `selectedCandidateId`, plus a new `UaiUnansweredDecisionResult`. The old names shipped tagged `@public` in 19.1.0.
>
> - **A. Keep the renames and list them in the release notes** *(recommended: the feature is experimental and nothing in the backoffice calls it)*
> - B. Add deprecated type aliases for the old names
>
> **3. Design: Search keeps its Core floor at 19.1.0**\
> Plan said: nothing about Search\
> Built: [Search overrides Core and Startup to `[19.1.0, …)`](https://github.com/umbraco/Umbraco.AI/blob/b44ed6fb9e55d59a52aedca79f1865a6f0b8dc5f/Umbraco.AI.Search/Directory.Packages.props#L10) while the root moved to 19.2.0
>
> - **A. Keep 19.1.0** *(recommended: Search uses no Decision API, so it needn't force a Core update)*
> - B. Raise it to 19.2.0 to match the root
>
> **4. Behavior: Ask questions fails when no question is answered**\
> Plan said: SPEC R10 only says the step succeeds when at least one question is answered\
> Built: [the step fails with a Validation error naming each question and reason](https://github.com/umbraco/Umbraco.AI/blob/b44ed6fb9e55d59a52aedca79f1865a6f0b8dc5f/Umbraco.AI.Automate/src/Umbraco.AI.Automate/Actions/AskDecisionsAction.cs#L142)
>
> - **A. Keep it and add the rule to R10** *(recommended: matches R9, where a single-question step fails on unanswered)*
> - B. Succeed with every question output as `answered: false`
>
> **5. Behavior: a missing image is an authentication error**\
> Plan said: SPEC R15 says a reference that can't be found fails with a validation error\
> Built: [the shared resolver checks access first](https://github.com/umbraco/Umbraco.AI/blob/b44ed6fb9e55d59a52aedca79f1865a6f0b8dc5f/Umbraco.AI.Automate/src/Umbraco.AI.Automate/Media/AIMediaAttachmentResolver.cs#L77), and media the service account can't find fails that check, so it reports an authentication error, as Run AI Agent always has
>
> - **A. Keep it and reword R15 to match** *(recommended: one resolver, same behavior as Run AI Agent)*
> - B. Look the media up before the access check so missing is a validation error (changes Run AI Agent too)
>
> **6. Behavior: a blank description is filled in with the id**\
> Plan said: nothing about blank descriptions\
> Built: M.E.AI needs a description on every candidate, so [`decision/ask` sends the candidate id](https://github.com/umbraco/Umbraco.AI/blob/b44ed6fb9e55d59a52aedca79f1865a6f0b8dc5f/Umbraco.AI/src/Umbraco.AI.Web/Api/Management/Decision/Controllers/AskDecisionController.cs#L223) and [Automate sends the option key](https://github.com/umbraco/Umbraco.AI/blob/b44ed6fb9e55d59a52aedca79f1865a6f0b8dc5f/Umbraco.AI.Automate/src/Umbraco.AI.Automate/Helpers/DecisionActionMapping.cs#L35) in its place, both through one shared helper
>
> - **A. Keep it** *(recommended: saved automations with blank option values keep working)*
> - B. Reject a blank description with a 400 or a validation error
>
> **7. Behavior: an empty ask works on one provider and not the other**\
> Plan said: nothing about a request with no state and no contents\
> Built: empty requests stay allowed, and [a provider's `ArgumentException` becomes `InvalidRequest` with the provider's own message](https://github.com/umbraco/Umbraco.AI/blob/b44ed6fb9e55d59a52aedca79f1865a6f0b8dc5f/Umbraco.AI/src/Umbraco.AI.Core/Decision/AIErrorClassifyingDecisionClient.cs#L81). So an empty ask returns 400 "must provide state, contents, or both" on OpenAI, and 200 on TypeSafe, which answers from the question text.
>
> - **A. Keep it** *(recommended: TypeSafe can answer from the question alone, and OpenAI's message says what to fix)*
> - B. Reject an empty request ourselves, so every provider gives the same 400

## Why the change

Microsoft.Extensions.AI 11.1.0 now ships its own `IDecisionClient`, so this moves Umbraco AI's Decision feature onto it, which removes our duplicate types, lets any M.E.AI decision provider plug in, and adds OpenAI and image input.

## What it looks like

**Where to find it:** Automation › any workspace › a Decision automation › its step › pencil. Each of the four Decision actions (yes/no, choice, score, Ask questions) has a new optional **Images** field.

**Who can see it:** anyone who can edit automations in the Automation section. This PR doesn't change access.

| Before | After |
|---|---|
| ![Decision action settings before](https://github.com/umbraco/Umbraco.AI/blob/b44ed6fb9e55d59a52aedca79f1865a6f0b8dc5f/docs/archive/decision-meai-client/screenshots/decision-action-settings-before.png?raw=true) | ![Decision action settings after](https://github.com/umbraco/Umbraco.AI/blob/b44ed6fb9e55d59a52aedca79f1865a6f0b8dc5f/docs/archive/decision-meai-client/screenshots/decision-action-settings-after.png?raw=true) |

## How to verify

On the v19 demo site with `Umbraco:AI:Experimental:Decision` turned on, an OpenAI connection, and a TypeSafe connection with a Decision profile:

1. Open the OpenAI connection's Decision capability. You should see `gpt-6-luna` in the model list. Test both connections: each passes.
2. `POST /umbraco/ai/management/api/v1/decision/ask` with a binary, a choice and a score question, once on each profile. Each returns 200 with usage; choice has `selectedCandidateId`, score has `probabilities` keyed `"0"`, `"1"`, …
3. Make a yes/no Decision automation on the OpenAI profile, pick a red image in **Images**, and ask "Is the image red?". The run completes with `true`. Add a second image: it still completes.
4. Run the same automation on the TypeSafe profile. The step fails with "TypeSafe Jev doesn't accept images…", and the audit log shows an `InvalidRequest` entry.
5. Open that audit entry. The prompt data lists the image's media type, name and size, never its data.
6. Put a PDF's key in **Images**. The step fails with a validation error before any provider call (no audit entry).
7. Run a choice, a score and an Ask questions automation. Each completes, with `Confidence` on choice and score as before.
8. `POST decision/ask` with a question but no state and no contents. On OpenAI you get 400 with "must provide state, contents, or both". On TypeSafe you get 200 with an answer.
9. In Copilot, leave the agent on auto and send a message. The stream's `agent_selected` event has selector id `decision`.
10. Let an agent save a memory. The audit log shows the memory save check's Decision call.
11. Trigger the Decision guardrail with an allowed and a blocked message: 200, then 422 Blocked.
12. Run an AI test with the Decision judge grader. It passes with a score.

## Good to know

- Core, Web and Startup floors are now 19.2.0, so the next Core release must be a minor (Core's `version.json` is 19.1.1).
- A live "unanswered" refusal never happened on TypeSafe or OpenAI, so only unit specs cover it.
- The ports https://github.com/umbraco/Umbraco.AI/pull/889 (v18) and https://github.com/umbraco/Umbraco.AI/pull/890 (v17) merge after this one. They bring M.E.AI 11.1 to those lines.
- The docs are two draft PRs that merge together: https://github.com/umbraco/UmbracoDocs/pull/8917 and https://github.com/umbraco/UmbracoDocs/pull/8918.
- Re-checked live on v19 after the last two fix rounds (17-12-2026): 7 of 7 checks pass.

## Change outline

Every Decision call now runs on M.E.AI types from caller to provider. Our wrappers sit between them as `DelegatingDecisionClient`s.

![Decision pipeline](https://github.com/umbraco/Umbraco.AI/blob/b44ed6fb9e55d59a52aedca79f1865a6f0b8dc5f/docs/archive/decision-meai-client/diagrams/decision-pipeline.svg?raw=true)

The service now mirrors `IAIChatService`: builder only, with typed answers from M.E.AI's `DecisionDefinition<T>`.

```diff
 public interface IAIDecisionService
 {
-    Task<AIDecisionResponse<TAnswer>> AskAsync<TAnswer>(...);              // 4 overloads
-    Task<AIDecisionResponse> GetDecisionResponseAsync(...);                // 4 overloads
+    Task<DecisionResponse> GetDecisionAsync(Action<AIDecisionBuilder> configure, DecisionRequest request, CancellationToken ct = default);
+    Task<IDecisionClient> CreateDecisionClientAsync(Action<AIDecisionBuilder> configure, CancellationToken ct = default);
 }

 public interface IAIDecisionMiddleware
 {
-    IAIDecisionClient Apply(IAIDecisionClient client);
+    IDecisionClient Apply(IDecisionClient client);
 }
```

Core files. Our own client, request, response, question and answer types are gone.

```diff
 Umbraco.AI.Core/Decision/
-  IAIDecisionClient.cs, AIDecisionRequest.cs, AIDecisionResponse.cs, AIDecisionOptions.cs
-  AIDecisionQuestion.cs, AIBinary/Choice/ScoreDecisionQuestion.cs, AIDecisionOption.cs, AIDecisionScoreLevel.cs
-  AIDecisionAnswer.cs, AIBinary/Choice/ScoreDecisionAnswer.cs
+  AIDecisionAnswerProperties.cs        # "confidence" key + internal reader shared by callers
+  DecisionContentText.cs               # internal: text of a question part
+  DecisionQuestionDefaults.cs          # internal: positional level ids, description-or-id, shared with Automate
   IAIDecisionService.cs, AIDecisionService.cs   # builder-only methods
   ValidatingDecisionClient.cs          # same limits, on M.E.AI question types
   DecisionAnswerChecker.cs             # order, id, kind; "unanswered" passes
   AIErrorClassifyingDecisionClient.cs  # NotSupportedException on non-text input, or a provider ArgumentException -> InvalidRequest
   AITrackingDecisionClient.cs          # JSON snapshots; image summary without data
   AIOpenTelemetryDecisionMiddleware.cs # + gen_ai.decision.content_count
 Umbraco.AI.Core/Providers/
   IAICapability.cs                     # Decision capabilities return IDecisionClient
 Umbraco.AI.TypeSafe/TypeSafeDecisionClient.cs   # implements IDecisionClient; refuses images
+Umbraco.AI.OpenAI/OpenAIDecisionCapability.cs   # ^gpt-6-luna, M.E.AI's OpenAIDecisionClient
+Umbraco.AI.Automate/Media/AIMediaAttachmentResolver.cs  # shared with Run AI Agent
```

The `decision/ask` wire shape.

```diff
 // Request question
-{ $type: "binary"; trueCriteria?; falseCriteria? }
+{ $type: "binary"; trueDescription?; falseDescription? }
-{ $type: "choice"; options: { key, description? }[] }
+{ $type: "choice"; candidates: { id, description? }[] }
-{ $type: "score"; levels: { description }[] }
+{ $type: "score"; levels: { id?, description }[] }   // no id: positional "0", "1", …

 // Response
-{ $type: "choice"; choice; probabilities; confidence? }
+{ $type: "choice"; selectedCandidateId; probabilities; confidence? }
 { $type: "score"; score; probabilities; confidence? }  // probabilities keyed by level id; score is a 0-based position
+{ $type: "unanswered"; kind; reason }
```

What each caller does with "unanswered".

| Caller | Unanswered means | Change |
|---|---|---|
| Automate yes/no, choice, score | step fails, Validation | new |
| Automate Ask questions | `answered: false`; fails if none answered | new |
| Decision guardrail | evaluator error | new |
| Decision judge grader | `IsError` result | new |
| Copilot agent selector, memory save check | no opinion, next one decides | new |

<details>
<summary>Checked and fine (14)</summary>

- Old 4-argument Decision action constructors stay, `[Obsolete]` ("Will be removed in v21."), per the repo's public API rule ([AskYesNoDecisionAction.cs#L40](https://github.com/umbraco/Umbraco.AI/blob/b44ed6fb9e55d59a52aedca79f1865a6f0b8dc5f/Umbraco.AI.Automate/src/Umbraco.AI.Automate/Actions/AskYesNoDecisionAction.cs#L40)).
- TypeSafe refuses non-text content in any question part, not only `Contents` ([TypeSafeDecisionClient.cs#L86](https://github.com/umbraco/Umbraco.AI/blob/b44ed6fb9e55d59a52aedca79f1865a6f0b8dc5f/Umbraco.AI.TypeSafe/src/Umbraco.AI.TypeSafe/TypeSafeDecisionClient.cs#L86)).
- A `NotSupportedException` maps to `InvalidRequest` only when the request carries images or other non-text parts, as SPEC R6 says; any other goes through normal classification ([AIErrorClassifyingDecisionClient.cs#L72](https://github.com/umbraco/Umbraco.AI/blob/b44ed6fb9e55d59a52aedca79f1865a6f0b8dc5f/Umbraco.AI/src/Umbraco.AI.Core/Decision/AIErrorClassifyingDecisionClient.cs#L72)).
- A URL image is logged by type and file name only, never its query string or a `data:` payload ([AITrackingDecisionClient.cs#L89](https://github.com/umbraco/Umbraco.AI/blob/b44ed6fb9e55d59a52aedca79f1865a6f0b8dc5f/Umbraco.AI/src/Umbraco.AI.Core/Decision/AITrackingDecisionClient.cs#L89)).
- Audit snapshots are now JSON; they were record `ToString()` output ([AITrackingDecisionClient.cs#L73](https://github.com/umbraco/Umbraco.AI/blob/b44ed6fb9e55d59a52aedca79f1865a6f0b8dc5f/Umbraco.AI/src/Umbraco.AI.Core/Decision/AITrackingDecisionClient.cs#L73)).
- `^gpt-6-luna` also lists `gpt-6-luna-healthcare`, as the plan's pattern allows ([OpenAIDecisionCapability.cs#L41](https://github.com/umbraco/Umbraco.AI/blob/b44ed6fb9e55d59a52aedca79f1865a6f0b8dc5f/Umbraco.AI.OpenAI/src/Umbraco.AI.OpenAI/OpenAIDecisionCapability.cs#L41)).
- Score levels get positional ids only when none has an id; a mix returns 400 ([AskDecisionController.cs#L242](https://github.com/umbraco/Umbraco.AI/blob/b44ed6fb9e55d59a52aedca79f1865a6f0b8dc5f/Umbraco.AI/src/Umbraco.AI.Web/Api/Management/Decision/Controllers/AskDecisionController.cs#L241)).
- `[Experimental]` kept on `TypeSafeDecisionClient` and `AIDecisionAnswerProperties` after the whole-feature review ([TypeSafeDecisionClient.cs#L30](https://github.com/umbraco/Umbraco.AI/blob/b44ed6fb9e55d59a52aedca79f1865a6f0b8dc5f/Umbraco.AI.TypeSafe/src/Umbraco.AI.TypeSafe/TypeSafeDecisionClient.cs#L30)).
- Three bad-question specs assert M.E.AI's own messages, and typed-answer tests for shapes M.E.AI can't represent were deleted; the exception types and "no provider call" checks are unchanged.
- An "unanswered" answer skips the confidence range check: its confidence describes a refusal, and every caller already handles unanswered ([DecisionAnswerChecker.cs#L90](https://github.com/umbraco/Umbraco.AI/blob/b44ed6fb9e55d59a52aedca79f1865a6f0b8dc5f/Umbraco.AI/src/Umbraco.AI.Core/Decision/DecisionAnswerChecker.cs#L90)).
- An "unanswered" answer with no reason is audited as `null`, not left out ([AITrackingDecisionClient.cs#L156](https://github.com/umbraco/Umbraco.AI/blob/b44ed6fb9e55d59a52aedca79f1865a6f0b8dc5f/Umbraco.AI/src/Umbraco.AI.Core/Decision/AITrackingDecisionClient.cs#L156)).
- OpenAI Decision calls report 0 output tokens because OpenAI's own response says 0; no code change.
- The `ArgumentException` catch sits below our own validator, so it only sees errors from the provider's SDK; the other error classifiers don't catch it ([AIErrorClassifyingDecisionClient.cs#L81](https://github.com/umbraco/Umbraco.AI/blob/b44ed6fb9e55d59a52aedca79f1865a6f0b8dc5f/Umbraco.AI/src/Umbraco.AI.Core/Decision/AIErrorClassifyingDecisionClient.cs#L81)).
- The Extraction files only lost a doc reference to the deleted `IAIDecisionClient`.

</details>

**Plan archived:** the plan folder moves to `docs/archive/decision-meai-client/` in this PR. The move needs no review.

<!-- described-at: b44ed6fb9e55d59a52aedca79f1865a6f0b8dc5f -->
