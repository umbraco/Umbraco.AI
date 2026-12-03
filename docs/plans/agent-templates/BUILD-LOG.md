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
