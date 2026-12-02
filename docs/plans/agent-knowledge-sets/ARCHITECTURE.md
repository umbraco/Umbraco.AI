# Assignable knowledge sets: architecture

> **Status:** Design draft (02-12-2026), based on `v19/dev`. Follows [BRIEF.md](BRIEF.md) and
> [DECISION-LOG.md](DECISION-LOG.md). Next step: `/feature-plan`.

## Summary

Knowledge sets stop being global. An agent or prompt lists the sets it uses (`KnowledgeSetIds`), the
run puts the effective list on the runtime context, and `KnowledgeSetContextResolver` emits only
those sets. Nothing listed means no knowledge. Callers can replace the list per run, the inline agent
builder can add to or replace it, and the Tests feature can vary it. On upgrade, every existing
standard agent and prompt is given every installed set once, so nothing changes until an admin
narrows it.

Content stays OnDemand, item GUIDs don't change, and the read-only knowledge set section is untouched.

## Runtime flow

```
Agent run (AIAgentService)                      Prompt run (AIPromptService)
  config.KnowledgeSetIds ─┐                       prompt.KnowledgeSetIds ─┐
  options / SetKnowledgeSets override ─┤          options override ───────┤
                                       ▼                                  ▼
                       runtime context:  Umbraco.AI.KnowledgeSetIds          (entity list)
                                         Umbraco.AI.KnowledgeSetIdsOverride  (replace, optional)
                                       │
                                       ▼
            KnowledgeSetContextResolver: ids = override ?? entity list ?? (nothing)
              for each id → AIKnowledgeSetCollection.GetById(id)  (missing → skip + debug log)
              → items → OnDemand resources (unchanged shape and GUIDs)
```

Only one source applies per run (an agent *or* a prompt), so the resolver needs no precedence rules
beyond "override replaces the entity list".

### Keys (`Umbraco.AI.Core/Constants.cs`, `ContextKeys`)

| Key | Type | Set by | Meaning |
|---|---|---|---|
| `KnowledgeSetIds` = `"Umbraco.AI.KnowledgeSetIds"` | `IReadOnlyList<string>` | Agent and prompt services | The entity's configured sets |
| `KnowledgeSetIdsOverride` = `"Umbraco.AI.KnowledgeSetIdsOverride"` | `IReadOnlyList<string>` | Services, from execution options / `SetKnowledgeSets` | Replaces the entity's list for this run. Empty list = no knowledge |

Two keys, not one pre-merged key, so the shape matches `ContextIdsOverride` and the resolver (not
each caller) owns the "override wins" rule. Unlike contexts there is no `AdditionalKnowledgeSetIds`:
its only users would be the left-out surfaces (Workspace, profiles), and the inline builder's
additive path writes to the agent config instead (see below).

### Resolver (`Umbraco.AI.Core/Contexts/KnowledgeSets/KnowledgeSetContextResolver.cs`)

- Inject `IAIRuntimeContextAccessor` alongside `AIKnowledgeSetCollection`.
- `ids = context.GetValue<IReadOnlyList<string>>(KnowledgeSetIdsOverride) ?? context.GetValue<…>(KnowledgeSetIds)`.
  `null` → `AIContextResolverResult.Empty`. **This is the behaviour change.**
- Distinct ids, case-insensitive (set ids are matched with `OrdinalIgnoreCase` by `GetById`), in the
  order given, so the prompt listing follows the editor's order.
- Unknown id (package removed) → skip, debug log. Not an error: Deploy can move an agent to a site
  without the package.
- Everything after that (item mapping, `CreateResourceId`, `KnowledgeContentRef`, OnDemand) is as
  today. Item GUIDs are unchanged, so `get_context_resource` calls in stored conversations still
  resolve.
- Source attribution: `AIContextResolverSource(entityName, set.Name)`. The entity name isn't on the
  runtime context today; leave it `null` (as now) unless planning finds a cheap way to pass it.
- Resolver order in `UmbracoBuilderExtensions` is unchanged.

## Agents (`Umbraco.AI.Agent`)

### Model

`AIStandardAgentConfig.KnowledgeSetIds : IReadOnlyList<string> = []`, next to `ContextIds`.

Agent config is a JSON column (`AIAgentEntity.Config`, `AIAgentConfigSerializer`), so **no EF
migration**. Old rows deserialize with an empty list, which the seed then fills. Versioning compares
the serialized config blob (`AIAgentVersionableEntityAdapter.CompareVersions`), so changes show in
version history with no adapter change. Check that the diff output names the field readably.

### Runtime (`AIAgentService.cs`)

In the shared run path where `AllowedToolIds` and `ContextIdsOverride` are added (around line 1377):

```csharp
if (agent.GetStandardConfig() is { } standard)
    additionalProperties[CoreConstants.ContextKeys.KnowledgeSetIds] = standard.KnowledgeSetIds;

if (options.KnowledgeSetIdsOverride is not null)
    additionalProperties[CoreConstants.ContextKeys.KnowledgeSetIdsOverride] = options.KnowledgeSetIdsOverride;
```

Inline agents use the same path, so they need nothing extra there. Orchestrated agents set no key and
get no knowledge (today they get everything; they have no standard config to configure).

### Execution options

`AIAgentExecutionOptions.KnowledgeSetIdsOverride : IReadOnlyList<string>?`. `null` = use the agent's
list; a list (including empty) replaces it. Same doc-comment shape as `ContextIdsOverride`.

### Inline agent builder (`AIInlineAgentBuilder.cs`)

Mirror `WithContexts` / `SetContexts`, minus the alias overloads (set ids already are aliases):

- `WithKnowledgeSets(params string[] knowledgeSetIds)` — additive. Accumulates into a list that
  `Build()` writes to `AIStandardAgentConfig.KnowledgeSetIds`, exactly as `WithContexts` writes
  `ContextIds` (line ~433).
- `SetKnowledgeSets(params string[] knowledgeSetIds)` — replace. Stored on the builder;
  `BuildAgentProperties` writes it to `KnowledgeSetIdsOverride`. Empty array = no knowledge.

An inline agent built with neither gets no knowledge. That's a behaviour change for code-built
agents that relied on global sets; it goes in the docs with the rest.

### Management API

- `AgentConfigModel.KnowledgeSetIds : List<string>?`; map both ways in `AgentMapDefinition`
  (lines ~160 and ~183, next to `ContextIds`). Request `null` → `[]`.
- Regenerate the agent OpenAPI client.

### Deploy (`Umbraco.AI.Agent.Deploy`)

Config travels as JSON, so the field round-trips with no artifact change. **No dependencies** are
added for knowledge sets (they are code, not artifacts). Add a connector test that an agent with
`KnowledgeSetIds` survives export/import.

## Prompts (`Umbraco.AI.Prompt`)

### Model and persistence

- `AIPrompt.KnowledgeSetIds : IReadOnlyList<string> = []`.
- `AIPromptEntity.KnowledgeSetIds : string?`, `HasMaxLength(4000)`, serialized like `ContextIds` in
  `AIPromptEntityFactory` (same helper style, string list instead of GUIDs).
- **EF migration** `UmbracoAIPrompt_AddKnowledgeSetIds` for SQL Server and SQLite (nullable column,
  no data change; the seed fills it).
- `AIPromptVersionableEntityAdapter`: add the field to the snapshot (line ~44), restore (~126) and
  `CompareVersions` (~180), mirroring `ContextIds`.

### Runtime (`AIPromptService.cs`)

Next to the `ContextIdsOverride` block (line ~407):

```csharp
runtimeContext.SetValue(CoreConstants.ContextKeys.KnowledgeSetIds, prompt.KnowledgeSetIds);
if (options.KnowledgeSetIdsOverride is not null)
    runtimeContext.SetValue(CoreConstants.ContextKeys.KnowledgeSetIdsOverride, options.KnowledgeSetIdsOverride);
```

`AIPromptExecutionOptions.KnowledgeSetIdsOverride : IReadOnlyList<string>?`, same semantics as the
agent one.

### Management API

Prompt request/response models get `KnowledgeSetIds`; map in `PromptMapDefinition` (lines ~57, ~79).
Regenerate the prompt OpenAPI client.

### Deploy (`Umbraco.AI.Prompt.Deploy`)

Unlike agents, prompt artifacts have explicit properties. Add
`AIPromptArtifact.KnowledgeSetIds : IEnumerable<string> = []` and map it in
`UmbracoAIPromptServiceConnector` (export ~141, import ~206). An artifact from before the change
imports as `[]`; see the seed section for why that's safe. No dependencies.

## Tests feature (`Umbraco.AI.Core/Tests`)

Mirror every context field:

| Context field | Knowledge set field |
|---|---|
| `AITest.ContextIds` (empty = no override) | `AITest.KnowledgeSetIds : IReadOnlyList<string>` |
| `AITestVariation.ContextIds` (null = inherit) | `AITestVariation.KnowledgeSetIds : IReadOnlyList<string>?` |
| `AITestRun.ContextIds` (what the run used) | `AITestRun.KnowledgeSetIds` |
| Run request `ContextIdsOverride` (single, batch, by tags) | `KnowledgeSetIdsOverride` on the same three models |
| `AITestRunner` effective / per-variation resolution | Same rules, same `NullIfEmpty` handling |

Storage: `AITestEntity.ContextIds` and `AITestRunEntity.ContextIds` are comma-separated string
columns (`AITestFactory`, `AITestRunFactory`), so add `KnowledgeSetIds` columns the same way, with an
EF migration `UmbracoAI_AddTestKnowledgeSetIds` for SQL Server and SQLite. Variations are stored as
JSON, so `AITestVariation.KnowledgeSetIds` needs no column. `AITestVersionableEntityAdapter` gets the
field in snapshot, restore and compare, like `ContextIds`.

### Public API change

The override travels through public, positional signatures:

- `IAITestFeature.ExecuteAsync(test, runNumber, profileIdOverride, contextIdsOverride, guardrailIdsOverride, ct)`
  — an extension point that third parties implement.
- `IAITestRunner.ExecuteTestAsync(...)`, `IAITestService.RunTestAsync / RunTestBatchAsync / RunTestsByTagsAsync(...)`
  — optional parameters, so adding one is binary-breaking.

Per "Public API Backwards Compatibility", don't change these in place. **Decided (02-12-2026):**
an overrides record, so future overrides never need another signature change.

1. Add `AITestRunOverrides` in `Umbraco.AI.Core/Tests`:

   ```csharp
   public sealed record AITestRunOverrides
   {
       public Guid? ProfileId { get; init; }
       public IReadOnlyList<Guid>? ContextIds { get; init; }
       public IReadOnlyList<Guid>? GuardrailIds { get; init; }
       public IReadOnlyList<string>? KnowledgeSetIds { get; init; }

       public static AITestRunOverrides None { get; } = new();
   }
   ```

   **Init-only properties, not a positional record.** Adding a property later is then
   non-breaking; adding a constructor parameter to a positional record would break callers again.
   Every property is nullable: `null` = no override, a list (including empty) = replace, matching
   the existing `*Override` semantics.
2. Add new overloads taking `AITestRunOverrides` on `IAITestRunner.ExecuteTestAsync` and
   `IAITestService.RunTestAsync` / `RunTestBatchAsync` / `RunTestsByTagsAsync`. The old ones build a
   record from their parameters and proxy to the new ones, marked
   `[Obsolete("Use the overload taking AITestRunOverrides instead. Will be removed in v20.")]`
   (18 is the highest stable release; v19 is still pre-release, so it doesn't count. Re-check the
   rule at build time).
3. `IAITestFeature`: add `ExecuteAsync(AITest test, int runNumber, AITestRunOverrides overrides, CancellationToken)`
   as a default interface method that forwards to the old one (dropping knowledge sets), so existing
   third-party features still compile and run. Obsolete the old one the same way.
   `AITestFeatureBase` makes the new one virtual and its old abstract one proxy-compatible;
   `AgentTestFeature` and `PromptTestFeature` implement the new one and pass every override,
   including `KnowledgeSetIdsOverride`, into the execution options.
4. Internals (`AITestRunner.ExecuteRunsAsync`, per-variation resolution) pass the record instead of
   separate parameters.
5. The Management API request models keep their flat `*Override` properties (adding
   `KnowledgeSetIdsOverride`); controllers build the record.

## Backoffice

### Picker (Core)

`uai-knowledge-set-picker` in `knowledge-set/components/knowledge-set-picker/`, modelled on
`uai-context-picker`:

- `UmbFormControlMixin`, `value: string[]`, `UmbChangeEvent` on change, `multiple`.
- Opens `UAI_ITEM_PICKER_MODAL` with items from the knowledge-set collection repository / SDK.
- Shows name, icon and description; an id that no longer resolves shows as "Missing knowledge set
  (`id`)" with a remove action.
- Exported through `knowledge-set/components/index.ts` and the public barrel (see
  `.claude/memory/frontend-entry-points.md` for which entry point), so Agent and Prompt import it
  from `@umbraco-ai/core`.
- Reads only need `SectionAccessAI` (decided); no permission work.

### Editors

| Editor | Change |
|---|---|
| Agent details (`agent-details-workspace-view.element.ts`) | "Knowledge" property after "Contexts", `config.knowledgeSetIds`, same partial-update command pattern as `#onContextIdsChange`. Standard agents only. |
| Prompt details (`prompt-details-workspace-view.element.ts`) | "Knowledge" property after "Contexts", `knowledgeSetIds`. |
| Test details, test variation modal | Knowledge picker next to each context picker, same inherit wording. |
| Type mappers / models | `knowledgeSetIds` added in Agent, Prompt and Core test `types.ts` / `type-mapper.ts`; empty defaults in the detail data sources. |

Labels and descriptions go in the localisation files (`lang/en.ts`), e.g. "Knowledge" / "Knowledge
sets this agent can look up when answering".

## Upgrade seed

One migration step each in `UmbracoAIAgentMigrationPlan` and `UmbracoAIPromptMigrationPlan`
(Agent.Core / Prompt.Core `Migrations/`), named e.g. `SeedAgentKnowledgeSets` /
`SeedPromptKnowledgeSets`, appended with fresh state GUIDs.

```
installed = AIKnowledgeSetCollection ids              (snapshot at upgrade time)
if installed is empty → log and return
for each agent in GetAgentsUnrestrictedAsync():
    skip if not standard, or KnowledgeSetIds already non-empty
    config.KnowledgeSetIds = installed
    SaveAgentUnrestrictedAsync(agent)                  (same for prompts)
log count of agents/prompts updated and the set ids
```

- **Unrestricted read and save** (internal `IAIAgentUnrestrictedReader` / unrestricted save, and the
  prompt equivalents): sees every item regardless of user group limits, skips the user-group change
  rule (as a Deploy import does), and needs no signed-in user.
- **Through the service on purpose:** fires the saved notifications, so Deploy's refresher rewrites
  each artifact on disk. Without that, an artifact written before the upgrade (no field, imports as
  `[]`) could later be deployed over a seeded site and wipe its knowledge.
- Creates a version entry per item, which is how admins see why their agents changed.
- **Precedent:** `AddAISectionToAdminGroup` already uses a CMS service inside a migration step.
  Confirm the agent/prompt services (EF scope inside a CMS migration scope, notification handlers)
  behave there; if not, fall back to a one-time startup handler gated by a key-value flag.
- Never re-run. A set installed later is opt-in.
- Multi-environment Deploy sites: each environment seeds on its own upgrade. With the same packages
  installed they reach the same lists, and the rewritten artifacts agree.

## Behaviour changes (for the docs and changelog)

Commit as `feat(core,agent,prompt)!:` (or a `BREAKING CHANGE:` footer) so it lands in the v19 changelog.

1. Installing a package no longer makes its knowledge available anywhere.
2. Existing agents and prompts were given every installed set on upgrade.
3. Plain chats (`AIChatBuilder`, `IAIChatService`), orchestrated agents, and inline agents built
   without `WithKnowledgeSets` no longer receive knowledge listings.
4. Package authors who want knowledge on by default can ship an agent with the set assigned.

UmbracoDocs: the v19 knowledge set pages (`19/ai-in-umbraco/`), as a separate docs PR.

## Testing

| Area | Tests |
|---|---|
| Resolver | No key → empty. Entity list → only those sets. Override replaces entity list; empty override → empty. Unknown id skipped. Duplicates/case collapsed. GUIDs unchanged. |
| Agent service | Standard agent sets the key; orchestrated doesn't; options override sets the override key; inline `With`/`Set` land in config / override. |
| Prompt service | Key from prompt; override from options. |
| Prompt persistence | Factory round-trip; versioning snapshot/restore/compare include the field. |
| Tests feature | Effective and per-variation resolution mirrors contexts; old overloads proxy; default interface method forwards. |
| Deploy | Agent config and prompt artifact round-trip `KnowledgeSetIds`. |
| Seed | Fills empty standard agents/prompts, skips orchestrated and already-set, no-op with no sets installed, saves through the service. Integration test on SQLite. |
| Frontend | Picker renders, picks, shows missing ids (Vitest where Core client tests exist). |
| Manual | Demo site with a sample set: assigned agent lists and fetches it; unassigned agent doesn't; upgrade from a v18 DB seeds. |

## Decisions to confirm in planning

1. Seed via migration step vs. startup handler, after checking services inside a migration scope.
2. Whether to pass the agent/prompt name into the resolver for source attribution.
