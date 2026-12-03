# Build Log

## 02-12-2026: Phase 1, templates defined and listed

Built on `claude/peaceful-archimedes-hzazkb`, stacked on PR #848 (per-agent knowledge sets).

**Environment.** v19 needs the .NET 11 SDK (`global.json` pins `11.0.100`). It isn't in apt, and the
session's default network blocked `builds.dotnet.microsoft.com`, so the session moved onto the
"Umbraco.AI" cloud environment (which allows it) and installed with `dotnet-install.sh --jsonfile
global.json`. The repo's `setup-web-environment.sh` didn't detect this container as a web session and
did nothing.

**Changes from the plan**

- The list endpoint is `GET /agent/templates`, beside `GET /agent/workflows` on the same controller
  route, and maps inline like workflows. The plan had `GET /agent-templates` with its own folder and
  map definition.
- Warnings live in `IAIAgentTemplateValidator` (public interface, internal implementation), not on
  the collection. The collection only gets its items from a factory, so it can't reach the tool and
  knowledge collections. Warnings are cached per template in a `ConditionalWeakTable`.
- `AIAgentService.MaxStarterPrompts` and `MaxStarterPromptLength` went from `private` to `internal`,
  so the validator uses the same limits as the service.
- Added a check the plan didn't list: starter prompts longer than 200 characters.
- `ReadEmbeddedResource<T>` is a static generic method rather than an instance helper, so a template
  can read its instructions once into a static field.
- The demo sample includes a small demo knowledge set (`demo-seo-guidelines`), since #848 is
  already there.

**Verification**

- `dotnet build Umbraco.AI.Agent/Umbraco.AI.Agent.slnx`: succeeded.
- `dotnet test Umbraco.AI.Agent/Umbraco.AI.Agent.slnx`: 540 unit and 87 integration tests passed,
  13 of them new (`Templates/`).
- `dotnet format --verify-no-changes` on the changed files: clean.
- The seed file is only compiled inside a generated demo site, so the two new demo classes were
  compiled in a scratch project against `Umbraco.AI.Agent.Core`: succeeded.
- Not done: the manual demo-site checks. The demo site wasn't run in this session.

## 02-12-2026: Phase 2, create a linked agent

**Changes from the plan**

- `AIAgent.TemplateId` has a `set` accessor, not `init`, because the entity factory and the version
  adapter assign it after construction.
- `SaveAgentAsync` refuses a `TemplateId` that differs from the stored one ("An agent's template can't
  be changed after creation"), rather than silently keeping the stored value. The update API model has
  no `templateId`, and its map leaves the loaded value alone, so the backoffice never hits this.
- `SaveAgentUnrestrictedAsync`, which Deploy uses, skips two checks: the template-change check and
  the "template not installed" check. A Deploy import has to carry the link as exported, including to
  an environment that doesn't have the template's package yet. It still refuses a template on a
  non-standard agent.
- A blank `TemplateId` is stored as `null`.
- An unknown template on create throws `AIAgentTemplateNotInstalledException`
  (an `InvalidOperationException`). The create controller returns 400 "Template not installed" for
  it and 400 "Invalid template" for an orchestrated agent.
- List items the template already supplies are removed on save: tool IDs, tool scopes and knowledge
  sets, compared case-insensitively. This happens on every save of a linked agent whose template is
  installed.
- `AgentMapDefinition` now takes `AIAgentTemplateCollection`. Both the response and the item response
  report `templateStatus` (`none`, `linked` or `missing`). Only the detail response carries
  `template`, which holds the template's locked values, so the editor can show them.

**Migrations.** Generated with `dotnet ef` (EF 11). Each migration only adds a nullable
`TemplateId` column (`nvarchar(255)` on SQL Server, `TEXT` on SQLite). The model snapshots were
regenerated, and their diff is larger than the one column. The previous snapshot was written by
EF 10.0.7, and EF 11 lays the file out differently. The integration tests migrate a real SQLite
database with them.

**Known gap.** Version rollback still goes through `SaveAgentAsync`. Rolling back to a version
from before an agent was linked (or detached) would hit the template-change check and fail. Phase 5
(detach) adds the internal save path that rollback should use.

**Not done**

- Frontend client regeneration (`npm run generate-client`). It needs a running demo site. Phase 6
  needs it first.
- Manual checks: the migration on existing SQL Server and SQLite sites, and Swagger.

**Verification**

- `dotnet test Umbraco.AI.Agent/Umbraco.AI.Agent.slnx`: 551 unit and 94 integration tests passed.
  Of these, 18 are new: 8 service rules (`AIAgentServiceTemplateTests`), 3 version-adapter tests,
  and 7 API tests (`AgentTemplateApiTests`).
- `dotnet format --verify-no-changes` on the changed files (generated migrations excluded): clean.
  Formatting also fixed the blank lines between using groups in the existing files touched here.

## 02-12-2026: Phase 3, linked agents run with template values

**Combining.** `GetEffectiveStandardConfig` and `GetEffectiveStarterPrompts` are in
`AIAgentTemplateExtensions`, next to `GetTemplate` and `GetTemplateStatus`. The effective config is
always a new object. Instructions are joined with one blank line: trailing whitespace is trimmed
from the template's text and leading whitespace from the site's. A side that's empty or whitespace
is left out. Lists are the template's items, then the site's, with duplicates removed
case-insensitively. An agent that isn't linked, or whose template is missing, gets its own values
back. Phase 4 makes a missing template unavailable.

**Call sites switched**

- `AIAgentFactory`: instructions, output schema, and backend tools when the caller didn't pass an
  allowed set.
- `AIAgentToolHelper.GetAllowedToolIds` / `IsToolAllowed`: these take an optional template
  collection. User group allows and denies still apply after the union, so a group deny removes a
  template tool.
- `AIAgentService`:
  - `GetAllowedToolIdsAsync` and `IsToolAllowedAsync`
  - the default scopes used to grant frontend tools
  - `ContextKeys.KnowledgeSetIds` on a run
- `AIStarterPromptSuggester`: suggests from the combined instructions.
- `AgentMapDefinition`: the item response (`GET /agents`) returns the effective starter prompts,
  because Copilot and Copilot Workspace read their chips from it. The detail response still
  returns the site's own prompts plus `template.starterPrompts`, for the editor.
- Not in the plan: `AgentTestFeature`, which shows the system message in test transcripts.
  `AgentTestFeature` is public, so it gets a new constructor that takes the template collection.
  The old constructor is `[Obsolete]` ("Will be removed in v21.": it first ships in v19, so v19 + 2) and resolves the collection
  through `StaticServiceProvider`. The new one is marked `[ActivatorUtilitiesConstructor]`.
- Not in the plan: Automate's `AgentOutputSchemaHelper`. The Run Agent action's bindable outputs
  now include a linked agent's template output schema. `RunAgentAction`'s public constructors are
  unchanged. Only its internal constructor gained an optional parameter.

The internal classes (factory, suggester, service) take the template collection as an optional
last constructor parameter, so existing tests and third-party subclasses still compile.

**Verification**

- `dotnet test Umbraco.AI.Agent/Umbraco.AI.Agent.slnx`: 573 unit and 94 integration tests
  passed. 22 are new: the combining rules, each call site, and the group deny on a template tool.
- `dotnet test Umbraco.AI.Automate/Umbraco.AI.Automate.slnx`: 305 tests passed, 1 of them new.
- `dotnet format --verify-no-changes` on the changed files in both products: clean.
- Not done: the manual checks against an Anthropic connection on the demo site.

## 03-12-2026: Phase 4, template missing

**Obsoletions target v21.** On the v19 line, a member obsoleted here is removed in v21. The
`AgentTestFeature` constructor from Phase 3 was changed from v20 to v21 in its own commit. The new
obsoletion below also says v21.

**Where the check lives**

- `AIAgentService`:
  - `GetAgentForUseAsync` and `GetAgentForUseByAliasAsync` throw
    `AIAgentTemplateNotInstalledException`, next to the user-group check. The run controllers call
    these before a stream starts, so they can answer with a status code.
  - `ResolveActiveAgentAsync` throws the same exception after the `IsActive` check. This covers
    callers that run by ID without asking first, such as Automate.
- `AIAgentScopeValidator.IsAgentAvailableOnSurface` returns false. This is the shared "can this agent
  run here" rule, so auto-selection, explicitly named AG-UI agents and Copilot Workspace (both
  stream and save-time checks) all get it from here.
  - The validator is public and had only a parameterless constructor. It now takes
    `AIAgentTemplateCollection` (marked `[ActivatorUtilitiesConstructor]`).
  - The parameterless constructor is `[Obsolete]` ("Will be removed in v21."). It skips the template
    check, because without the collection it can't tell a missing template from an installed one.
- `GetAgentsBySurfaceAsync`, and `GetAgentsPagedAsync` with `isActive: true`, pass the installed
  template IDs to the repository. The repository leaves agents linked to any other template out, in
  the same SQL query.
  - This is a new optional parameter on the internal `IAIAgentRepository`, implemented for EF Core
    and in memory.
  - It's applied in the query rather than afterwards so that paging and totals stay right.
  - Copilot's agent list and the agent picker read `GET /agents?isActive=true`, so they no longer
    show these agents. The editor's collection doesn't filter on `isActive`, so it still lists them
    with `templateStatus: missing`.
- When an agent is linked, the service now stores the template's own spelling of its ID. The
  template collection matches IDs case-insensitively, but the database `IN` follows the collation.
  SQLite compares case-sensitively.

**Responses.** Run, stream, AG-UI and suggest-starters return **409 Conflict** with the problem
"Agent template not installed" (`AIAgentTemplateNotInstalledProblem`). There's no 500, and no SSE
stream is started first.
- `GET …/suggest-starters/availability` returns `false`, so the editor doesn't offer suggestions.
  Returning a problem here would show an error in the editor.
- Copilot Workspace catches the exception and falls back to auto-selection, the same as for an
  inactive or opted-out agent. Its spec says an unavailable named agent never stops a conversation.

**Verification**

- `dotnet test Umbraco.AI.Agent/Umbraco.AI.Agent.slnx`: 584 unit and 105 integration tests passed.
  New tests:
  - service: for-use and run refusals, installed IDs passed to both list queries
  - validator
  - selection
  - API: 409 on all four endpoints by ID and alias, availability `false`, active list and total,
    canonical template ID on create
  - repository filter on SQLite
- `dotnet test Umbraco.AI.Agent.Copilot.Workspace/Umbraco.AI.Agent.Copilot.Workspace.slnx`:
  225 unit tests passed (3 skipped, which were already skipped before this change) and 7
  integration tests passed. One new test covers the missing-template fallback.
- `dotnet test Umbraco.AI.Automate/Umbraco.AI.Automate.slnx`: 305 tests passed.
- `dotnet format --verify-no-changes` on the changed files: clean.
- Not done: the manual checks on the demo site.

## Review: Phases 1–4 (umbraco-devkit `reviewer`)

The devkit's `reviewer` agent reviewed `fb4c6a4b..HEAD`. Build, tests and format passed.
Verdict: **FAIL**, with 2 Important findings and no Critical ones. Both are now fixed:

- `AIAgentScopeValidator`: the obsolete parameterless constructor now hands off to the new one,
  resolving `AIAgentTemplateCollection` through `StaticServiceProvider`, as the root CLAUDE.md
  rule asks. Before this, it turned the template check off.
- `IAIAgentTemplate` now extends `IDiscoverable`, as ARCHITECTURE §1 says. The `TypeLoader` then
  reads its cached type list instead of scanning every assembly at startup.

Suggestions, not fixed yet:

- Phase 6 needs `DefaultSurfaceIds` on `GET /agent/templates`, or create needs to apply them.
- `CreateAgentController` finds the orchestrated-agent refusal by its message text.
- Production code falls back silently to an empty template collection.
- A template ID that a Deploy import stores with different casing is matched case-sensitively on
  SQLite.

The reviewer also listed decisions to sign off. Each is already described in the Phase 2–4
entries above.

The re-review of `94df2a4b` passed: both findings are fixed and the round found nothing new.
The Agent, Copilot Workspace and Automate builds, tests and format checks all passed.

## Phase 5: Detach (03-12-2026)

`POST /agents/{idOrAlias}/detach` (Manage policy, the same as update) calls
`IAIAgentService.DetachAgentFromTemplateAsync`. The interface's default implementation throws
`NotSupportedException`.

- **What it writes:** the agent's effective values (`GetEffectiveStandardConfig` and
  `GetEffectiveStarterPrompts`) become its own, and `TemplateId` is cleared. When the template is
  missing, those are the site's own values.
- **How it saves:** through `SaveAgentCoreAsync`, so the Saving and Saved notifications fire and the
  linked state is kept as a version. Only the rule against changing the link is skipped.
- **Rollback:** it saves through a new internal `IAIAgentVersionRestorer`, which `AIAgentService`
  implements. Rolling back past a detach restores the link. `SaveAgentAsync`, which the update
  endpoint uses, still refuses to change it.
- **Return type:** `Task<AIAgent?>`, null for an unknown agent. ARCHITECTURE §5 said
  `Task<AIAgent>`; this matches the other by-ID methods. **(agent decision, needs sign-off)**
- **Not linked:** the controller checks the link first and returns 400 for an agent that isn't
  linked, without matching exception text.

**Review (umbraco-devkit `reviewer`):** FAIL, with 1 Important finding, now fixed. Detach copied
every template starter prompt, so a template with more than 4 prompts, or one over 200 characters,
made detach fail with a 500. Phase 1 allows such a template, and its validator warns that "only the
first 4 are used", but nothing trimmed the list. `GetEffectiveStarterPrompts` now leaves out
over-long template prompts and keeps the first 4, so the chat surfaces and detach match the
validator's warning.

The review's suggestions, also taken:
- the version restorer is a required constructor parameter of the rollback adapter, with no
  fallback;
- the return-type change is logged above;
- the unit test now checks that the version saved is the linked state.

**Verification**

- `dotnet test Umbraco.AI.Agent/Umbraco.AI.Agent.slnx`: 594 unit and 109 integration tests passed.
  - Unit: combined values, the site's own starter prompts, a missing template, notifications and
    version, not linked, unknown, 5 template prompts, prompt limits, rollback.
  - API: detach, 400 not linked, 404 unknown, and rollback past a detach.
- Copilot Workspace (225 unit with 3 skipped as before, 7 integration) and Automate (305): passed.
- `dotnet format --verify-no-changes` on the changed files: clean. The devkit pre-review checks:
  clean.
- Not done: client regeneration (Phase 6, needs the demo site) and the manual Swagger checks.

The re-review of `3f7f5f4e` passed: the finding is fixed, all three suggestions are in, and nothing
new came up. To sign off: the `Task<AIAgent?>` return type, and that template starter prompts are now
trimmed wherever they're used (chat surfaces included), not only on detach. **(agent decision)**

## Phase 6: Backoffice: create from template (03-12-2026)

**No demo site.** The container has Node 22 and the demo-site script needs 24 or newer. Unpacking
Node 24 from the npm registry was blocked. The user chose to hand-write the API client additions:
- the template fields on the agent models
- `GET agents/templates`
- `POST agents/{agentIdOrAlias}/detach`

They're in `src/api/types.gen.ts` and `sdk.gen.ts`, each marked `TODO(stopgap)`. Running
`npm run generate-client` against the demo site replaces them. **(user decision)**

What changed:
- **Backend:** the template list response now has `defaultSurfaceIds`, for the scaffold, with an
  API test.
- **Create-options modal:** it lists the templates, with each one's description and warnings, and
  opens when workflows or templates exist. Orchestrated is only offered when workflows exist.
- **Collection Create button:** gets a "From template..." item.
- **Template repository:** `repository/template/` holds the one mapped path to the template list,
  used by the create options and the workspace.
- **New route:** `create/template/:templateId` starts a standard agent from the template's name,
  description, alias (generated the same way as the editor's) and default surfaces. The template ID
  is sent on create.
- **Missing template:** if it isn't installed, a standard agent starts, with a warning notification.
- **Alias check:** the editor checks a template-filled alias for uniqueness once, so creating from
  the same template twice shows the clash before save.
- **Public model:** `templateId` and `templateStatus` are added to `UaiAgentDetailModel`. They're
  required fields on a public type, which is fine on the v19 major but should be a changelog line.
  `UaiAgentTemplateItem` and `UaiAgentTemplateStatus` are exported.

**Review (umbraco-devkit `reviewer`):** FAIL, with 1 Important finding, now fixed. The workspace
context called the generated client directly and read the raw generated type, while the create
options fetched and mapped the same list separately. Both now go through `UaiAgentTemplateRepository`.

Suggestions taken:
- the new types are exported;
- warnings show in the visible detail text, not only a tooltip;
- a notification shows when the template is missing.

Not taken: localizing the new strings. These files' existing strings aren't localized either
(pre-existing), so localizing them belongs in one pass for the whole agent create flow.

**Verification**

- `npm run build:core && npm run build:agent`: passed on Node 22, with engine warnings only. The
  `package-lock.json` change from the older npm was reverted.
- `npx vitest run` (Agent client): 22 tests passed, with new tests for the mapper and the template
  data source.
- `npx prettier --check` on the changed files: clean. This includes parts of
  `agent-workspace-editor.element.ts` that were already unformatted before this phase.
- `dotnet test Umbraco.AI.Agent/Umbraco.AI.Agent.slnx`: 594 unit and 110 integration tests passed.
- Not done: client regeneration and the manual screen checks. Both need the demo site.

The re-review of `0461e971` passed: the finding is fixed, and the suggestions above are in. Its one
new suggestion is also taken: when the template request fails, `tryExecute`'s own error is the only
message, rather than also a misleading "Template not installed" warning.

## Phase 7: Backoffice: editing a linked agent

**Commits:** `cb05b3d8` (core: locked values in the tool pickers), then the Agent editor commit.

**What was built**

- Core: `uai-tool-picker`, `uai-tool-scope-permissions` and `uai-knowledge-set-picker` take
  `lockedValues` and `lockedHint`. Locked items show a lock, can't be removed or toggled off, are left
  out of the picker modal and aren't part of `value`. A new `uaiGeneral_locked` term is the default hint.
- Agent:
  - `UaiAgentDetailModel.template` (the template's own values) and `UaiAgentItemModel.templateStatus`.
  - `uai-agent-instructions-input`: the template's instructions as a read-only block on top of the
    slotted `umb-input-markdown`, so the editor and its validation binding are unchanged. Site
    instructions are only required when the agent isn't linked (the server never required them).
  - Starter prompts editor: `templatePrompts`, with "Customise" and "Use template prompts".
  - Details view: locked knowledge sets; a read-only output schema when the template sets one.
  - Governance view: locked tools and scopes; the user group overrides start from template + site.
  - Header tag ("From template: X", or a danger "Template missing").
  - Missing-template warning at the top of the Details view.
  - Detach entity action, confirmed, behind a new `UmbracoAIAgent.Condition.AgentTemplateLinked`
    workspace condition. It reloads the editor afterwards, discarding unsaved changes; the dialog says so.
  - Collection badge for linked and missing agents.

**Deviations:** the warning box is on the Details view only (the workspace editor has no slot above
its views), and Detach is only in the editor's menu.

**Known gap:** a new agent created from a template shows the "From template" tag, but its locked
values only appear after the first save: the template list doesn't carry them.

**Verification**

- `npm run build` (all frontends, core first): passed.
- Core vitest: 397 passed, with 5 new tool picker tests (locked items render first with a lock, are
  kept out of `value`, can't be removed, show once when also selected).
- Agent vitest: 30 passed, with new mapper tests and starter-prompts editor tests.
- `npx prettier --check` on the changed files: clean.
- Not done: the manual screen checks. They need the demo site and the regenerated client.

**Review (umbraco-devkit `reviewer`):** FAIL, with 1 Important finding, now fixed. On a linked agent,
every Governance edit gave the tool picker a new `lockedValues` array (the workspace clones the model),
so it refetched every tool and showed its loader each time. `lockedValues` is now compared by its
ids (`idsChanged`, case-insensitive) on all three pickers. A test assigns the same ids in a new array
and checks there's no reload; it fails without the fix.

Suggestions taken:
- the scope toggles keep a selected scope that's also locked in `value`, like the other two pickers,
  so the site keeps it if the template drops it; select-all and deselect-all leave it alone too;
- the template-linked condition alias has its own constants file;
- detach doesn't read the agent back, since the action reloads it.

Not taken: element tests for the scope toggles, the knowledge set picker and the condition. They need
the scope repository and the workspace context faked; the shared `idsChanged` logic has unit tests.

Verification after the fixes: `npm run build` passed; core vitest 403 passed; agent vitest 30 passed;
prettier clean on the changed files.

The re-review of `7a787c25` passed: the Important finding is fixed, the suggestions taken are correct,
and it found no regressions.

## Phase 8: Deploy

**What was built**

- `AIAgentArtifact.TemplateId`, written on export and set on import. It's not a Deploy dependency.
- No core change was needed: since Phase 2 the unrestricted writer that Deploy saves through skips
  the template rules. An import can set or clear the link on an existing agent, and a target without
  the template imports the agent with its template missing.
- Only the agent's own values travel. The template's values aren't copied into the artifact.

**Verification**

- `dotnet test Umbraco.AI.Agent.Deploy/Umbraco.AI.Agent.Deploy.slnx`: 34 passed. New tests cover a
  round trip with and without `TemplateId` (no dependency added, site values only), an import that
  clears the link on an existing agent, and an older artifact without the property.
- `dotnet format --verify-no-changes` on the changed files: clean.
- Not done: the manual export/import checks. They need two environments with Umbraco Deploy.

**Review (umbraco-devkit `reviewer`):** PASS, with no Critical or Important findings. It traced the
import through `SaveAgentUnrestrictedAsync` and `ApplyTemplateRules`, and the export through the
unrestricted reader (site values only, no template dependency). Suggestions taken: the phase
checklist above is now ticked for Phases 5 to 8. Left for the user: two notes on
`Umbraco.AI.Agent.Deploy/CLAUDE.md`, a `TemplateId` bullet in the artifact list, and the import
sample showing `SaveAgentAsync` (pre-existing) where import uses the unrestricted writer.
