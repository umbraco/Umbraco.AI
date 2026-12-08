# Assignable knowledge sets

> **Status:** Exploration done (02-12-2026). Decided: knowledge sets become opt-in (option A below),
> attach to agents and prompts only, matching contexts there, and stay OnDemand. Targeting v19.
> No open questions. Design: [ARCHITECTURE.md](ARCHITECTURE.md).
> Next step: `/feature-design`.

## The problem

Knowledge sets are global. Every installed set reaches every chat request: profile chats, prompts and
every agent. Nobody can say "this agent knows about Engage, that one doesn't".

That gets in the way of specialist agents:

- **Noise.** Each item of each set is listed by name and description in the system prompt of every
  request (`AIContextProcessor`, the OnDemand block). An SEO agent is told about Engage goals, Forms
  workflows and whatever else is installed. More sets mean more tokens and more chances the model
  picks the wrong source.
- **No focus.** A "Commerce support" agent can't be limited to Commerce knowledge, so its answers can
  drift into other products.

Contexts already work the way specialists need: they're attached where they apply and nowhere else.
Knowledge sets should work the same way.

The original design expected this. The archived knowledge sets design
(`docs/archive/embeddable-knowledge-sets/03-design-discussion.md`, "Enablement") deferred a control
layer and said it should mirror Contexts with a `KnowledgeSetIds` collection. It also named that layer
as a possible home for an Always path; we decided against that (see Resolved questions).

## How it works today

```
Request ─► AIContextResolutionService
             ├─ ProfileContextResolver      profile ContextIds (+ override / additional ids)
             ├─ ContentContextResolver      nearest Uai.ContextPicker property on the node
             ├─ KnowledgeSetContextResolver ALL installed sets, every item, OnDemand   ◄─ global
             ├─ AdditionalResourcesContextResolver
             ├─ AgentContextResolver        agent ContextIds          (Agent add-on)
             └─ PromptContextResolver       prompt ContextIds         (Prompt add-on)
```

- `KnowledgeSetContextResolver` (`Umbraco.AI.Core/Contexts/KnowledgeSets/`) loops over the whole
  `AIKnowledgeSetCollection`. It reads nothing from the runtime context.
- Sets are code: discovered by `[AIKnowledgeSet("id", "Name")]`, no database rows. Ids are strings
  (`"umbraco-engage"`), not GUIDs, so they double as aliases. Shipped in 18.2.0.
- Item resource ids are deterministic GUIDs from set id + item key, and the resource type
  (`KnowledgeContentResourceType`) is Core-internal. Only Core can build knowledge resources.
- The repo ships no knowledge sets of its own. They come from other packages (Engage etc.).

### Who can actually use knowledge today

OnDemand knowledge is only useful when the model has the `get_context_resource` tool to fetch it.
That tool is a system tool, and only agents (`AIAgentToolHelper`) and prompts (`AIPromptService`,
`ToSystemToolFunctions`) hand system tools to the model. A plain profile chat (`AIChatBuilder`,
`IAIChatService`) sees the listing but can't fetch anything.

## Decision: opt-in (option A)

If knowledge sets were designed today as something you attach, nothing would get them until someone
assigns them. Every other setting already works that way: an empty `ContextIds` means no contexts, an
empty `AllowedToolIds` means no tools beyond the allowed scopes, guardrails are assigned explicitly.
Global-by-default only existed because v1 had nowhere to attach a set.

So from v19, **a knowledge set reaches a run only if it is assigned to the agent or prompt being
run** (or passed in by the caller from code). Nothing assigned means no knowledge. A newly installed package's knowledge shows
up only where an admin assigns it. This is a behaviour change for package authors ("install it and
it's available" no longer holds) and ships in the v19 major.

Rejected:

- **B. All by default, agent can restrict.** Back-compatible, but keeps the stopgap as the default
  forever and needs a mode flag because an empty list can't mean "none".
- **C. Package author declares Global or Assignable.** Puts the decision with the author instead of
  the site owner, and leaves global noise as the default for most sets.

## Decision: agents and prompts only

Knowledge sets belong to **the thing doing the work**: an agent or a prompt. Contexts can be layered
on from anywhere (profile, content node, Workspace project or conversation), but knowledge sets are
not. Every one of those layers adds on top of whatever agent runs, so each would let something
outside the agent push knowledge into a specialist, which is what opt-in exists to stop.

Where knowledge sets *do* appear, they match contexts exactly: same names (`ContextIds` →
`KnowledgeSetIds`), same shapes, same override and inherit rules.

| Where contexts appear | Knowledge sets? | Why |
|---|---|---|
| Agent (`AIStandardAgentConfig.ContextIds`, picker) | **Yes:** `KnowledgeSetIds` + picker | The specialist itself |
| Prompt (`AIPrompt.ContextIds`, picker) | **Yes:** `KnowledgeSetIds` + picker (new column) | Prompts can fetch knowledge today |
| Execution options (`ContextIdsOverride`) | **Yes:** `KnowledgeSetIdsOverride` on `AIAgentExecutionOptions` / `AIPromptExecutionOptions` | Callers running an agent or prompt from code |
| Inline agent builder (`WithContexts` / `SetContexts`) | **Yes:** `WithKnowledgeSets` / `SetKnowledgeSets` on `AIInlineAgentBuilder` (one overload: set ids are already aliases) | Agents built in code |
| Tests (`AITest.ContextIds`, `AITestVariation.ContextIds` with null = inherit, `AITestRun.ContextIds`, run request `ContextIdsOverride`, pickers) | **Yes:** the same fields and pickers, same inherit rule | Compare an agent or prompt with and without a set |
| Inline chat builder (`AIChatBuilder`) | No | A plain chat never gets the `get_context_resource` tool, so knowledge could be listed but not fetched |
| Profile (`AIChatProfileSettings.ContextIds`) | No | Many agents share one profile, so it would be near-global again |
| Content node (`Uai.ContextPicker` property) | No | Adds on top of any agent from outside it |
| Copilot Workspace project / conversation | No | User-owned layers added on top of the agent; editors would override the admin's choice of specialist |
| Deploy dependencies | No | Sets are code, not artifacts. The ids still travel in the agent/prompt artifact JSON |

Any of the "No" rows can be added later without breaking anything, if a real need shows up. One
catch for content: the knowledge set read endpoints need `SectionAccessAI`, and content editors
often don't have the AI section. A content property editor would need read access widened (follow
what the `Uai.ContextPicker` property editor does for contexts).

### How resolution changes

Only one source applies per run (an agent *or* a prompt), so there is no precedence to work out
between resolvers. Keep the single Core resolver:

- The agent and prompt services put the **effective** list on the runtime context under one new key
  (e.g. `Constants.ContextKeys.KnowledgeSetIds`): the execution override if given, otherwise the
  entity's `KnowledgeSetIds`, plus any inline `WithKnowledgeSets` ids. `SetKnowledgeSets` replaces
  the list, as `SetContexts` does.
- `KnowledgeSetContextResolver` emits only those sets. **Key absent → nothing.** Item GUIDs and the
  internal resource type are unchanged.
- An assigned set whose package was removed is skipped at run time and shown as missing in pickers.

Orchestrated agents have no standard config and are out of scope.

## Existing installs

On upgrade nothing has `KnowledgeSetIds`, so under opt-in every site would silently lose all
knowledge. Nobody would get an error; answers would just get worse. Options:

| Option | How | Verdict |
|---|---|---|
| **1. Seed once on upgrade** | A package migration assigns every currently installed set to every existing standard agent and prompt. | **Recommended.** Nothing changes for existing setups, and from then on the model is plain opt-in with one meaning for an empty list. |
| 2. Do nothing, document it | Upgrade notes tell admins to assign sets. | Rejected. The failure is silent, so many sites won't notice. |
| 3. "Unset means all" | Treat a missing field as "all sets" and an empty list as "none", until the entity is next saved. | Rejected. Keeps global behaviour alive in a hidden third state forever. Agents built in code would also default to "all", the opposite of opt-in. |

Agents and prompts are the only places sets attach, and the only callers that could use knowledge
before (they have the fetch tool). Tests start empty, so they inherit from the agent or prompt.

### How the seed should run

- **A package migration step** in `UmbracoAIAgentMigrationPlan` and `UmbracoAIPromptMigrationPlan`,
  like `GrantAIAgentPermissions`. It runs once per site, takes `AIKnowledgeSetCollection` from DI for
  the set ids, and skips orchestrated agents and entities that already have a list.
- **Save through the service, not raw SQL.** Deploy rebuilds agent config wholesale from its artifact
  (`UmbracoAIAgentServiceConnector`, `JsonSerializer.Deserialize`), so a missing `KnowledgeSetIds`
  comes back as an empty list. If the seed bypassed the service, Deploy's artifact files on the
  development environment wouldn't change, and the next deployment to live would overwrite live's
  seeded list with an empty one. Saving through the service fires `AIAgentSavedNotification`, so
  `AIAgentSavedDeployRefresherNotificationAsyncHandler` rewrites the artifact and every environment
  stays in step. It also leaves a version entry showing admins what changed.
- **A snapshot.** The step seeds the sets installed at upgrade time and is never re-run. A package
  installed afterwards is opt-in, which is the point.
- **Log what it did** (entities touched, set ids assigned) so support can explain the change.

To check in design: that services are safe to call from an `AsyncMigrationBase` step at this point in
startup. If not, run the seed from a one-time `UmbracoApplicationStartingNotification` handler gated
by a key-value flag instead.

## Resolved questions

1. **Always injection: no.** Assigned knowledge stays OnDemand. The item listing goes in the
   system prompt and the model fetches content with `get_context_resource`, as today. Specialists
   that need text always in the prompt use a context for it.
2. **Picker permissions: pickers can read.** The knowledge set list and detail endpoints already need
   only `SectionAccessAI`, not `ManageKnowledgeSets`, so agent, prompt and test editors can use the
   picker with no permission change. This only holds because every picker in scope lives in the AI section; a
   content picker would need wider read access (see the table above).
3. **Package author guidance: docs.** The knowledge set docs in UmbracoDocs (`19/ai-in-umbraco/`)
   explain that installing a package no longer enables its knowledge, how to assign a set to an agent
   or prompt, and that existing agents and prompts were seeded on upgrade. Authors who want knowledge
   on by default can ship their own agent with the set assigned.
4. **v17/v18: not ported.** This is a v19 behaviour change; v17 and v18 keep global sets.

## Where the change lands

| Area | Files |
|---|---|
| Core resolver + key | `Umbraco.AI.Core/Contexts/KnowledgeSets/KnowledgeSetContextResolver.cs` (read the key; absent = nothing), `Umbraco.AI.Core/Constants.cs` |
| Core tests feature | `Tests/AITest.cs`, `AITestVariation.cs`, `AITestRun.cs`, `AITestRunner.cs`, `IAITestService.cs`, test-run request models, test and variation editors |
| Core UI | new `uai-knowledge-set-picker` (barrel export) |
| Agent | `AIStandardAgentConfig.cs`, `AIAgentExecutionOptions.cs`, `AIInlineAgentBuilder.cs`, `AIAgentService.cs` (set the key), agent test feature, API model/mapping, agent editor, seed step |
| Prompt | `AIPrompt.cs` + entity column (EF migration), `AIPromptExecutionOptions.cs`, `AIPromptService.cs` (set the key), `PromptTestFeature.cs`, API model/mapping, prompt editor, seed step |
| Tests | resolver (key absent / filtered), agent and prompt services (override vs entity list, inline With/Set), seed step |

No changes to profiles, content or Copilot Workspace. Deploy: agent config round-trips as JSON, but
the prompt artifact needs a `KnowledgeSetIds` property. Tests and test runs need a Core EF
migration. See [ARCHITECTURE.md](ARCHITECTURE.md) for the full design.
