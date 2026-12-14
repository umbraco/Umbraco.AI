# Decision log: assignable knowledge sets

## 02-12-2026: Knowledge sets become opt-in (v19)

A knowledge set reaches a run only if it is assigned to the agent or prompt being run, or passed in
from code. Nothing assigned means no knowledge.

- **Why:** global-by-default only existed because v1 had nowhere to attach a set. Every other agent
  setting (contexts, tools, guardrails) is already opt-in, and specialist agents need it.
- **Rejected:** all-by-default with an agent-level "only selected" mode (keeps the stopgap as the
  default, needs a mode flag); author-declared Global/Assignable scope (the author decides instead
  of the site owner).
- **Ships in v19** because it changes behaviour for package authors. v17 and v18 keep global sets.

## 02-12-2026: Seed existing agents and prompts once on upgrade

A package migration assigns every installed set to every existing standard agent and prompt, saved
through the services.

- **Why:** without it every site silently loses knowledge on upgrade, with no error.
- **Through the services, not SQL:** Deploy rebuilds agent config from its artifacts, so a seed that
  skipped the saved notification would be wiped by the next deployment to live.
- **Rejected:** documenting it only (silent failure); "unset means all" (a hidden third state that
  keeps global behaviour alive, and makes code-built agents default to everything).

## 02-12-2026: Agents and prompts only, matching contexts there

Knowledge sets attach to agents and prompts, with execution-option overrides,
`WithKnowledgeSets`/`SetKnowledgeSets` on `AIInlineAgentBuilder`, and the Tests feature. Where they
appear, they match contexts exactly (names, override and inherit rules).

- **Why:** knowledge sets belong to whatever is doing the work. Profiles are shared by many agents
  (near-global again). Content nodes and Copilot Workspace projects/conversations add on top of
  whatever agent runs, so they would let something outside a specialist push knowledge into it.
  Plain chats (`AIChatBuilder`) never get the `get_context_resource` tool, so they can't use it.
- **Revisit when** a real use case appears for any of the left-out places. Adding one later is
  additive and breaks nothing.
- **Consequence:** one Core resolver reading one key holding the effective list; only one source
  applies per run, so no cross-resolver precedence is needed.

## 02-12-2026: Assigned knowledge stays OnDemand

No option to always inject a set's content into the system prompt.

- **Why:** keeps per-request cost predictable however large a set is. Text that must always be in the
  prompt belongs in a context, which already supports that.

## 02-12-2026: Pickers use the existing read access

The knowledge set list and detail endpoints already need only `SectionAccessAI`, so agent, prompt
and test editors can read sets for the picker. No permission change.

- **Revisit when** a content-level picker is added: content editors often lack the AI section, so
  read access to knowledge sets would need widening for that property editor.

## 02-12-2026: The behaviour change is covered in the docs

The UmbracoDocs knowledge set pages for v19 explain that installing a package no longer enables its
knowledge, how to assign sets, and that existing agents and prompts were seeded on upgrade. Nothing
else (no runtime warning or backoffice notice).

## 02-12-2026: Test run overrides move into an `AITestRunOverrides` record

The Tests feature passes overrides as positional parameters through public interfaces
(`IAITestFeature`, `IAITestRunner`, `IAITestService`), so adding knowledge sets would break them.
New overloads take one `AITestRunOverrides` record (init-only, nullable properties); the old
signatures proxy to them and are obsoleted ("Will be removed in v21.": the obsoletion first ships in
v19, so v21 gives two majors to migrate).

- **Why:** the next override (there will be one) becomes a new property, not another round of
  overloads and obsoletions.
- **Init-only, not positional:** adding a constructor parameter to a positional record would be a
  breaking change again.
- **Rejected:** one more positional parameter (breaks implementers and callers now, and again next
  time).

## 02-12-2026: Design approved

ARCHITECTURE.md was reviewed and approved as written, including the calls made while drafting it:
separate `KnowledgeSetIds` and `KnowledgeSetIdsOverride` runtime keys; no
`AdditionalKnowledgeSetIds`; orchestrated agents and inline agents built without
`WithKnowledgeSets` get no knowledge; unknown set ids are skipped (debug log) and shown as missing in
the picker; the seed fills only empty standard agents and prompts with every installed set via the
unrestricted save; no agent/prompt name in the knowledge listing; test variations inherit when
unset; a "Knowledge" field after "Contexts" in the agent, prompt and test editors.

## 02-12-2026: Test versioning doesn't snapshot knowledge sets (matches contexts)

`AITestVersionableEntityAdapter` has never snapshotted a test's profile, contexts or variations, so
a rollback resets them. Knowledge sets follow the same rule rather than being the one list that
survives a rollback.

- **Revisit when** test versioning is fixed to cover profile, contexts and variations; add knowledge
  sets in the same change.

## 02-12-2026: `AITestFeatureBase`'s old `ExecuteAsync` is no longer abstract

The obsolete overload becomes `virtual` and throws `NotImplementedException`; the new
`AITestRunOverrides` overload is `virtual` and forwards to it. Features that override the old one
keep working (minus knowledge set overrides); our own features override only the new one, so no
obsolete member is left in our code. The trade-off: a new feature that overrides neither compiles
and fails at run time with a message naming the overload to implement.

## 02-12-2026: The seed runs at startup, gated by a cutoff the migration records

T14's spike answered "can the services save inside a migration step?" with no. The existing
`AddAISectionToAdminGroup` step avoids services because they "publish notifications that may fail
during migration context", and the seed depends on that notification so Umbraco Deploy rewrites the
artifact. Package migrations can also be set not to run unattended.

- **Mechanism:** `RecordAgentKnowledgeSetSeed` / `RecordPromptKnowledgeSetSeed` (package migration
  steps) only write a cutoff (UTC) to a key-value entry. A handler on
  `UmbracoApplicationStartedNotification` (runtime level `Run`, not on a subscriber server) then seeds
  agents/prompts created at or before the cutoff through the unrestricted save, and writes `done`.
- **Why a cutoff and not just a flag:** a fresh install also runs the migration plan. With a plain
  flag, agents created between install and the next restart would be seeded with every set. With the
  cutoff they are newer than it and left alone.
- **Failure:** if the pass can't run at all (e.g. reading the items fails), it's logged and the next
  start retries. If only some items fail to save, the rest are still seeded, each failure is logged
  with its id, and the seed is marked done (see the 03-12-2026 review entry).
- **Tests:** unit tests run the real handler against fakes for the skip/assign/once rules. The
  end-to-end upgrade (real services, Deploy artifact rewrite) is checked by hand in T15, since it
  needs a running site.

## 02-12-2026: Generated API types edited by hand until the clients are regenerated

The demo site (needed for `npm run generate-client`) couldn't run in the build environment, so the
new fields were added to the three `api/types.gen.ts` files by hand, in the generator's style and
in C# declaration order. Regenerating on a machine with the demo site should change nothing; if it
does, the generated version wins.

- **Revisit:** before merge, run `npm run generate-client` and commit whatever it produces.

## 03-12-2026: Hide the Knowledge Sets area and the Knowledge fields when no set is installed (user)

No knowledge sets ship with Umbraco.AI, so most sites would see an empty Knowledge Sets menu item
and a "Knowledge" field on every agent, prompt, test and variation that can never hold anything.
The user chose hiding over a better empty state.

- **How:** `uaiHasInstalledKnowledgeSets()` fetches the set list once and shares the answer (sets
  are discovered from code at startup, so it can't change while the backoffice is open; a failed
  fetch isn't cached). The `Uai.Condition.KnowledgeSetsInstalled` condition uses it, and is added
  to the area's menu item, collection and workspaces next to the area permission. The four editors
  check the same function.
- **Exception:** a Knowledge field that already holds ids (imported through Deploy, or the package
  that shipped the set was removed) stays visible, so its "Missing knowledge set" rows can still be
  seen and removed.
- **Public API:** `uaiHasInstalledKnowledgeSets` and `UAI_KNOWLEDGE_SETS_INSTALLED_CONDITION_ALIAS`
  are exported from `@umbraco-ai/core`, since the Agent and Prompt editors need them.

## 03-12-2026: Whole-feature review fixes (agent)

The devkit `reviewer` (whole-feature mode) failed the branch on three points, now fixed:

- **New interface overloads broke implementers.** `IAITestRunner.ExecuteTestAsync` and the three
  `IAITestService` run methods taking `AITestRunOverrides` now have default bodies that forward to
  the obsolete overloads, as `IAITestFeature.ExecuteAsync` already did.
- **`AITestFeatureBase`'s obsolete `ExecuteAsync` threw on our own features.** It now proxies to the
  new overload. The new overload forwards to the obsolete one only when a subclass overrides it
  (checked by reflection), and otherwise throws `NotImplementedException`. This replaces the
  02-12-2026 entry above. A subclass of `AgentTestFeature`/`PromptTestFeature` that overrode only the
  old overload is still bypassed; that's accepted as unlikely.
- **A failed seed refilled items an admin had emptied.** One failing save no longer leaves the seed
  pending: the other items are seeded and the seed is marked done. Retrying would pick items out by
  an empty list again, which can't tell "never seeded" from "emptied on purpose".

Also from the interrupted `/code-review` run: a malformed `KnowledgeSetIds` value on a test or run
reads as empty instead of throwing, and an agent created straight from `IAIAgentFactory` (e.g. inside
a workflow) gets its own assigned knowledge sets when the caller passes none.

Left for a human (the review's "Needs sign-off"): saving an agent or prompt without
`knowledgeSetIds` clears the list (it matches contexts, as decided, but `AllowedUserGroupIds` uses
"missing keeps"); the obsolete messages say v21 while CLAUDE.md's rule gives v20; and both
ModelSnapshots were regenerated with EF 11 tooling.

## 03-12-2026: Review sign-off answers (user)

- Saving an agent or prompt without `knowledgeSetIds` clears the list, as `contextIds` does.
- The obsolete messages stay at "Will be removed in v21."
- A test variation's empty knowledge set pick means "inherit"; there's no way to pick "none" in the UI.
- The EF 11 ModelSnapshot regeneration is fine.

## 03-12-2026: Review suggestions taken (agent, on the user's go-ahead)

- **Shared seed base:** the agent and prompt seed handlers now derive from
  `AIKnowledgeSetSeedNotificationHandlerBase<TItem>` in Core (public, since the add-ons are separate
  packages). Each subclass supplies its state key, reader, writer and how to read and set the list.
  The two `Record*KnowledgeSetSeed` migrations stay separate: each is a few lines and needs its own
  plan step.
- **One fetch of the set list:** `uaiGetInstalledKnowledgeSets()` loads the list once for the whole
  backoffice; the condition, the editors and the picker share it.
- **Picker error state:** when the list can't be loaded, assigned sets are shown by id with "Couldn't
  load the installed knowledge sets." instead of being marked missing.
- **Public picker:** `UaiKnowledgeSetPickerElement` is exported from `@umbraco-ai/core`, like
  `UaiContextPickerElement`.
- **Labels localized:** the Knowledge field labels and descriptions are in the core, agent and prompt
  `lang/en.ts`.
- **Agent version history:** replaced by the 03-12-2026 entry below.
- **Not changed:** on a load-balanced site several servers may seed at once while their roles are
  still unknown at startup. Each item is saved at most once per server and items already seeded are
  skipped, so the worst case is an extra version entry; not worth a distributed job.

## 03-12-2026: Agent config diffs property by property (user asked for a generic approach)

Agent version history compared the config as one blob ("Config (modified)"). It now uses Core's
`AIJsonComparer`, as context and connection history already do, so every config setting is named:
`Config.knowledgeSetIds`, `Config.contextIds`, `Config.allowedToolIds`, `Config.instructions`, and so
on, including any setting added later.

`AIJsonComparer` now shows a changed list of plain values (IDs, aliases) as the values, e.g.
`engage` → `engage, commerce`, instead of `[1 items]` → `[2 items]`. Lists of objects still show a
count. This also improves context and connection history. A list the caller marks sensitive is
masked, which arrays weren't before because they only ever showed a count.
