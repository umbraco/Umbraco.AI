# Decision log

## 26-11-2026
- **Outside projects, memory is per user and per agent.** Fits the keynote pitch ("a specialized
  agent that learns") without one user's notes reaching another. Per agent across all users was
  rejected for v1: leaks and poisoned saves would hit the whole team; admin-approved shared
  memory could come later.
- **Design for collaborative sharing.** Shared conversations will let participants reply, and
  projects will become shareable, so every shared memory scope must handle several writers.
- **Layered memory.** Each turn reads "about you" (personal preferences, across agents) plus
  the space the chat sits in (you + this agent, shared chat, or project). Replaces the earlier
  rule that shared spaces never read personal memory: preferences are harmless to apply on
  your own turns, and work facts still stay in their space.
- **The agent picks where a save goes,** so the user isn't asked every time. Asked for
  directly: "decide where the memory goes without asking the user all the time".
- **Company layer deferred, but planned for.** Site-wide learned knowledge would reach every
  user, so it needs admin approval of proposed memories. Not in v1; the layer model must leave
  room for it.
- **Memory lives in the Agent package** (user's call), so the Copilot sidebar gets it too.
  Workspace adds project and shared-chat spaces through a resolver hook. Rejected: Workspace
  only (drops the sidebar), a new Agent.Memory package (one more package, and the editor toggle
  still needs an Agent change).
- **Build on MAF's `AIContextProvider`** (user's call), but it must not hurt prompt caching:
  memory goes in the stable head and only changes when memory changes; anything that changes
  per turn goes in the volatile tail. Placement proven by spike before planning.
- **Save silently, hold only suspect saves** (user's call). Asking on every shared-space save
  was rejected as too many interruptions. Like Claude's auto-save: a cheap check flags a save
  that looks like it came from content rather than the person, and only that one waits for
  the user. This refines the brief's guess 6.
- **No ready-made memory provider reused.** MAF's `ChatHistoryMemoryProvider` stores whole
  messages in a vector store, `FoundryMemoryProvider` is Azure-only preview, `FileMemoryProvider`
  is a file model. See RESEARCH.md.
- **Memory block via `AdditionalResources`, changes via `PendingSystemMessage`.** Spike showed
  `AIContext.Instructions` merges into the agent instructions and breaks the duplicate check
  when it changes, and `AIContext.Messages` are saved into history mid-list. Both rejected.
- **Memory tools are plain functions from the provider,** not `[AITool]` classes. Spike showed
  provider tools run through our function-invoking middleware without being in the allowed
  list. Keeps them out of the tool picker.
- **Frozen block per Workspace chat.** MAF session state is saved with Workspace chats, so
  the injected list is kept and reused; the sidebar keeps no session state and rebuilds (one
  cache miss after a save).
- **Merge while saving in v1; tidy-up pass later** (user's call). `remember` can replace
  several memories with one, using what the agent already sees in its prompt; Undo restores
  them. A background consolidation pass (LangMem-style) was deferred: it changes memories
  silently and could blend a held or poisoned memory into clean ones. If built, it should be a
  "Tidy up" suggestion a person accepts.
- **Lessons in v1** (user's call). LangMem-style episodic memory, stored as `Kind = Lesson` in
  the space layer, saved when the user confirms a result worked. It's the "agent that learns"
  part of the keynote story.
- **Expiry dates in v1** (user's call), from Mem0's expiration idea.
- **Fading deferred, door kept open** (user's call). "Fade the least recently confirmed when
  full" was preferred over time-based fading, which would drop lasting preferences. v1 stores
  `LastConfirmedAt` so it can be added without a migration. Fading by "last used" isn't
  possible: every memory is loaded every turn.
- **No "expired" status** (user's call). Expiry is read from `ExpiresAt`; an expired memory is
  treated as deleted, doesn't count against the cap, and is cleared when its layer needs room
  or its list is read. A 30-day "expired but visible" grace period was dropped as not worth a
  state.
- **3-way agent memory mode** (user's call): Off, Work (no "about you"), Work and person.
  Keeps personal details out of agents that write content or take actions.
- **Site-wide switch on AI Settings, via an extensible settings screen** (user's call). Core
  gains add-on setting definitions and a `uaiSettingsPanel` manifest that adds a box to the
  existing Settings view; tabs stay possible with a `workspaceView`. A single switch doesn't
  earn a tab. Rejected: a separate Agent settings screen (splits settings), a core field like
  the disclosure notice (core would know about an Agent feature).
- **AI Settings box holds a kill switch and a personal-memory policy** (user's call, 26-11-2026,
  review comment c8). The policy (Allowed, Opt-in, Not allowed) was the main intent; the kill
  switch stays as a quick way to stop all memory regardless of agent settings. Rejected: the
  kill switch alone (no site control over personal data), the policy alone (no one-click stop).
  The personal switch is stored only once flipped, so untouched users follow the policy.
- **Build order: core settings, then Agent, then Workspace** (feature-plan, 26-11-2026). The
  Agent settings panel needs the core extension, and Workspace plugs into the Agent space hook,
  so neither can start first. Core settings, the memory table, `MemoryMode` and the share
  service have no ties to each other and run in parallel.
- **Two wire tasks for the provider** (T12 sidebar, T23 Workspace). The sidebar path proves the
  provider alone; Workspace needs the resolver and runtime context ids, a separate failure.
- **Undo and Discard reuse `DELETE`** (plan guess 1 and 2). Fewer routes; Undo's restore of
  replaced memories (R22) lives in the service's delete.
- **Suspect checks are pluggable, with a Decision check** (user's call, 26-11-2026). Replaces
  "rules only, no extra AI call". The check uses the default Decision profile the same way auto
  agent selection does, so a site can point it at TypeSafe's Jev without the Agent package
  knowing about TypeSafe. Rejected: a TypeSafe-only check (ties the hook to one provider) and a
  separate memory profile setting (not needed yet; the default profile is enough to start).
- **Hooks use Umbraco collection builders** (user's call, 26-11-2026). Space resolvers and save
  checks are ordered (`OrderedCollectionBuilderBase`, like `AIAgentSelectors()`), so packages
  place theirs with `InsertBefore`/`Append`. Settings providers are unordered
  (`LazyCollectionBuilderBase`, like `AIGuardrailEvaluators()`).
- **Short ids are just long enough, and ambiguous ids are refused** (user's call, 26-11-2026).
  Replaces architecture guess 7 (a fixed 8-character prefix), which left a small chance of the
  agent forgetting or merging the wrong memory. Rejected: per-run numbers like m1 (shift between
  sidebar runs, so older turns point at the wrong memory) and a stored short-code column (only
  works for tables that add it). Recorded as a project decision so other tools adopt it later.
- **Personal context joins phase 1 as the long-term tier** (user's call, 26-11-2026). Users pick
  their own AI Contexts and resources in a "Your AI" profile box, each loaded Always or
  On-Demand, the same parts a Workspace project uses. Memories stay the short-term tier. This
  answers how memories move to long-term storage: the user decides, instead of a usage measure
  nobody can take (the model reads every loaded memory, so nothing shows which one it used).
  Rejected: a `recall` tool with promotion and demotion by use, and the search-before-each-turn
  approach (kept in `docs/ideas/agent-memory-tiers.md` for later).
- **Personal context lives in core, behind a caller flag** (user's call, 26-11-2026). Prompts
  use it as well as agents, so it's a core context resolver, loaded only when the run sets
  `Umbraco.AI.IncludePersonalContext`. Rejected: Agent package only (prompts couldn't use it).
- **Builders choose per prompt and per agent; agents default on, prompts off** (user's call,
  26-11-2026). Prompts often have a fixed output format that one user's preferences would break;
  agents are conversations where it helps, but builders of content-writing agents can switch it
  off. Rejected: on for both (existing prompts change output after upgrade), prompts only.
- **The memory switch moves into the "Your AI" box** (user's call, 26-11-2026). One box holds
  contexts, resources and the switch; the memory table sits below it. Core owns the box and
  adds a `uaiUserProfileProperty` slot so the Agent package can add its switch.
- **"Turn into resource" left out of v1** (user's call, 26-11-2026). Users write the resource
  and delete the memories themselves. A bulk action can come later.
- **Company memory not planned** (user's call, 26-11-2026). AI Contexts already carry
  company-wide facts; what's missing is a way for users to propose additions. Wait until someone
  asks.
- **"Include Personal Context", not "Use personal context"** (user's call, 26-11-2026). Matches
  the prompt editor's existing "Include Entity Context" in verb and title casing. The property is
  `IncludePersonalContext` and the runtime key `Umbraco.AI.IncludePersonalContext`, mirroring
  `IncludeEntityContext`.
- **Memory tools keep their names and stay provider-supplied** (user's call, 26-11-2026). They
  don't follow the context lookup tools' `verb_noun` names (`get_context_resource`), since
  `remember` and `forget` read more naturally. They aren't system tools, which are offered on
  every agent and prompt run. Their arguments match the system tools' style: typed records with
  `[Description]`. Rejected: `save_memory` / `forget_memory`, and a new conditional system tool
  kind in core.
- **Personal context gets a site-wide kill switch** (user's call, 26-11-2026). Replaces spec
  guess 9 (per-prompt and per-agent toggles only). A built-in "Personal Context" toggle in AI
  Settings, on by default, stops every prompt and agent loading it and keeps stored data, like
  the memory switch. Gives admins a one-click stop for governance or cost. Rejected: off by
  default (hides the feature until an admin finds it).
- **Every open guess agreed** (user's call, 26-11-2026). The brief's 10, architecture's 8,
  spec's 9, stories' 2 and plan's 2 guesses stand as written. Each file keeps its list in a
  collapsed "agreed" section, so body references like "(guess 4)" still resolve.
- **No per-agent personal resources in v1** (user's call, 26-11-2026). Personal context reaches
  every agent, so the long-term home for "you + this agent" learning is an `On-Demand` resource
  named for the agent: other agents see only its name. Rejected for now: a "Use with" setting
  per resource (all agents or picked ones), which adds an agent picker per resource and another
  visibility rule nobody has asked for yet. Kept as the follow-up in the memory tiers idea.
- **Memory and personal context settings move with Deploy** (user's call, 26-11-2026). Replaces
  MEM-01's "out of scope: moving settings with Deploy" and fixes the architecture's wrong claim
  that core Deploy doesn't move settings (it has `AISettingsArtifact`, which already carries the
  disclosure notice mode). Core's settings artifact gains `PersonalContextEnabled` and an
  `Additional` map for every registered add-on setting, so add-ons need no connector of their
  own; import skips keys the target doesn't know or values of the wrong type, and a missing
  value keeps the target's, matching `DisclosureNoticeMode`. Agent config fields already travel;
  Agent.Deploy only gains specs. Rejected: a per-definition "deployable" flag (no setting needs
  to stay put yet) and an Agent.Deploy settings connector (duplicates core's).
- **Docs are part of the plan** (user's call, 26-11-2026). Three tasks after the smoke test:
  v18 screenshots (8 new, up to 3 re-taken), v18 pages (4 new, about a dozen updated) as a
  draft UmbracoDocs PR held until release, then the v17 copy with v17 screenshots after the
  port. Screenshots come after the smoke test so they show the finished screens, not mockups.
- **Personal details bound for a shared space are held by the Decision check** (user's call,
  27-11-2026). The brief promised the agent asks before saving something personal in a shared
  space, but only the memory rules text said so: no rule, story or test. The Decision question
  gains "a personal detail", held as `personal-in-shared` only for projects and shared chats;
  holding is the asking, since someone must click Keep. Without a Decision profile the rules
  text is the only guard. Rejected: a fixed-rules check for personal details (names and life
  events don't have reliable shapes). Layer choice and merging stay with the agent's model,
  which has the whole chat; a second model call per save isn't worth it there.

## Plan interrogation (27-11-2026)

Seven single-lens reviews (assumptions, edge cases, order, YAGNI, testability, security, blast
radius), about 80 raw findings merged into 31, each put to a skeptic against the code. 7
refuted, 24 survived (11 significant, 13 minor, none blocking). Decisions are the user's.

**Accepted, for `feature-design` (SPEC.md / ARCHITECTURE.md):**

- **F01 Frozen block goes stale** (significant). Store what the frozen list was built for
  (space type and key, agent id, effective mode, site switch, policy, personal switch) with it in
  session state; when any differs on a later turn, rebuild it, and drop deleted ids from it. One
  cache miss on change. Amends R16.
- **F02 Outside content beyond tool results** (significant). Corrected mechanism: the sidebar's
  open page arrives as a system message part (`SerializedEntityContributor`), Workspace resources
  as `AdditionalResources`, attachments in the user message; none are tool results. Treat all of
  them as content for the echo and after-content rules, and judge only this turn (messages after
  the last user message), since `CurrentContext.Messages` carries the whole history.
- **F03 Recipients see beyond their share** (significant). Reading a chat's memory needs an
  active (not revoked) share; Snapshot shares see no memory. The ever-shared test (T21) stays
  for choosing the space only. Amends R12.
- **F13 Inline agents and test runs** (significant). `AIInlineAgentBuilder` defaults
  `IncludePersonalContext` to false; agent and prompt test runs never load personal context
  (`PersonalContextResolver` honours `ContextIdsOverride` like the profile and agent resolvers).
- **F14 Automate has a user** (significant). Corrected mechanism: Automate sets a workspace
  service account as the backoffice user per action. Gate memory and personal context on an
  explicit "interactive run" marker (or an Automate run marker that turns both off), not on the
  presence of a user. Amends R2, R27.
- **F15 "Your AI" can't read site settings** (significant). `GET /mine` also returns the site
  memory switch, the personal memory policy and a per-agent memory-off flag, like
  `GetDisclosureSettingsController`.
- **F16 Users are rarely deleted** (significant). Umbraco refuses to delete a user with login
  history (`CannotDeleteUserWithLoginHistory`). Add an admin "Erase AI memory and personal
  context" user entity action in Users; keep the delete handlers for code-level deletes. GDPR
  erasure goes through the action.
- **F17 Workspace startup order** (significant). Workspace's composer adds
  `[ComposeAfter(typeof(UmbracoAIAgentComposer))]`, or `InsertBefore` throws.
- **F25 Ports** (significant). Ships to v18, v17 and v19, through the normal port workflow, with
  identical migration ids (`UmbracoAI_AddPersonalContext`, `UmbracoAIAgent_AddMemory`,
  `UmbracoAIPrompt_AddIncludePersonalContext`) on every line.
- **F09 Settings cache on load-balanced sites** (minor, user asked to address). `AISettingsService`
  caches settings with no cache refresher, so switches stay stale on other servers. Add a
  distributed cache refresher for AI settings in core, fired on save (and Deploy import).
- Minor, folded in: **F04** name the resolver that answers access for `user` spaces, and the
  Workspace spaces also require the Copilot Workspace section; **F05** `forget` gets an Undo on
  its note (soft delete for 7 days, like replaced rows); **F07** held rows don't count toward caps,
  Keep checks the cap; **F08** the "Your AI" box sends one save at a time; **F10** settings reads
  keep only registered add-on keys and saves leave unregistered rows alone instead of rejecting;
  **F11** new members on `IAISettingsService` and `IAIConversationShareService` ship with default
  interface bodies; **F12** fix the stated order (or have Agent/Prompt insert their resolvers
  before `AdditionalResourcesContextResolver` and `PersonalContextResolver`); **F24** move applies
  remember's layer rules, refuses held memories, and clears cross-layer replace links;
  **F28** `uai-context-picker` needs a compact mode (no such property today).

**Accepted, for `feature-plan` (PLAN.md / STORIES.md):**

- **F19** T27 also raises Agent.UI's `Umbraco.AI.Agent` floor.
- **F21** Name each screen check in its task's acceptance (T16, T17, T18, T19, T37, T40);
  repository specs on the SQLite `EFCoreTestFixture` (drop "SQL Server" from T4); a real-DB spec
  for the revoked-share query (T21); fix PersonalContextResolver AC5's setup (profile context or
  fake resolver); live delete checks for T24 and T32 handlers; a criterion and data source for
  "reopened later" chat notes (T20).
- **F18** (minor) T29's live check moves after T12; T22 defines the project-id runtime key T23
  sets; T33 depends on T43; client regen after T43 and T36; T20 depends on T18; split shared
  registration and `lang/en.ts` edits out of parallel groups; T9 adds bulk delete by space,
  user and agent for T13 and T24; T27 depends on T3, T13, T17, T19, T20, T32; T16 depends on T2.
- **F20** (minor) add `settings/`, `personal-context/` and Agent `memory/` exports to the root
  `exports.ts` chain in T2, T35, T18.
- Plus tasks for F01-F03, F09, F13-F17 once `feature-design` has folded them in.

**Rejected:**

- **F06 Delete restores replaced memories** (survived, minor). Kept: plan guess 1 was agreed
  with "the lists alike" in view. Add the cap re-check on restore only if `feature-design`
  touches R22 anyway.
- Refuted by the skeptics: F22 (settings PUT default: keep the `= true` initializer), F23
  (purge on read is the agreed guess 5), F26 (Saving notification is the house convention),
  F27 (no add-on setting holds ids or secrets yet), F29 (renderers keyed by tool name is the
  existing convention), F30 (internal IAITool classes outside the collection work), F31 (the
  Decision profile is opt-in and already sees chat content; a docs line in T47 is enough).
- Not put to the skeptics: the YAGNI review's points against the settings extension, the
  switch layering, `uaiUserProfileProperty`, the save-check collection, `LastConfirmedAt` and
  short ids. Each was an earlier user call in this log.

## Design folded in from the interrogation (27-11-2026)

- **Unattended runs get a marker, not a user check.** New `Constants.ContextKeys.UnattendedRun`,
  set by Automate's `RunAgentAction` and the agent and prompt test features. `ContextIdsOverride`
  was rejected as the marker because inline agents set it too. Amends R2, R27.
- **Frozen block keeps a fingerprint.** Space, agent, effective mode and the three switches are
  stored with the list; a mismatch rebuilds it, and dead ids drop out every turn (R16a).
- **Erase lives in core, each package erases on a notification.** Core can't know what other
  packages store; a notification plus a `uaiUserDataEraseItem` manifest keeps both the delete and
  the dialog wording in step with what's installed. Rejected: a core hard-coded list.
- **Resolver order:** Agent and Prompt insert their resolvers before `PersonalContextResolver`
  instead of appending, giving Profile, Content, KnowledgeSet, Agent/Prompt, Personal,
  AdditionalResources. One cache miss on upgrade.
- **`Forgotten` status** for `forget`, purged after 7 days like replaced rows, with a restore
  route. Caps count active rows only.
- **Recipients read memory only through an active Live share** (R12). The ever-shared test stays
  for picking the space.
- **Settings get a distributed cache refresher**; memories and personal context still don't.
- **`GET /{id}`** added so a reopened chat note can show the memory's current state.
- **F06 restore cap check:** R22 was touched anyway, so merge-undo now checks the cap too.

## Plan updated from the interrogation (27-11-2026)

- **Two new stories:** MEM-23 (moves follow the save rules) and MEM-24 (admin erase). 62 new
  criteria in all; amended in place, same ids: MEM-04 AC8, MEM-07 AC2, MEM-08 AC2, MEM-15 AC6,
  MEM-19 AC5.
- **Shared files come off parallel groups.** T30 now waits for T1 (core registration file); T16,
  T17, T18 run in order (Agent `lang/en.ts`); T26 waits for T25 (Workspace `lang/en.ts`). T6 and
  T7 keep group B by putting their builder extensions in separate partial files.
- **T29's live Jev check moves into T12**, the first task where memory runs at all.
- **T9 gains bulk deletes** by space, user and agent, because the repository is internal and
  T13, T24 and T56 live outside the service.
- **The admin erase is five tasks** (T53-T57): core endpoint, wire, core action, Agent handler and
  label, then a live erase. The Agent half waits for core's manifest type.
- **Unattended runs are three tasks**, one per product (Agent test feature, Prompt test feature,
  Automate), so each lands with its own product's build.
- **Ports are tasks now** (T58 v17, T59 v19) through `change-backport`, after the smoke test.
  The v17 docs (T48) wait for the v17 port.
- **ARCHITECTURE fix:** `AIInlineAgentBuilder` lives in the Agent package, not core; the file tree
  line moved.

- **02-12-2026** Invalid/unknown add-on setting on save throws public AISettingsValidationException, controller returns 400 (feature-build, task T1, agent)
- **02-12-2026** A save touches only add-on keys present in the request; GetSettingValueAsync throws KeyNotFoundException for unregistered keys; first provider wins on duplicate keys (feature-build, task T1, agent)
- **02-12-2026** EFCoreAISettingsRepository.SaveAsync now returns all rows so the cache keeps untouched keys; null add-on value reads back as default (feature-build, task T1, agent)
- **02-12-2026** Panel box is drawn by the settings editor from meta.headline around the panel element, so add-ons supply only the inner element (feature-build, task T2, agent)
- **02-12-2026** Add-on values are written through setAdditionalValue as a command keyed additional:<key>; read with getAdditionalValue (feature-build, task T2, agent)
- **02-12-2026** Settings 'additional' keys keep exact casing through the Management API via ExactKeyMutableDictionaryJsonConverter on the response and request models; found by the T3 wiring smoke (feature-build, task 3, agent)
- **02-12-2026** AC11 tested in a new NUnit project Umbraco.AI.Tests.Integration.Cms because UmbracoIntegrationTest is NUnit only; adds Umbraco.Cms.Tests.Integration, NUnit, NUnit3TestAdapter (dev-only) and a project-scoped Test.Sdk override (feature-build, task T49, agent)
- **02-12-2026** Fixed 14 xUnit integration tests already red at HEAD by registering AISettingsProviderCollection and DistributedCache in their DI setups (feature-build, task T49, agent)
- **02-12-2026** Can't list a context means GetContextsByIdsAsync returns it (the picker lists all contexts, no per-user filter today). (feature-build, task T30, agent)
- **02-12-2026** No resource-settings validation hook exists on IAIContextResourceType, so only unknown resource types are refused. (feature-build, task T30, agent)
- **02-12-2026** Added DuplicateResourceId refusal for repeated or other-user resource ids to avoid a DB key error. (feature-build, task T30, agent)
- **02-12-2026** Personal resources use ContextName 'Personal context' and a fixed ContextDescription, not localized, as the model-facing group heading (feature-build, task 31, agent)
- **02-12-2026** Personal resource ids may not match any site AI Context resource id; save refuses with ResourceIdUsedByContext, because later resolvers override by id. Reverse gap (context saved later with a personal id) accepted, near-zero chance (feature-build, task 31, agent)
- **02-12-2026** Handlers go through two new IAIPersonalContextService methods (DeletePersonalContextAsync, RemoveContextFromPersonalContextsAsync) on the unreleased interface, not the repository (feature-build, task T32, agent)
- **02-12-2026** Gap from T31 (context saved later with an id a personal resource already uses) not closed here: it needs a context-saving cancel handler plus a cross-user resource id lookup, not clean-up; left open for a later task (feature-build, task T32, agent)
- **02-12-2026** Missing personalContextEnabled in a settings PUT resets it to true (a client that omits it switches the feature back on) (feature-build, task T43, agent) (superseded 02-12-2026: see the T43 follow-up entry below)
- **02-12-2026** AISettingsFactory keeps the default for an unreadable non-nullable setting row so a corrupt PersonalContextEnabled row stays on (feature-build, task T43, agent)
- **02-12-2026** MEM-18 AC15 left pending and moved into T33 acceptance, since it needs the controller (feature-build, task T43, agent)
- **02-12-2026** Personal context endpoints use the base BackOfficeAccess policy only, so editors without AI section access can use them (feature-build, task 33, agent)
- **02-12-2026** PUT returns the saved set with personalContextEnabled so the client learns assigned resource IDs (feature-build, task 33, agent)
- **02-12-2026** uaiUserProfileProperty meta is {label, description?}, plain or #key strings (feature-build, task T35, agent)
- **02-12-2026** Site-off note has no mockup; rendered as muted paragraph in the same box with the memory row still visible (feature-build, task T35, agent)
- **02-12-2026** Your AI rows stack label above control instead of the mockup's two-column layout; no per-row remove control in mockup but rows have Remove (feature-build, task T35, agent)
- **02-12-2026** Failed save drops waiting changes and rolls back to the last server-accepted set; 'N resources' pill wording left as existing picker behaviour (feature-build, task T35, agent)
- **02-12-2026** A settings save without personalContextEnabled keeps the current value; true/false still set it (feature-build, T43 follow-up, user)
- **02-12-2026** Repository API is GetById/GetBySpace/Add/Update/Delete plus DeleteStale, DeleteBySpace, DeleteBySpaceKey, DeleteByAgent; timestamps and status rules stay with the service (feature-build, task T4, agent)
- **02-12-2026** Enum named AIAgentMemoryMode; API model uses string with manual mapping like AgentType; unknown request value maps to Off (feature-build, task T5, agent)
- **02-12-2026** AIAgentConfigSerializer gains JsonStringEnumConverter(CamelCase) so config JSON stores memoryMode by name; Deploy connector has its own options so exports carry a number (feature-build, task T5, agent)
- **02-12-2026** AIMemorySaveCheckContext carries UserText beyond the plan's inputs so the echo rule can ignore text the user typed (feature-build, task T6, agent)
- **02-12-2026** AIMemoryRulesCheck registered by default via AddDefaultAIMemorySaveChecks; T29 appends the Decision check there (feature-build, task T6, agent)
- **02-12-2026** Secret patterns and instruction start-word list chosen by builder within STORIES guess 2 shapes (feature-build, task T6, agent)
- **02-12-2026** Shared space means any space type other than user or user-agent, same rule as AIMemoryRulesCheck (feature-build, task T29, agent)
- **02-12-2026** Decision option keys safe/order/copied/secret/personal-detail, alias memory-save-check; safe, unknown answer and personal detail for a user space give no opinion (feature-build, task T29, agent)
- **02-12-2026** AC1 and AC5 specced at resolver level; load/save and API 404 left as pending specs for T9/T10/T14 (feature-build, task T7, agent)
- **02-12-2026** Fallback is last only via InsertBefore; a plain Append lands after it, documented on the interface (feature-build, task T7, agent)
- **02-12-2026** User resolver claims only runs that have a user; no user means no memory space (feature-build, task T7, agent)
- **02-12-2026** T8 built effective memory as a separate internal IAIEffectiveMemoryResolver (ResolveAsync with agent mode + non-null user key; ResolvePersonalSwitchAsync for the switch after site policy R1f, no agent mode). Skips for MEM-02 AC3-AC6, MEM-03 AC3-AC7, MEM-12 AC5/AC7-AC9 stay pending: provider-side ones move to T11, controller-side to T14, storage-survival ones (MEM-02 AC6, MEM-12 AC7) to T9, because T8 has no repository to assert against (feature-build, task 8, agent)
- **02-12-2026** User's personal switch is only read for WorkAndPerson agents with the site on and policy not NotAllowed, to avoid a per-run user-data query (feature-build, task 8, agent)
- **02-12-2026** AIMemoryService returns Attempt<AIMemory?, AIMemoryOperationStatus> and takes the acting userKey on every call; no owner or no access gives NotFound (404) (feature-build, task 9, agent)
- **02-12-2026** MoveMemoryAsync takes agentMode explicitly; T14 must supply it, as a project memory moved to about-you cannot derive it (feature-build, task 9, agent)
- **02-12-2026** SaveMemoryAsync runs no save checks; caller passes HoldReason. UpdateMemoryAsync runs no secret check, so T14 must call the save checks for MEM-13 AC6 (feature-build, task 9, agent)
- **02-12-2026** A held merge links originals via ReplacedById while they stay Active (no column for it, no migration); Keep turns them Replaced, deleting or purging the held row clears links; an original already linked to another held row is refused (feature-build, task 9, agent)
- **02-12-2026** Delete restores linked Replaced rows within 7 days only when the deleted memory is Active, and refuses with Full if they do not fit; bulk deletes publish no notifications and cannot be vetoed (GDPR) (feature-build, task 9, agent)
- **02-12-2026** Deleting/Deleted notifications derive from core AIEntity bases so carry only EntityId (feature-build, task 9, agent)
- **02-12-2026** MEM-02 AC6 and MEM-12 AC7 are regression guards only (service never deletes on a switch change); move specs mock the effective-memory rule (feature-build, task 9, agent)
- **02-12-2026** Memory tools are a per-run AIMemoryTools built from AIMemoryToolsRun (user, space, AboutYouAllowed, visible memories, memory block resource id); T11 must build the run and show AIShortIdMap ids in the block (feature-build, task T10, agent)
- **02-12-2026** Short ids are 32-char no-dash Guid prefixes, min 8, lengthened per run; later saves can make a held id ambiguous, which is refused not guessed (feature-build, task T10, agent)
- **02-12-2026** Outside content for checks: last user message attachments, tool results after it (minus remember/forget), entity/element parts from runtime context, Always AdditionalResources minus the memory block (feature-build, task T10, agent)
- **02-12-2026** remember expires is YYYY-MM-DD stored as start of next UTC day; empty/over-300 text refused before save checks to save the Decision model call (feature-build, task T10, agent)
- **02-12-2026** AIMemoryContextProviderFactory (internal) added so T12 injects one type into AIAgentFactory and calls Create(agentId, memoryMode) (feature-build, task 11, agent)
- **02-12-2026** Session state stores an internal snapshot (id, space type, kind, text, expiry) plus a string fingerprint key, not AIMemory; unreadable state is treated as no state and the block is rebuilt (feature-build, task 11, agent)
- **02-12-2026** Change note says 'removed: N memories shown earlier' and never repeats deleted text, so deleted text leaves the prompt at once (feature-build, task 11, agent)
- **02-12-2026** MEM-08 AC1 order (after AI Context, before history) is not unit-provable because AIContextInjectingChatClient is internal to core; T12 live check must look at the run log order (feature-build, task 11, agent)
- **02-12-2026** Pulled T36's AgentContextResolver InsertBefore<PersonalContextResolver, AgentContextResolver>() forward into T12 so the memory block (additional resource) lands after the agent's AI Context; T36 must keep and verify it (feature-build, task 12, agent)
- **02-12-2026** Resolvers dedupe by id with the later winning, so a personal or additional resource now beats an agent resource on an id clash, as ARCHITECTURE intends (feature-build, task 12, agent)
- **02-12-2026** No guard for an unknown stored MemoryMode string in the factory: AIAgentConfigSerializer already throws at load (feature-build, task 12, agent)
- **02-12-2026** Edit refuses only a NotSaved (secret) save-check outcome; a Decision 'held' outcome lets a person's own edit through, per MEM-13 AC6 (feature-build, task 14, agent)
- **02-12-2026** Personal switch get/set added to public IAIMemoryService (plain members) and AIMemoryOperationStatus.PreferenceNotSaved added, so Core resolver types stay internal (feature-build, task 14, agent)
- **02-12-2026** Move to 'user' with no agent on request or memory returns 400 Agent required; default mode otherwise Work (feature-build, task 14, agent)
- **02-12-2026** GET /mine lists only agents the user has memories with, skips orchestrated agents; move into shared space skips Decision personal-in-shared check, needs human sign-off (feature-build, task 14, agent)
- **02-12-2026** Left disabled smoke user zz-smoke-t15@example.com on the demo site, Umbraco refuses to delete users with login history (feature-build, task T15, agent)
- **02-12-2026** Site-off flag read via the Agent package's GET /mine (siteMemoryEnabled) once per standard-agent editor open; failure counts as on. Costly (lists memories per agent); a lighter core export or endpoint would be better, revisit with T19 (feature-build, task T16, agent)
- **02-12-2026** memory data source returns a bare boolean, not {data,error}; align when T18 adds the memory repository (feature-build, task T16, agent)
- **02-12-2026** A user moving their own memory into a shared space goes through without the Decision personal-in-shared check, the same as their own edits; the move is a deliberate share (feature-build, task T14, user)
- **02-12-2026** Settings keys Agent.Memory.Enabled and Agent.Memory.PersonalMemory; dropdown writes PascalCase enum names and reads case-insensitively (feature-build, task 17, agent)
- **02-12-2026** Box headline 'Agent Memory' is a plain string in the manifest because core renders meta.headline untranslated (feature-build, task 17, agent)
- **02-12-2026** Left cosmetic gaps vs mockup (about 4px gap between boxes, no row divider, extra top padding) because core's settings-editor owns the box wrapper; Opt-in option reads 'Opt-in - Off until each user turns it on' (feature-build, task 17, agent)
- **02-12-2026** Memory list omits row checkboxes and Keep/Discard on held rows; MEM-14 adds Keep/Discard (feature-build, task 18, agent)
- **02-12-2026** Memory repository holds update and delete only; reads left to MEM-12/MEM-14 (feature-build, task 18, agent)
- **02-12-2026** uai-memory-list registers via the internal-components chain; memory/exports.ts exports it type-only to avoid double registration (feature-build, task 18, agent)
- **02-12-2026** Site-off flag in agent editor stays on GET /mine: GET /settings needs the AI section and core's settings repository is not in its public exports (feature-build, task 19, agent)
- **02-12-2026** Personal switch is disabled when the site memory switch is off; groups with no memories omitted; no select-all column; site-off note sits above the table (feature-build, task 19, agent)
- **02-12-2026** Known minor: quick toggles with a failed first save can roll back over a newer choice (no save queue yet), and GET /mine fires twice on modal open (feature-build, task 19, agent)
- **02-12-2026** Move button reads 'Move to {layer}' per the mockup, not plain 'Move' as the pending spec said (feature-build, task 20, agent)
- **02-12-2026** A forgotten note whose memory was purged after 7 days keeps 'Forgot: text' with no Undo instead of AC16's 'Removed'; needs human sign-off (feature-build, task 20, agent) [resolved 02-12-2026: now reads Removed]
- **02-12-2026** Discard on a held note deletes the memory and the note reads 'Discarded'; wording not in the plan (feature-build, task 20, agent)
- **02-12-2026** A failed remember/forget tool call shows 'The memory couldn't be updated.' instead of staying on the working state (feature-build, task 20, agent)
- **02-12-2026** Smoke found the end date note shows 02-03-2027 for expires 2027-03-01 because the server stores the day after (AIMemoryTools AddDays(1), exclusive end); AC3 reads the stored value, so the shown date is one day later than the user said; needs human decision (feature-build, task 20, agent) [resolved 02-12-2026: shown date is the stored date minus one day]
- **02-12-2026** Memory end dates show the day the person chose everywhere; purged forgotten notes read Removed; moved notes read Moved to after reload (feature-build, T20 follow-up, agent)
- **02-12-2026** Run sets IncludePersonalContext only when the agent toggle is on and before caller additional properties, so a caller can override (feature-build, task 36, agent)
- **02-12-2026** T38 needed no code: T36 already wired personal context into agent runs, so the task is smoke only, no builder or reviewer round (feature-build, task 38, agent)
- **02-12-2026** Update model includePersonalContext is bool?, a missing value keeps the stored value (like AllowedUserGroupIds) (feature-build, task T39, agent)
- **02-12-2026** Prompt toggle label/description use new uaiPrompt_ localization keys though the rest of the prompt view is hard-coded English (feature-build, task 40, agent)
- **02-12-2026** Older-artifact spec relies on bool default; JSON-level case checked only in scratch smoke (feature-build, task T41, agent)
- **02-12-2026** Marker set via existing AIAgentExecutionOptions.AdditionalProperties plus the preview scope; no new public API, marker not added to audit LogKeys (feature-build, task T50, agent)
- **02-12-2026** PromptTestFeature marks the run unattended through a new internal AIPromptExecutionOptions.Unattended flag, because prompt options have no additional-properties channel; no public API added (feature-build, task 51, agent)
- **02-12-2026** Only RunAgentAction needs the unattended key; Automate has no prompt action (feature-build, task 52, agent)
- **02-12-2026** ConversationHasEverBeenSharedAsync does no ownership check and returns false for a missing chat, because the memory space resolver calls it in agent run context and it returns only a yes/no (feature-build, task 21, agent)
- **02-12-2026** WorkspaceMemorySpaceResolver is internal; project key wins over a shared chat inside it; conversation id is read from Constants.ContextKeys.ConversationId, project id from public WorkspaceMemoryContextKeys.ProjectId (feature-build, task T22, agent)
- **02-12-2026** Added public default member IAIConversationShareService.UserHasActiveLiveShareAsync(conversationId, userKey) so the resolver checks the given user without loading messages; throws NotSupportedException by default so an old implementer fails closed (feature-build, task T22, agent)
- **02-12-2026** Workspace section checked through IUserService AllowedSections, same rule as CopilotWorkspaceSectionAuthorizationHandler (feature-build, task T22, agent)
- **02-12-2026** Memory save hold ignores host-written project framing/instructions resources via new public Constants.ContextKeys.OwnContentResourceIds (feature-build, task 23, agent); attached resources still count
- **02-12-2026** WorkspaceMemorySpaceResolver injects IServiceScopeFactory and opens a scope per call because the resolver collection is singleton and project/conversation/share services are scoped (feature-build, task 23, agent)
- **02-12-2026** Workspace.Startup now references Umbraco.AI.Agent.Startup to ComposeAfter UmbracoAIAgentComposer; version floor raise belongs to T27 (feature-build, task 23, agent)
- **02-12-2026** Handlers are transient singleton-safe: they inject only the singleton IAIMemoryService; specs mock the service (bulk delete by space is the whole contract) (feature-build, task 24, agent)
- **02-12-2026** Plan said 5 pending Workspace specs belong to T24, only 2 (MEM-16 AC4/AC5) were; the other 3 skips are existing 'verified live in SC-10' specs left alone (feature-build, task 24, agent)
- **03-12-2026** Tab badge uses the CMS workspace-view hint, so it hides while the Memory tab is active (feature-build, task T25, agent)
- **03-12-2026** Empty state adds a second line because AC7 requires it; mockup shows only the first (feature-build, task T25, agent)
- **03-12-2026** Shared memory list shows Keep/Discard on held rows everywhere; keep-failed event is cancelable with a default toast, project view overrides it (feature-build, task T25, agent)
- **03-12-2026** Held rows force the Status column on even with hide-status so the buttons are explained (feature-build, task T25, agent)
- **03-12-2026** Owner sees the Memory section when the chat has active shares or already has memories (a revoked chat with no memories hides it) (feature-build, task 26, agent)
- **03-12-2026** Owner rows get Edit and Delete in the panel, per the mockup source; held-row Keep/Discard not offered in the shared-chat panel (feature-build, task 26, agent)
- **03-12-2026** Memory rows cap text with a container query and fixed 4rem/10rem reserves, so long text is cut about 50px early next to the hidden action bar (feature-build, task 26, agent)
- **03-12-2026** Share-picker memory warning counts the chat's memories and its project's (feature-build, task 26, agent)
- **03-12-2026** Authorize (CMS user permission) before the 404 user lookup so a caller without permission gets 403 for real and unknown keys alike (feature-build, task 53, agent)
- **03-12-2026** Erase service publishes the notification with CancellationToken.None so a client disconnect cannot leave a half erase (feature-build, task 53, agent)
- **03-12-2026** EraseUserAIDataController added to AreaWriteAuthorizationTests section-policy-only exceptions: it uses the CMS Users policy plus per-user resource check, not an AI right (feature-build, task 53, agent)
- **03-12-2026** T54 needed no server code: T53 already registered the service and handler; only the core OpenAPI client was regenerated (feature-build, task 54, agent)
- **03-12-2026** Custom modal instead of umbConfirmModal: the CMS confirm modal always closes on confirm, SPEC needs the dialog to stay open when the erase fails (feature-build, task 55, agent)
- **03-12-2026** Erase item gains optional meta.note (string or #key); the dialog shows each registered item's note before "This can't be undone." so the Agent package's T56 item must supply the shared-memories sentence and key; core holds no Agent wording (feature-build, task 55, agent)
- **03-12-2026** Menu visibility is the CMS Users section condition only; the CMS's user conditions hide actions for the current user (SPEC allows self-erase) and none checks per-user permission in the frontend, so the server (T53) enforces it (feature-build, task 55, agent)
- **03-12-2026** Items are sorted by weight and joined with Intl.ListFormat; core's item weight is 100, so the Agent item (T56) needs a lower weight to list first as in the mockup (feature-build, task 55, agent)
- **03-12-2026** Cancelling the dialog is swallowed with .catch(() => undefined), as the repo's create actions do (feature-build, task 55, agent)
- **03-12-2026** Label is the quoted UI name "About you" and agent memories with a capital A, per SPEC and mockup (feature-build, task 56, agent)
- **03-12-2026** T57 smoke used seeded memory rows rather than a real chat; erase path is identical (feature-build, task T57, user)
- **03-12-2026** Connector filters add-on values via AISettingsProviderCollection definitions and TryConvert, since SaveSettingsAsync rejects the whole save on a bad key; unknown or wrong-typed keys are skipped with a warning (feature-build, task 44, agent)
- **03-12-2026** Settings connector ctor gained provider collection and logger params; old 3-arg ctor kept as Obsolete 'Will be removed in v20.' via StaticServiceProvider (feature-build, task 44, agent)
- **03-12-2026** Agent.Deploy now exports memoryMode as the camelCase name (was a number, reversing T5's note) and reads names or numbers; unknown values import as Off (feature-build, task 45, agent)
- **03-12-2026** T27 floors assume the next minors (Core 18.10.0, Agent/Prompt 18.6.0, Agent.Deploy 18.3.0 line, Agent.UI 18.5.0) because branch version.json files are stale vs v18/dev (feature-build, task 27, agent)
- **03-12-2026** After merging v18/dev the version.json files read Core 18.9.1, Agent/Prompt 18.5.1, Agent.UI 18.4.2 (latest tags 18.9.0, 18.5.0, 18.5.0, 18.4.1), so the next minors are exactly what T27 assumed; the floors now match the real versions and are unchanged (feature-build, v18/dev merge, agent)
- **03-12-2026** T27 raised the Agent.UI floor to 18.5.0 (NuGet root + @umbraco-ai/agent-ui ^18.5.0) for Workspace/Copilot, which need the remember/forget notes from T20; not in the plan list (feature-build, task 27, agent)
- **03-12-2026** T27 also raised Umbraco.AI.Search's Core/Startup override to 18.10.0 to stay level with the root Core floor, per its comment (feature-build, task 27, agent)
- **03-12-2026** Read-only share recipients see a neutral 'held for the owner' line, but the raw remember tool result with held text still travels in the stored chat payload; only the UI hides it (feature-build, task 28, agent) **Resolved 03-12-2026:** the server now redacts it, see the T28 follow-up entry below
- **03-12-2026** A read-only viewer cannot tell a removed held memory from a held one on a 404, so both show the neutral line (feature-build, task 28, agent)
- **03-12-2026** Held rows in the Workspace chat panel mirror the memory list's Held tag, reason and Keep/Discard instead of embedding the table (feature-build, task 28, agent)
- **03-12-2026** Held memory text is redacted from every shared-chat read path for people who can't write to the space (feature-build, T28 follow-up, user). Done on the way out of GET conversations/{id}/shared-view, the only recipient path returning stored messages (the others are owner-only or titles only); stored messages are unchanged. The state is checked at read time, so kept shows and discarded stays hidden; snapshot recipients follow the same rule
- **03-12-2026** Known limits left after the T28 follow-up: audit logs still hold the remember call text and are readable with the ViewAuditLogsAI permission, which is privileged and already shows every chat; assistant prose that repeats the memory is not redacted, and the held text usually came from the user's own message, which the recipient sees anyway (feature-build, T28 follow-up, agent; audit log call needs the user's confirmation)
- **03-12-2026** Audit logs keeping the remember call text is accepted as a known limit; audit log readers are trusted admins who already see every chat (feature-build, T28 follow-up, user)
- **14-12-2026** Core/Web/Startup floors moved to 18.11.0 (17.11.0 on v17): dev released 18.10.0 / 17.10.0 in 2026.12.4 / 2026.12.5 without agent memory (feature-build, merge from dev, agent)
- **15-12-2026** The edit dialog's "Used by" field (move between About you and agent memory) shows only in Your AI memory, never for project memory: a project memory belongs to the project, which shapes every chat in it (and replies a Live share recipient sees), so pulling it into one person's memory belongs in the chat note right after a save, not in a later edit. The chat note still offers the move right after a save. The server allows the move; only the screen leaves it out. (user)
- **15-12-2026** The `remember` result gained `reasonCode` (the note translates it, so the model-facing English `reason` never reaches the screen), `moveTarget.label` became optional (only a space's own display name), and `moveTarget.agentId` carries the run's agent for an "about you" target; SPEC.md now matches (feature-build, whole-feature review, agent)
