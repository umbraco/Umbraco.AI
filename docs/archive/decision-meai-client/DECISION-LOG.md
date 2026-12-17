# Decision log

## 16-12-2026 — Scoped during `feature-explore`

- **Full move to M.E.AI's decision types** (user). Providers, wrappers and callers use
  `IDecisionClient` and its request, question and answer types; only `IAIDecisionService` stays
  ours, for profile resolution. Our API is `[Experimental]` precisely so it can change.
  *Rejected:* wrapping M.E.AI behind our own public types (two models to keep in sync).
  Supersedes the 01-10-2026 plan in `docs/archive/decision-capability-release/DECISION-LOG.md`,
  which kept our types as the public surface.
- **No shims or `[Obsolete]` proxies** (user). The experimental flag already says anything can
  change.
- **v19 only** (user). v19 is on M.E.AI 11.1.0; v17/v18 stay on 10.x and aren't ported.
- **Image input is in scope** (user). Decisions can judge images alongside text, through the
  service and the Automate Decision actions. *Rejected:* leaving it for a later feature (the
  brief's first draft, guess 6).
- **Brief guesses accepted as written** (user, "continue"): ships in a 19.x minor; saved Automate
  automations and their `Confidence` output keep working; `decision/ask` may change shape;
  OpenAI joins as a second provider; "unanswered" is its own outcome; no Copilot tool; images
  only, no documents.

## 16-12-2026 — Designed during `feature-design`

- **`IAIDecisionService` mirrors `IAIChatService`**: builder-only `GetDecisionAsync` and
  `CreateDecisionClientAsync`. *Rejected:* keeping profile-id/alias and one-question `AskAsync`
  overloads (v19 chat already dropped them; typed answers come from M.E.AI's
  `DecisionDefinition<T>`).
- **Wrappers become `DelegatingDecisionClient`s; middleware takes `IDecisionClient`.**
- **Confidence in `AdditionalProperties["confidence"]`.** Live probe (5 calls, gpt-6-luna)
  showed M.E.AI's OpenAI adapter already uses that key for choice and score.
- **`Score` is a 0-based position**, per the probe. Score levels get positional ids.
- **"Unanswered" is a valid answer.** The probe got `UnansweredDecisionAnswer` (reason
  `refusal`, kind kept, no exception) from a question about a named private person.
- **Images on `DecisionRequest.Contents`;** a PNG was accepted by gpt-6-luna. A provider that
  can't take them throws `NotSupportedException`, classified as `InvalidRequest`.
  *Rejected for now:* a per-model "accepts images" metadata key (nothing could read it yet).
- **M.E.AI range stays `[11.1.0, 11.999.999)`**, as for `ISpeechToTextClient`. *Rejected:* a
  tighter cap (blocks chat fixes, clashes with packages needing newer M.E.AI).
- **OpenAI Decision capability uses M.E.AI's `OpenAIDecisionClient` unchanged.**
- **Design guesses approved as written** (user, 16-12-2026): builder-only service; image
  failures as `NotSupportedException` → `InvalidRequest`; OpenAI models by `^gpt-6-luna`; no
  Images mockup (generated like Attachments); 10 images / 20 MB; no images on `decision/ask`;
  unanswered fails single-question Automate steps.

## 16-12-2026 — Sequenced during `feature-plan`

- **Core swaps in one task (T2).** Core only compiles with every type moved at once, guardrail
  and grader included. Later Core tasks (T3-T5) add behaviour on top.
- **The branch is pushed only after T10** (Automate). T2 breaks TypeSafe, Web, Agent and
  Automate until their tasks land; tasks commit locally in order so every pushed state builds.
  *Rejected:* a temporary adapter keeping the old types alive (throwaway code on an
  experimental API), as in October.
- **T4 waits for T3:** both edit `AITrackingDecisionClient`.
- **Specs live in the plan folder** (`specs/`), mirroring their target paths, because the main
  checkout is on `v18/dev` and the v19 branch doesn't exist yet. `feature-build` moves them
  into the worktree when it cuts it.
- **T1 builds a v19 demo site first**, since none exists and T13-T15 need one.
- **Unreadable media is an authentication error** for Decision actions too, as Run AI Agent
  reports it. Found while writing specs: SPEC R15 said validation, which would have made the
  shared resolver behave two ways. DEC-11 now splits missing (AC4) from unreadable (AC5).
- **16-12-2026** Three BadDecisionQuestionsTests message specs (DEC-2 AC3, AC5, AC6) assert M.E.AI's own wording since its constructors throw before our validator; exception type and no-provider-call unchanged (feature-build, task T2, agent)
- **16-12-2026** Deleted AskTypedDecision*Tests and dropped impossible-shape answer cases; M.E.AI closed hierarchy cannot represent them (feature-build, task T2, agent)
- **16-12-2026** Guardrail/grader treat unanswered/wrong-kind via InvalidOperationException into existing error path; T5 refines (feature-build, task T2, agent)
- **16-12-2026** DecisionAnswerChecker needed no change: matching unanswered already passes; T3 adds audit snapshot {Kind, Unanswered, Reason lowercase} (feature-build, task 3, agent)
- **16-12-2026** UriContent summarised as MediaType + last path segment of absolute http(s) URIs only (name null otherwise, Size null) so no query/SAS token or data: payload reaches the audit log (feature-build, task 4, agent)
- **16-12-2026** NotSupportedException mapped broadly to InvalidRequest as the plan says, not narrowed to requests with Contents (feature-build, task 4, agent)
- **16-12-2026** TypeSafe refuses non-text content in any question part (instructions, descriptions), not just request.Contents, with NotSupportedException before HTTP; M.E.AI contract says throw for content it cannot represent (feature-build, task 6, agent)
- **16-12-2026** Dropped [Experimental(UMBRACOAI_DECISION)] from TypeSafeDecisionClient: it no longer touches Core's experimental types, only MEAI001 ones (feature-build, task 6, agent)
- **16-12-2026** OpenAI decision models matched by ^gpt-6-luna, so gpt-6-luna-healthcare is offered too (live list showed both) (feature-build, task 7, agent)
- **16-12-2026** No old test cases deleted; Decision controller tests retyped to M.E.AI types, guardrail/judge tests already compiled (feature-build, task 8, agent)
- **16-12-2026** A candidate with no description is sent to M.E.AI with its id as the description (feature-build, task 8, agent)
- **16-12-2026** Unanswered response kind is the lowercase question kind and reason is Reason.ToString(); level ids are positional only when no level supplies an id, mixed gives 400 (feature-build, task 8, agent)
- **16-12-2026** One internal confidence reader AIDecisionAnswerProperties.ReadConfidence shared by checker and controller; Automate (T10) should reuse it (feature-build, task 8, agent)
- **16-12-2026** Live decision/ask smoke and host/DI integration test not done in T8; deferred to T14 because demo site cannot build until T9-T12 (feature-build, task 8, agent)
- **16-12-2026** Ask questions fails the step with a Validation error when no question is answered; SPEC R10 only says it succeeds when at least one is (feature-build, task 10, agent)
- **16-12-2026** Option with a blank value is described by its key since M.E.AI DecisionCandidate needs a description; single-question actions use fixed question id 'question' (feature-build, task 10, agent)
- **16-12-2026** Kept 'new AIMediaAttachmentResolver' in the Decision action ctors, not DI: registering would put an internal type in public ctors (feature-build, task 12, agent)
- **16-12-2026** Kept old 4-arg Decision action ctors as [Obsolete(... Will be removed in v21.)] chaining via StaticServiceProvider; new ctor has [ActivatorUtilitiesConstructor] (feature-build, task 12, agent)
- **16-12-2026** Public frontend Decision types follow the wire names with no shims: trueDescription/falseDescription, candidates{id}, selectedCandidateId, score probabilities keyed by level id string; new UaiUnansweredDecisionResult {kind:'unanswered', questionKind, reason} (feature-build, task 13, agent)
- **16-12-2026** Decision audit snapshots were record ToString() garbage; tracking client now passes JSON strings (feature-build, task 14, agent)
- **16-12-2026** Split the v19 Decision docs into two linked draft PRs (#8917, #8918) because 17 files needed changes and the limit is 10 (feature-build, task 16, agent)
- **17-12-2026** Decision-related follow-ups are fixed in this PR; other bugs found during the build are filed as issues (feature-build, follow-ups, user)
- **17-12-2026** An unanswered answer skips the confidence range check: its confidence describes a refusal, and callers already handle unanswered (feature-build, follow-ups, agent)
- **17-12-2026** A null unanswered Reason is audited as JSON null, not omitted (feature-build, follow-ups, agent)
- **17-12-2026** OpenAI Decision 0 output tokens come from OpenAI's own response (raw body output_tokens 0); "Unknown" failures most likely came from answer-check failures, which use Unknown by design. No code change (feature-build, follow-ups, agent)
- **17-12-2026** Empty decision requests stay allowed (TypeSafe answers from question text); a provider's ArgumentException about request shape is shown as InvalidRequest with its message, not Unknown (backport smoke, agent)
