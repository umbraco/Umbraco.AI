# Assign knowledge sets to agents

> **Status:** Exploration only (02-12-2026). Nothing decided. Next step: `/feature-design` once the
> open questions below are settled.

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
for the Always path. The v1 resolver was built to make that change additive.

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
  (`"umbraco-engage"`), not GUIDs.
- Item resource ids are deterministic GUIDs from set id + item key, and the resource type
  (`KnowledgeContentResourceType`) is Core-internal. Only Core can build knowledge resources.
- Agent config is stored as a JSON blob (`AIAgentEntity.Config`), so a new config field needs no
  migration. Versioning compares the serialized config, so a new field shows up in version diffs.
- The repo ships no knowledge sets of its own. They come from other packages (Engage etc.), which
  already rely on "install it and it works".

## The direction

Let a standard agent choose its knowledge sets, the same way it chooses contexts.

1. **Agent config.** Add `KnowledgeSetIds` (`IReadOnlyList<string>`) to `AIStandardAgentConfig`, plus
   whatever mode the scope question below needs. Expose it on `AgentConfigModel` and map it.
2. **Core resolver reads a runtime-context key.** Keep knowledge resolution in Core (only Core can
   build knowledge resources). `KnowledgeSetContextResolver` reads a new key, e.g.
   `Constants.ContextKeys.KnowledgeSetIds`. Key set → emit only those sets. Key absent → today's
   behaviour. The Agent add-on puts the agent's list on the runtime context where it already sets
   `AgentId` and `ContextIdsOverride` (`AIAgentService`). This mirrors the `ContextIdsOverride`
   pattern and leaves the door open for profiles and prompts later.
3. **Backoffice.** A `uai-knowledge-set-picker` in Core (exported through the barrel, like
   `uai-context-picker`) built on the existing knowledge-set collection repository. A "Knowledge"
   property on the agent details view, next to "Contexts".
4. **Code paths.** `AIInlineAgentBuilder.WithKnowledgeSets(...)` and a `KnowledgeSetIdsOverride` on
   `AIAgentExecutionOptions`, matching the context equivalents.
5. **Missing sets.** An assigned set whose package was removed is skipped at run time, and shown as
   missing in the picker. Deploy adds no dependency (sets are code, not artifacts), so an agent
   deployed to a site without the package keeps working.

Orchestrated agents have no standard config and are out of scope.

## The big question: what happens to agents that pick nothing?

Today every agent sees every set. Packages that ship knowledge count on that. The choice here decides
whether this is a breaking change.

| Option | How it behaves | Trade-off |
|---|---|---|
| **A. Opt-in only** | A set reaches an agent only if assigned. | Cleanest model, matches contexts. Breaks every existing install: knowledge silently disappears from all agents until someone assigns it. Also removes it from profile chats and prompts unless those get pickers too. |
| **B. All by default, agent can restrict** | Agent has a mode: "All installed" (default, today) or "Only selected". | Back-compatible. Specialists opt in to focus. Needs a mode, because "empty list = all" can't express "no knowledge at all". |
| **C. Author picks the default** | `[AIKnowledgeSet(..., Scope = Global \| Assignable)]`. Global sets work as today; Assignable sets only reach agents that pick them. | Back-compatible, and a package can ship niche knowledge that never pollutes other agents. But the author, not the site owner, decides where knowledge goes; owners still need B to keep a global set away from a specialist. |

**Leaning: B now, C later if packages ask for it.** B keeps every existing install working, gives the
specialist case in full ("this agent uses only Commerce knowledge"), and is the smallest change.
C can be added on top without breaking anything.

## Other open questions

1. **Always injection.** Should an assignment carry an injection mode (OnDemand / Always), so a
   specialist can have its core knowledge in the system prompt? This is the deferred Always path from
   v1. Cost: big sets inflate every request; may want a per-assignment toggle rather than per-agent.
   Could ship in a second step.
2. **Profiles and prompts.** The v1 design said attachment should mirror contexts at profile, prompt
   *and* agent level. Agent first, or all three at once? The runtime-context key approach supports all
   three; only the pickers and config fields differ.
3. **Overrides.** When a caller passes `ContextIdsOverride` (tests, inline builder `SetContexts`),
   should knowledge sets also be overridden, or stay on the agent's choice? Probably a separate
   `KnowledgeSetIdsOverride`, so the two don't tangle.
4. **Picker permissions.** Agent editors need to read the knowledge-set list for the picker. Check
   that reading sets isn't gated behind `ManageKnowledgeSets` (the context picker has the same need;
   follow whatever it does).
5. **Tests feature.** Test variations can override contexts. Should they override knowledge sets too,
   so you can compare an agent with and without a set?
6. **v17.** If knowledge sets exist on `v17/dev`, does this get ported? (See "Keep Active Versions in
   Sync" in `CLAUDE.md`.)

## Where the change lands

| Area | Files |
|---|---|
| Core resolver + key | `Umbraco.AI.Core/Contexts/KnowledgeSets/KnowledgeSetContextResolver.cs`, `Umbraco.AI.Core/Constants.cs` |
| Core picker | `Umbraco.AI.Web.StaticAssets/Client/src/knowledge-set/components/` (new picker), barrel export |
| Agent config | `Umbraco.AI.Agent.Core/Agents/AIStandardAgentConfig.cs`, `AIAgentExecutionOptions.cs`, `InlineAgents/AIInlineAgentBuilder.cs` |
| Agent runtime | `Umbraco.AI.Agent.Core/Agents/AIAgentService.cs` (set the key) |
| Agent API | `Umbraco.AI.Agent.Web/Api/Management/Agent/Models/AgentConfigModel.cs`, `Mapping/AgentMapDefinition.cs` |
| Agent UI | `Umbraco.AI.Agent.Web.StaticAssets/Client/src/agent/` (types, type-mapper, details view) |
| Tests | `KnowledgeSetContextResolverTests` (filtered vs global), agent service tests for the key |

No migrations. No Deploy changes beyond confirming the new config field round-trips.
