# Assignable knowledge sets

> **Status:** Exploration (02-12-2026). Decided: knowledge sets become opt-in (option A below), and
> wherever a context can be attached or overridden, a knowledge set can be too. Targeting v19.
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
- **No way to promote.** A specialist often wants its core knowledge *always* in the prompt, not
  fetched on demand. v1 has no Always path for knowledge sets because there was nowhere to attach one.

Contexts already work the way specialists need: they're attached where they apply and nowhere else.
Knowledge sets should work the same way.

The original design expected this. The archived knowledge sets design
(`docs/archive/embeddable-knowledge-sets/03-design-discussion.md`, "Enablement") deferred a control
layer, said it should mirror Contexts with a `KnowledgeSetIds` collection, and named it as the home
for the Always path.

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
`IAIChatService`) sees the listing but can't fetch anything. Profile-level assignment still matters,
because agents and prompts run on a profile and `ProfileContextResolver` runs for their requests too.

## Decision: opt-in (option A)

If knowledge sets were designed today as something you attach, nothing would get them until someone
assigns them. Every other setting already works that way: an empty `ContextIds` means no contexts, an
empty `AllowedToolIds` means no tools beyond the allowed scopes, guardrails are assigned explicitly.
Global-by-default only existed because v1 had nowhere to attach a set.

So from v19, **a knowledge set reaches a request only if it is assigned somewhere that request
draws from** (its profile, agent, prompt, content node, workspace project/conversation, or a
caller's override). Nothing assigned means no knowledge. A newly installed package's knowledge shows
up only where an admin assigns it. This is a behaviour change for package authors ("install it and
it's available" no longer holds) and ships in the v19 major.

Rejected:

- **B. All by default, agent can restrict.** Back-compatible, but keeps the stopgap as the default
  forever and needs a mode flag because an empty list can't mean "none".
- **C. Package author declares Global or Assignable.** Puts the decision with the author instead of
  the site owner, and leaves global noise as the default for most sets.

## Decision: parity with contexts

Knowledge set properties follow contexts exactly. Wherever a context can be attached, picked,
overridden or recorded, a knowledge set can be too, with the same names (`ContextIds` →
`KnowledgeSetIds`), the same precedence and the same override behaviour. A developer or editor who
knows how contexts work should never be surprised by knowledge sets.

| Where contexts appear | Today | Knowledge set equivalent |
|---|---|---|
| Profile | `AIChatProfileSettings.ContextIds`, picker in chat profile settings | `KnowledgeSetIds` + picker |
| Content | `Uai.ContextPicker` property editor, nearest node up the tree (`ContentContextResolver`) | A knowledge set picker property editor, same nearest-node rule |
| Agent | `AIStandardAgentConfig.ContextIds`, picker on agent details | `KnowledgeSetIds` + picker |
| Prompt | `AIPrompt.ContextIds`, picker on prompt details | `KnowledgeSetIds` + picker (new column) |
| Copilot Workspace | `AIProject.ContextIds`, `AIConversation.ContextIds`, pickers on project and conversation | `KnowledgeSetIds` on both + pickers |
| Execution options | `ContextIdsOverride` on `AIAgentExecutionOptions` / `AIPromptExecutionOptions` | `KnowledgeSetIdsOverride` |
| Runtime context keys | `ContextIdsOverride`, `AdditionalContextIds` | `KnowledgeSetIdsOverride`, `AdditionalKnowledgeSetIds` |
| Inline builders | `WithContexts` / `SetContexts` on `AIChatBuilder` and `AIInlineAgentBuilder` (by id and alias) | `WithKnowledgeSets` / `SetKnowledgeSets` (one overload: set ids are already aliases) |
| Tests | `AITest.ContextIds`, `AITestVariation.ContextIds` (null = inherit), `AITestRun.ContextIds`, run request `ContextIdsOverride`, pickers on test and variation editors | The same fields and pickers, same inherit rule |
| Deploy | Context ids become artifact dependencies | **The one difference:** sets are code, not artifacts, so no dependency. The ids still travel in the artifact JSON |

### How resolution changes

Contexts are resolved per source: each resolver handles its own entity and they agree on override
suppression (one resolver emits the override list, the others step aside). Knowledge sets need the
same precedence, so they are resolved by the **same resolvers**, not a separate global one:

- Core gets a public way to turn set ids into resolver resources (e.g. an
  `IAIKnowledgeSetResolver.ResolveKnowledgeSetsAsync(ids, entityName)` service), because only Core can
  build knowledge resources (internal resource type, namespaced GUIDs).
- `ProfileContextResolver`, `ContentContextResolver`, `AgentContextResolver`,
  `PromptContextResolver` and the workspace path each resolve their entity's `KnowledgeSetIds`
  alongside its `ContextIds`, using that service. The override and additional keys behave exactly as
  the context ones do.
- The global `KnowledgeSetContextResolver` goes away (its id derivation moves into the service, so
  existing item GUIDs stay the same).
- A set assigned at several levels is emitted once: item GUIDs are deterministic, so the existing
  dedup handles it.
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

Only agents and prompts are seeded: they are the only callers that could use knowledge before (they
have the fetch tool). Profiles, content, workspace projects and tests start empty, so knowledge isn't
emitted twice for every request.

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

## Open questions

1. **Always injection.** Should an assignment carry an injection mode (OnDemand / Always), so a
   specialist can have its core knowledge in the system prompt? Contexts set the mode per resource,
   not per assignment, so parity doesn't answer this. Could ship after the opt-in change.
2. **Picker permissions.** Editors of agents, prompts, profiles, tests and workspace projects need to
   read the set list. Check that reading sets isn't gated behind `ManageKnowledgeSets`; follow what
   the context picker does.
3. **Property editor naming.** The content-level editor is `Uai.ContextPicker`. A separate
   `Uai.KnowledgeSetPicker` keeps them independent; check the alias convention.
4. **Package author guidance.** Update the knowledge set docs: installing a package no longer enables
   its knowledge. Authors who want it on by default could ship their own agent with the set assigned.
5. **Size.** Full parity touches Core, Agent, Prompt, Copilot Workspace and Tests. Decide in planning
   whether it lands as one PR or a stack (Core service + resolvers first, then each surface).
6. **v17.** Not ported. This is a v19 behaviour change; v17 and v18 keep global sets.

## Where the change lands

| Area | Files |
|---|---|
| Core service + keys | new knowledge-set resolving service in `Umbraco.AI.Core/Contexts/KnowledgeSets/`, remove `KnowledgeSetContextResolver`, `Umbraco.AI.Core/Constants.cs` |
| Core resolvers | `ProfileContextResolver.cs`, `ContentContextResolver.cs` |
| Core profile | `AIChatProfileSettings.cs`, profile API models/mapping, `chat-profile-settings.element.ts` |
| Core inline chat | `InlineChat/AIChatBuilder.cs`, `AIContextBuilderState.cs` |
| Core tests feature | `Tests/AITest.cs`, `AITestVariation.cs`, `AITestRun.cs`, `AITestRunner.cs`, `IAITestService.cs`, test-run request models, test and variation editors |
| Core UI | new `uai-knowledge-set-picker` (barrel export), knowledge set picker property editor |
| Agent | `AIStandardAgentConfig.cs`, `AIAgentExecutionOptions.cs`, `AIInlineAgentBuilder.cs`, `AIAgentService.cs`, `AgentContextResolver.cs`, API model/mapping, agent editor, seed step |
| Prompt | `AIPrompt.cs` + entity column (EF migration), `AIPromptExecutionOptions.cs`, `AIPromptService.cs`, `PromptContextResolver.cs`, `PromptTestFeature.cs`, API model/mapping, prompt editor, seed step |
| Copilot Workspace | `AIProject`, `AIConversation` + entity columns (EF migration), API models/mapping, project and conversation pickers |
| Tests | resolver tests per source, override/suppression tests, seed step tests |
