# Plan

Task checklist for `feature-build`. Work lands on `v19/dev` via a worktree branch named
`v19/topic/agent-knowledge-sets` (so the branch maps back to this folder). No backport: v17 and v18
keep global knowledge sets. The UmbracoDocs page is a follow-up after merge, not a task here (see
bottom).

Design: [ARCHITECTURE.md](ARCHITECTURE.md). Decisions: [DECISION-LOG.md](DECISION-LOG.md).

## Decisions taken in planning

- **Source attribution:** the resolver keeps `EntityName = null` for knowledge sources, as today.
  The agent/prompt name isn't on the runtime context, and adding it is unrelated to this feature.
  (Closes ARCHITECTURE "Decisions to confirm" 2.)
- **Seed mechanism:** start with a migration step; T14 checks the services work inside the migration
  scope and falls back to a one-time startup handler if they don't. (ARCHITECTURE "Decisions to
  confirm" 1 is settled by T14's spike.)

## Tasks

Specs live in each product's `tests/*.Tests.Unit` (and `*.Tests.Integration` where noted). Each
task ends with the touched product's `dotnet build` and tests green, and `dotnet format` /
`prettier` clean on its changed files.

- [x] **T1** - Core resolver. Add `ContextKeys.KnowledgeSetIds` and
  `ContextKeys.KnowledgeSetIdsOverride` (`Umbraco.AI.Core/Constants.cs`, next to
  `ContextIdsOverride`, same doc style). `KnowledgeSetContextResolver` takes
  `IAIRuntimeContextAccessor`; ids = override ?? entity list; neither → `Empty`. Distinct
  (case-insensitive), in the given order; unknown id → skip with a debug log. Item mapping and
  `CreateResourceId` unchanged. Update `KnowledgeSetContextResolverTests`: no key → empty; entity
  list filters; override replaces; empty override → empty; unknown skipped; duplicates collapsed;
  GUIDs unchanged.
  depends-on: none. parallel-group: A

- [x] **T2** - Core test overrides record. Add `AITestRunOverrides` (init-only, nullable
  `ProfileId`, `ContextIds`, `GuardrailIds`, `KnowledgeSetIds`, `static None`). New overloads taking
  it on `IAITestRunner.ExecuteTestAsync` and `IAITestService.RunTestAsync` /
  `RunTestBatchAsync` / `RunTestsByTagsAsync`; old signatures build a record and proxy,
  `[Obsolete("Use the overload taking AITestRunOverrides instead. Will be removed in v21.")]`.
  `IAITestFeature.ExecuteAsync(test, runNumber, AITestRunOverrides, ct)` as a default interface
  method forwarding to the old one; obsolete the old one. `AITestFeatureBase` and
  `AITestRunner.ExecuteRunsAsync` use the record internally. Callers inside the repo move to the new
  overloads (no obsolete warnings left in our own code). Behaviour unchanged: existing runner tests
  pass; add tests that old overloads proxy and the default interface method forwards.
  depends-on: none. parallel-group: A

- [x] **T3** - Core picker. `uai-knowledge-set-picker` in
  `knowledge-set/components/knowledge-set-picker/`, mirroring `uai-context-picker`
  (`UmbFormControlMixin`, `value: string[]`, `UmbChangeEvent`, `UAI_ITEM_PICKER_MODAL`, items from the
  knowledge-set SDK/repository, name + icon + description, missing ids shown as "Missing knowledge
  set (`id`)" with remove). Export via `knowledge-set/components/index.ts` and the right public entry
  point (`.claude/memory/frontend-entry-points.md`) so add-ons import it from `@umbraco-ai/core`.
  Localised strings in `lang/en.ts`. Acceptance: `npm run build:core` green; Vitest spec if the Core
  client has a picker test pattern to follow.
  depends-on: none. parallel-group: A

- [x] **T4** - Prompt model and persistence. `AIPrompt.KnowledgeSetIds` (`IReadOnlyList<string>`,
  default `[]`); `AIPromptEntity.KnowledgeSetIds` (`string?`, max 4000) in
  `UmbracoAIPromptDbContext`; serialize in `AIPromptEntityFactory` like `ContextIds`. EF migration
  `UmbracoAIPrompt_AddKnowledgeSetIds` for SQL Server and SQLite (commands in
  `Umbraco.AI.Prompt/CLAUDE.md`). `AIPromptVersionableEntityAdapter`: snapshot, restore and compare.
  Tests: factory round-trip, versioning compare reports the change.
  depends-on: none. parallel-group: A

- [x] **T5** - Agent model and code API. `AIStandardAgentConfig.KnowledgeSetIds`
  (`IReadOnlyList<string>`, default `[]`); `AIAgentExecutionOptions.KnowledgeSetIdsOverride`
  (`IReadOnlyList<string>?`). `AIInlineAgentBuilder.WithKnowledgeSets(params string[])` (additive,
  `Build()` writes the config list) and `SetKnowledgeSets(params string[])` (replace, internal
  property for T6). XML docs mirror the context equivalents. Tests: builder `With` lands in config,
  `Set` stored, both can be combined; config serializer round-trips the field and old JSON without it
  deserializes to `[]`.
  depends-on: none. parallel-group: A

- [x] **T6** - Agent runtime. In `AIAgentService`'s shared run path (next to `AllowedToolIds` /
  `ContextIdsOverride`, ~line 1377): standard agents set `KnowledgeSetIds`; `options.KnowledgeSetIdsOverride`
  sets the override key. `BuildAgentProperties` writes the builder's `SetKnowledgeSets` list to the
  override key. Orchestrated agents set nothing. Tests: each case puts the right keys on the run.
  depends-on: T1, T5. parallel-group: B

- [x] **T7** - Prompt runtime. `AIPromptExecutionOptions.KnowledgeSetIdsOverride`. In
  `AIPromptService` (next to the `ContextIdsOverride` block, ~line 407) set `KnowledgeSetIds` from
  the prompt and the override key from options. Tests: keys set for both cases.
  depends-on: T1, T4. parallel-group: B

- [x] **T8** - Core tests feature data. `AITest.KnowledgeSetIds`, `AITestVariation.KnowledgeSetIds`
  (nullable, null = inherit), `AITestRun.KnowledgeSetIds`. Columns on `AITestEntity` and
  `AITestRunEntity` serialized like `ContextIds` in `AITestFactory` / `AITestRunFactory`; variations
  are JSON (no column). EF migration `UmbracoAI_AddTestKnowledgeSetIds` for SQL Server and SQLite.
  `AITestVersionableEntityAdapter` snapshot/restore/compare. `AITestRunner`: effective and
  per-variation knowledge set resolution with the same rules and `NullIfEmpty` handling as contexts,
  carried in the T2 record and recorded on the run. Tests mirror the existing context-resolution
  runner tests.
  depends-on: T2. parallel-group: B

- [x] **T9** - Test features pass knowledge sets. `AgentTestFeature` and `PromptTestFeature`
  implement the new `ExecuteAsync` and map every record property into the execution options,
  including `KnowledgeSetIdsOverride`. Tests: an override on the record reaches the options.
  depends-on: T2, T5, T7. parallel-group: C

- [x] **T10** - Management API. Agent: `AgentConfigModel.KnowledgeSetIds` + `AgentMapDefinition`
  both ways (null → `[]`). Prompt: request/response models + `PromptMapDefinition`. Tests: test
  request/response models get `KnowledgeSetIds` (test and variation) and the three run request
  models get `KnowledgeSetIdsOverride`; controllers build `AITestRunOverrides`. Mapping tests.
  Regenerate the Core, Agent and Prompt OpenAPI clients (`npm run generate-client`, needs the demo
  site running) and commit the generated files.
  depends-on: T4, T5, T8. parallel-group: C

- [x] **T11** - Deploy. `AIPromptArtifact.KnowledgeSetIds` (`IEnumerable<string>`, default `[]`),
  mapped in `UmbracoAIPromptServiceConnector` export and import; no dependencies. Agent Deploy: no
  code change; add a connector test that `KnowledgeSetIds` survives export/import, and a prompt
  connector test for the same plus "artifact without the field imports as `[]`".
  depends-on: T4, T5. parallel-group: C

- [x] **T12** - Agent and prompt editors. "Knowledge" property after "Contexts" on
  `agent-details-workspace-view.element.ts` (standard agents, `config.knowledgeSetIds`, same
  partial-update command as `#onContextIdsChange`) and `prompt-details-workspace-view.element.ts`
  (`knowledgeSetIds`). Add the field to `types.ts`, `type-mapper.ts` and the detail data source
  defaults in both add-ons. Localised label/description. Acceptance: `npm run build:agent` and
  `npm run build:prompt` green.
  depends-on: T3, T10. parallel-group: D

- [x] **T13** - Test editors. Knowledge picker next to each context picker on
  `test-details-workspace-view.element.ts` and `test-variation-config-editor-modal.element.ts`, with
  the same inherit wording for variations; test-run requests send `knowledgeSetIdsOverride` where
  `contextIdsOverride` is sent (`test-execution.repository.ts`). Types/mappers updated. Acceptance:
  `npm run build:core` green.
  depends-on: T3, T10. parallel-group: D

- [x] **T14** - Upgrade seed. Spike first: does `SaveAgentUnrestrictedAsync` /
  `SavePromptUnrestrictedAsync` work inside an `AsyncMigrationBase` step (EF scope, notification
  handlers, versioning)? If yes: `SeedAgentKnowledgeSets` in `UmbracoAIAgentMigrationPlan` and
  `SeedPromptKnowledgeSets` in `UmbracoAIPromptMigrationPlan`, fresh state GUIDs. If no: a one-time
  startup handler per product gated by a key-value flag. Either way: read via the unrestricted
  readers; skip orchestrated agents and items with a non-empty list; assign all installed set ids
  (snapshot); no-op with a log line when no sets are installed; save through the unrestricted save;
  log counts and ids. Record the mechanism chosen in DECISION-LOG.md. Tests: unit tests for the
  skip/assign rules; SQLite integration test that a pre-existing agent and prompt get seeded once
  and a second run changes nothing.
  depends-on: T4, T5. parallel-group: C

- [ ] **T15** - Manual check on the v19 demo site (Anthropic). Add a throwaway sample
  `[AIKnowledgeSet]` class to the demo site (not committed). Check: an agent with the set assigned
  lists it and fetches an item with `get_context_resource`; an agent without it gets no listing; a
  prompt with it assigned behaves the same; a test variation with a different knowledge set
  override records it on the run. Upgrade path: point a copy of a pre-change database at the new
  build and confirm agents and prompts are seeded once and Deploy artifacts (if Deploy is installed)
  are rewritten. Note results in BUILD-LOG.md.
  depends-on: T6, T7, T9, T11, T12, T13, T14. parallel-group: E

- [ ] **T16** - Wrap up. Full `dotnet build` + `dotnet test` for Umbraco.AI, Agent, Prompt,
  Agent.Deploy, Prompt.Deploy; `npm run build` and `npm test`. Format check on changed files only.
  Commit as a breaking feature so it reaches the v19 changelog (`feat(<scopes>)!:` with a
  `BREAKING CHANGE:` footer listing the behaviour changes from ARCHITECTURE "Behaviour changes";
  read `commitlint.config.js` for valid scopes). Update the PR description.
  depends-on: T15. parallel-group: F

## Order at a glance

```
A: T1  T2  T3  T4  T5          (independent)
B: T6(T1,T5)  T7(T1,T4)  T8(T2)
C: T9(T2,T5,T7)  T10(T4,T5,T8)  T11(T4,T5)  T14(T4,T5)
D: T12(T3,T10)  T13(T3,T10)
E: T15
F: T16
```

## Follow-ups (not tasks here)

- **UmbracoDocs:** v19 knowledge set pages (`19/ai-in-umbraco/`): opt-in, how to assign sets to
  agents and prompts, the upgrade seed, code API (`WithKnowledgeSets` / `SetKnowledgeSets`,
  execution option override), and guidance for package authors. Separate PR to the docs repo.
- **No backport.** v17 and v18 keep global knowledge sets.
