# Brief: Decision on Microsoft's IDecisionClient

Umbraco AI's Decision capability runs on its own client and question/answer types, because
Microsoft.Extensions.AI (M.E.AI) had none. M.E.AI 11.1.0 now ships an experimental
`IDecisionClient`, so our types duplicate Microsoft's. Package developers and provider authors
have to learn and convert between two models, and we can't use M.E.AI decision providers
(OpenAI, community packages) without writing our own adapters.

## Why now
- M.E.AI 11.1.0 shipped `IDecisionClient` on 15-12-2026, and v19 already depends on it.
- Our October plan was to move once Microsoft shipped it in a release. That has now happened.
- Every "revisit when" trigger we parked in October has fired: an unanswered outcome, image
  input, per-provider supported kinds, decisions as a tool, and a second provider (OpenAI).
- The longer our own types live in a stable 19.x line, the more outside code depends on them.

## Done when
- No Umbraco-owned decision client, request, response, question or answer type is left in
  Core. Providers hand back M.E.AI's `IDecisionClient`, and callers use M.E.AI's types.
- `IAIDecisionService` still resolves profiles by id, alias or default, the same way chat does.
- TypeSafe (Jev) answers yes/no, choice, score and a mixed batch live on the v19 demo site.
- Every existing consumer works on the v19 demo site: the four Automate Decision actions,
  Copilot's Decision agent selector, the agent memory save check, the Decision guardrail, the
  Decision judge grader, and the backoffice `decision/ask` call.
- A decision can judge images alongside text. A developer passes images through
  `IAIDecisionService`, and an editor picks media for the Automate Decision actions, which
  also accept media bound from earlier workflow steps.
- On a provider that can't take images (TypeSafe's Jev today), the backoffice doesn't offer
  image input, and a code call with images fails with a clear message, not a wrong answer.
- Usage tracking, audit logs and OpenTelemetry traces show the same detail they do today, and
  record that an image was sent without storing the image itself.
- OpenAI is a second Decision provider, through M.E.AI's `OpenAIDecisionClient`, and answers
  all three kinds and a mixed batch live.
- An "unanswered" question (the model refuses one question in a batch) is its own outcome
  everywhere, never read as a no or a low score.
- Saved Automate automations keep working unchanged: the four Decision actions keep their
  settings shape (option `Key`/`Value`, levels, threshold) and outputs, including `Confidence`.
- A developer can register any M.E.AI decision client (for example a community package) as a
  provider capability with a thin wrapper and no conversion code.
- The UmbracoDocs Decision pages for v19 describe the new types.

## Must work with
- Umbraco CMS 19 only (`v19/dev`).
- M.E.AI `[11.1.0, 11.999.999)`, the range v19 already uses.
- SQL Server and SQLite. Decision profiles and settings are stored, so nothing stored may need
  migrating.
- Umbraco Deploy: the default Decision profile setting still transfers.
- Ships in the next 19.x minor, with the break called out in the changelog. No major bump,
  since every type involved is `[Experimental]`.
- The Management API `decision/ask` endpoint and its TypeScript client may change shape to
  match the new names. It's already behind the Decision capability gate and experimental.

## Unknowns
- **M.E.AI will change again.** It's `MEAI001` experimental and Microsoft expects the shape to
  change. With a version range, a site that picks up a later 11.x could hit missing members at
  run time. How we guard against that is open.
- **Jev on string score levels.** Our score levels are numbered by position; M.E.AI's have
  string ids and a score that can be empty. It's unclear how Jev's answers map without loss.
- **Shared state as JSON.** M.E.AI's state is a `JsonElement`; every caller of ours passes
  text. It's unclear whether sending text as a JSON string changes answers.
- **Losing `Confidence`.** M.E.AI has no confidence on choice or score. Keeping Automate's
  `Confidence` output depends on whether we can still get it from TypeSafe's raw answer.
- **Knowing which providers take images.** M.E.AI's `SupportedKinds` lists question kinds
  only, not input types. Whether a provider accepts images has to come from somewhere else.
- **Image limits.** OpenAI's decision API limits on image count, size and formats aren't
  checked yet, nor how they compare with the Run AI Agent attachment limits (10 files, 20 MB).
- **Our wrappers on `DelegatingDecisionClient`.** Tracking, error sorting, answer checks and
  settings enforcement must all fit M.E.AI's base class and builder. M.E.AI has no
  OpenTelemetry wrapper yet, so ours stays, but it may clash with one Microsoft adds later.

## Not doing
- **Porting to v17 or v18.** They're on M.E.AI 10.x; moving an LTS line to M.E.AI 11 is too
  risky a dependency change.
- **Compatibility shims or `[Obsolete]` proxies for the old types.** The whole Decision API is
  `[Experimental]` so it can change freely; keeping both models defeats the move.
- **Wrapping M.E.AI behind our own types.** That keeps two models in sync forever.
- **Decisions as a Copilot tool (`AsAIFunction`).** No editor use case yet.
- **Document input (PDFs and similar).** Media library images only, until a decision provider
  accepts documents.
