# Assign knowledge sets to agents

> **Status:** Exploration (02-12-2026). Decided: knowledge sets become opt-in (option A below),
> targeting v19. Next step: `/feature-design`.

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
- **No way to promote.** A specialist often wants its core knowledge *always* in the prompt, not
  fetched on demand. v1 has no Always path for knowledge sets because there was nowhere to attach one.

Contexts already work the way specialists need: an agent picks the contexts it uses
(`AIStandardAgentConfig.ContextIds`, read by `AgentContextResolver`). Knowledge sets should work the
same way.

The original design expected this. The archived knowledge sets design
(`docs/archive/embeddable-knowledge-sets/03-design-discussion.md`, "Enablement") deferred a control
layer, said it should mirror Contexts with a `KnowledgeSetIds` collection, and named it as the home
for the Always path.

## How it works today

```
Request ─► AIContextResolutionService
             ├─ ProfileContextResolver      profile ContextIds (+ overrides)
             ├─ ContentContextResolver      content-level contexts
             ├─ KnowledgeSetContextResolver ALL installed sets, every item, OnDemand   ◄─ global
             ├─ AdditionalResourcesContextResolver
             ├─ AgentContextResolver        agent ContextIds          (Agent add-on)
             └─ PromptContextResolver       prompt ContextIds         (Prompt add-on)
```

- `KnowledgeSetContextResolver` (`Umbraco.AI.Core/Contexts/KnowledgeSets/`) loops over the whole
  `AIKnowledgeSetCollection`. It reads nothing from the runtime context.
- Sets are code: discovered by `[AIKnowledgeSet("id", "Name")]`, no database rows. Ids are strings
  (`"umbraco-engage"`), not GUIDs. Shipped in 18.2.0.
- Item resource ids are deterministic GUIDs from set id + item key, and the resource type
  (`KnowledgeContentResourceType`) is Core-internal. Only Core can build knowledge resources.
- Agent config is stored as a JSON blob (`AIAgentEntity.Config`), so a new config field needs no
  schema migration. Versioning compares the serialized config, so a new field shows up in diffs.
- The repo ships no knowledge sets of its own. They come from other packages (Engage etc.).

### Who can actually use knowledge today

OnDemand knowledge is only useful when the model has the `get_context_resource` tool to fetch it.
That tool is a system tool, and only two places hand system tools to the model:

| Caller | Gets the fetch tool? | Knowledge usable today? |
|---|---|---|
| Agents | Yes, `AIAgentToolHelper.GetAllowedToolIds` | Yes |
| Prompts | Yes, `AIPromptService` adds `ToSystemToolFunctions` | Yes |
| Profile chats (`AIChatBuilder`, `IAIChatService`) | No, unless the caller adds it | No. The items are listed but can't be fetched |

So the real consumers are **agents and prompts**. Profile chats only receive a listing they can't
use; dropping knowledge there loses nothing.

## Decision: opt-in (option A)

If knowledge sets were designed today as something you attach, nothing would reach an agent until
someone assigns it. Every other agent setting already works that way: an empty `ContextIds` means no
contexts, an empty `AllowedToolIds` means no tools beyond the allowed scopes, guardrails are assigned
explicitly. Global-by-default only existed because v1 had nowhere to attach a set.

So from v19, **a knowledge set reaches an agent or prompt only if it is assigned there.** An empty
list means no knowledge. A newly installed package's knowledge shows up only where an admin assigns
it. This is a behaviour change for package authors ("install it and it's available" no longer holds)
and ships in the v19 major.

Rejected:

- **B. All by default, agent can restrict.** Back-compatible, but keeps the stopgap as the default
  forever and needs a mode flag because an empty list can't mean "none".
- **C. Package author declares Global or Assignable.** Puts the decision with the author instead of
  the site owner, and leaves global noise as the default for most sets.

## The direction

1. **Config.** Add `KnowledgeSetIds` (`IReadOnlyList<string>`) to `AIStandardAgentConfig` and
   `AIPrompt`. Expose them on the Management API models and map them.
2. **Core resolver reads a runtime-context key.** Keep knowledge resolution in Core (only Core can
   build knowledge resources). `KnowledgeSetContextResolver` reads a new key, e.g.
   `Constants.ContextKeys.KnowledgeSetIds`, and emits only those sets. **Key absent → nothing.** The
   Agent and Prompt add-ons put their entity's list on the runtime context where they already set
   `AgentId` / `PromptId` and `ContextIdsOverride`. Profiles could adopt the same key later.
3. **Backoffice.** A `uai-knowledge-set-picker` in Core (exported through the barrel, like
   `uai-context-picker`) built on the existing knowledge-set collection repository. A "Knowledge"
   property on the agent and prompt editors, next to "Contexts".
4. **Code paths.** `AIInlineAgentBuilder.WithKnowledgeSets(...)` and a `KnowledgeSetIdsOverride` on
   `AIAgentExecutionOptions` / `AIPromptExecutionOptions`, matching the context equivalents.
5. **Missing sets.** An assigned set whose package was removed is skipped at run time and shown as
   missing in the picker. Deploy adds no artifact dependency (sets are code, not artifacts).

Orchestrated agents have no standard config and are out of scope.

## Existing installs

On upgrade, agents and prompts have no `KnowledgeSetIds`, so under opt-in they'd silently lose all
knowledge. Nobody would get an error; answers would just get worse. Options:

| Option | How | Verdict |
|---|---|---|
| **1. Seed once on upgrade** | A package migration assigns every currently installed set to every existing standard agent and prompt. | **Recommended.** Nothing changes for existing setups, and from then on the model is plain opt-in with one meaning for an empty list. |
| 2. Do nothing, document it | Upgrade notes tell admins to assign sets. | Rejected. The failure is silent, so many sites won't notice. |
| 3. "Unset means all" | Treat a missing field as "all sets" and an empty list as "none", until the entity is next saved. | Rejected. Keeps global behaviour alive in a hidden third state forever. Agents built in code (inline agents, API) would also default to "all", which is the opposite of opt-in. |

### How the seed should run

- **A package migration step** in `UmbracoAIAgentMigrationPlan` (and the Prompt plan), like
  `GrantAIAgentPermissions`. It runs once per site, takes `AIKnowledgeSetCollection` from DI for the
  set ids, and skips orchestrated agents and entities that already have a list.
- **Save through the service, not raw SQL.** This is the important one. Deploy rebuilds agent config
  wholesale from its artifact (`UmbracoAIAgentServiceConnector`, `JsonSerializer.Deserialize`), so a
  missing `KnowledgeSetIds` comes back as an empty list. If the seed bypassed the service, Deploy's
  artifact files on the development environment wouldn't change, and the next deployment to live
  would overwrite live's seeded list with an empty one, removing its knowledge. Saving through the
  agent/prompt service fires `AIAgentSavedNotification`, so
  `AIAgentSavedDeployRefresherNotificationAsyncHandler` rewrites the artifact and every environment
  stays in step. It also leaves a version entry, which shows admins what changed and why.
- **A snapshot.** Like the permission grant, the step seeds the sets installed at upgrade time and is
  never re-run. A package installed afterwards is opt-in, which is the point.
- **Log what it did** (agents/prompts touched, set ids assigned) so support can explain the change.

To check in design: that services are safe to call from an `AsyncMigrationBase` step at this point in
startup (Umbraco's own package migrations do it, but the agent service has notification handlers and
versioning). If not, run the seed from a one-time `UmbracoApplicationStartingNotification` handler
gated by a key-value flag instead.

## Open questions

1. **Always injection.** Should an assignment carry an injection mode (OnDemand / Always), so a
   specialist can have its core knowledge in the system prompt? Big sets inflate every request, so
   this is probably per assignment, not per agent. Could ship after the opt-in change.
2. **Overrides.** When a caller passes `ContextIdsOverride` (tests, inline builder `SetContexts`),
   should knowledge sets follow? Probably a separate `KnowledgeSetIdsOverride`, so the two don't
   tangle.
3. **Picker permissions.** Agent and prompt editors need to read the set list. Check that reading sets
   isn't gated behind `ManageKnowledgeSets`; follow whatever the context picker does.
4. **Tests feature.** Test variations can override contexts. Should they override knowledge sets too,
   so you can compare an agent with and without a set?
5. **Package author guidance.** Update the knowledge set docs: installing a package no longer enables
   its knowledge. Authors who want it on by default could ship their own agent with the set assigned.
6. **v17.** Not ported. This is a v19 behaviour change; v17 and v18 keep global sets.

## Where the change lands

| Area | Files |
|---|---|
| Core resolver + key | `Umbraco.AI.Core/Contexts/KnowledgeSets/KnowledgeSetContextResolver.cs`, `Umbraco.AI.Core/Constants.cs` |
| Core picker | `Umbraco.AI.Web.StaticAssets/Client/src/knowledge-set/components/` (new picker), barrel export |
| Agent config | `Umbraco.AI.Agent.Core/Agents/AIStandardAgentConfig.cs`, `AIAgentExecutionOptions.cs`, `InlineAgents/AIInlineAgentBuilder.cs` |
| Agent runtime | `Umbraco.AI.Agent.Core/Agents/AIAgentService.cs` (set the key) |
| Agent API + UI | `Umbraco.AI.Agent.Web/.../AgentConfigModel.cs`, `AgentMapDefinition.cs`; `Client/src/agent/` |
| Agent seed | `Umbraco.AI.Agent.Core/Migrations/` (new step + plan entry) |
| Prompt | `AIPrompt.cs` + entity column (prompts are not a JSON blob, so this one needs an EF migration), `AIPromptService.cs`, API model/mapping, prompt editor, seed step |
| Tests | `KnowledgeSetContextResolverTests` (key absent = nothing, filtered), agent/prompt service tests, seed step tests |
