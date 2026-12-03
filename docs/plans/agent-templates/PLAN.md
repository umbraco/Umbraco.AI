---
feature: agent-templates
repo: Umbraco.AI
base: v19/dev
---

> **Status:** Planned. Design in [ARCHITECTURE.md](ARCHITECTURE.md), decisions in
> [DECISION-LOG.md](DECISION-LOG.md). Not started.

# Agent templates

Let a package ship an agent set up for a specific job, with its own instructions, tools, starter
prompts and knowledge. A site creates an agent from it, adds to it, and gets package upgrades
automatically until it chooses to detach.

## Desired End State

- A package (and the demo site) can declare an `IAIAgentTemplate`, and it's listed in the backoffice
  with any startup warnings.
- "Create agent" offers **From template**. The created agent stores only `TemplateId` and the site's
  own values.
- A linked agent runs with the template's values combined with the site's: instructions appended,
  tool and knowledge lists combined, starter prompts replaceable, output schema locked when the
  template sets one.
- The editor shows template values locked, with the site's additions editable around them.
- **Detach** turns the agent into an ordinary agent with the combined values, and can't be undone
  (except through rollback).
- If the template's package is removed, the agent can't run, Copilot doesn't offer it, and the
  editor explains why and offers detach.
- `TemplateId` is versioned and travels through Deploy.

## Prerequisite

**Per-agent knowledge sets** are PR #848 (`claude/relaxed-mayer-33ucbp`). This branch is stacked on
it, so its API (`AIStandardAgentConfig.KnowledgeSetIds`, `uai-knowledge-set-picker`) is available
from Phase 1. Steps that use it are marked **(from #848)**. If #848 changes before it merges, rebase
and recheck those steps.

## Implementation Overview

- [ ] Phase 0: Worktree
- [x] Phase 1: Templates defined and listed (manual checks pending)
- [x] Phase 2: Create a linked agent (storage, service, API) (client regeneration and manual checks pending)
- [x] Phase 3: Linked agents run with template values (manual checks pending)
- [x] Phase 4: Template missing (manual checks pending)
- [x] Phase 5: Detach (manual checks pending)
- [x] Phase 6: Backoffice: create from template (client regeneration and manual checks pending)
- [x] Phase 7: Backoffice: editing a linked agent (manual checks pending)
- [x] Phase 8: Deploy (manual checks pending)
- [ ] Phase 9: Docs

Phases 1 to 5 are backend and can be tested through the API alone. Phases 6 and 7 can't start
before the Phase 2 API is in, because they need the regenerated client. Phase 8 can run in parallel
with 6 and 7.

---

## Phase 0: Worktree

```text
EnterWorktree  name: v19/agent-templates → branch v19/topic/agent-templates from origin/v19/dev
npm install                              (repo root, never a nested Client/)
```

**v19 only.** Templates depend on per-agent knowledge sets, which is a breaking change and so
lands in v19. There's no v18 or v17 port.

The plan files reach `v19/dev` through PR #847 (docs only). Build on a fresh
`v19/topic/agent-templates` branch cut after that merges.

---

## Phase 1: Templates defined and listed

The template type, its discovery, startup checks, a list endpoint, and the demo-site sample. Nothing
uses templates yet.

> **Built 02-12-2026.** As planned, except: the list endpoint is `GET /agent/templates`, next to
> `GET /agent/workflows`, mapped inline like workflows (no map definition); warnings come from a
> separate `IAIAgentTemplateValidator` rather than the collection. See [BUILD-LOG.md](BUILD-LOG.md).

```diff
 Umbraco.AI.Agent/src/
 ├── Umbraco.AI.Agent.Core/Templates/                       + new folder
+│   ├── IAIAgentTemplate.cs                                + interface (see ARCHITECTURE §1)
+│   ├── AIAgentTemplateAttribute.cs                        + (id, name, Description, Icon)
+│   ├── AIAgentTemplateBase.cs                             + empty defaults, ReadEmbeddedResource<T>()
+│   ├── AIAgentTemplateCollection.cs                       + GetById; duplicate IDs: first wins
+│   ├── AIAgentTemplateCollectionBuilder.cs
+│   ├── IAIAgentTemplateValidator.cs                       + GetWarnings(template)
+│   ├── AIAgentTemplateValidator.cs                        + internal; cached per template
+│   └── AIAgentTemplateStartupNotificationHandler.cs       + logs warnings once the app has started
 ├── Umbraco.AI.Agent.Core/Agents/AIAgentService.cs        ~ starter prompt limits private → internal
 ├── Umbraco.AI.Agent.Core/Configuration/
+│   ├── UmbracoBuilderExtensions.Templates.cs              + builder.AIAgentTemplates()
+│   └── UmbracoBuilderExtensions.cs                        ~ discovery, validator, startup handler
 ├── Umbraco.AI.Agent.Web/Api/Management/Agent/
+│   ├── Controllers/AllAgentTemplateController.cs          + GET /agent/templates
+│   └── Models/AgentTemplateItemResponseModel.cs           + id, name, description, icon, warnings
 scripts/templates/UmbracoAISeedData.cs                    ~ + DemoSeoReviewerAgentTemplate
                                                             + DemoSeoGuidelinesKnowledgeSet (no agent seeded)
```

**Startup checks** happen in `IAIAgentTemplateValidator`, not the builder, because the tool and
knowledge collections may not be complete while the builder runs. They cover duplicate IDs, unknown
tool IDs, tool scopes and knowledge set IDs, more than 4 starter prompts, starter prompts over 200
characters, and empty instructions. Results are cached per template, logged once on
`UmbracoApplicationStartedNotification`, and returned by the API. A template with warnings can
still be used.

Commit: `feat(agent): Add agent templates defined in code`

### Validation

#### Automated Verification

- [x] `dotnet build Umbraco.AI.Agent/Umbraco.AI.Agent.slnx`
- [x] Unit tests: duplicate IDs, each startup warning, caching, `ReadEmbeddedResource`, attribute metadata
- [x] `dotnet test Umbraco.AI.Agent/Umbraco.AI.Agent.slnx`

#### Manual Verification

- [ ] Demo site: `GET /agent/templates` in Swagger lists "SEO Reviewer" with no warnings
- [ ] Changing the sample to point at a made-up tool scope shows a warning in the log and in the response

---

## Phase 2: Create a linked agent (storage, service, API)

> **Built 02-12-2026.** As planned, except: `TemplateId` is `set` rather than `init` (the factory and
> the version adapter assign it); the service refuses a changed `TemplateId` instead of quietly taking
> the stored one; `SaveAgentUnrestrictedAsync` (Deploy) skips the template-change and not-installed
> checks; an `AIAgentTemplateNotInstalledException` gives the API a 400. The client isn't regenerated
> yet. See [BUILD-LOG.md](BUILD-LOG.md).

```diff
 Umbraco.AI.Agent/src/
 ├── Umbraco.AI.Agent.Core/Agents/
+│   ├── AIAgent.cs                                   ~ + string? TemplateId { get; init; }
+│   ├── AIAgentService.cs                            ~ create: template must exist, standard type only
+│   │                                                  update: TemplateId taken from the stored row
+│   │                                                  linked: remove list items the template already has
+│   └── AIAgentVersionableEntityAdapter.cs           ~ snapshot, restore and compare TemplateId
 ├── Umbraco.AI.Agent.Core/Templates/
+│   └── AIAgentTemplateExtensions.cs                 + GetTemplateStatus() (None | Linked | Missing)
 ├── Umbraco.AI.Agent.Persistence/Agents/
+│   ├── AIAgentEntity.cs                             ~ + TemplateId nvarchar(255) null
+│   ├── AIAgentEntityFactory.cs                      ~ map both ways
+│   └── ../UmbracoAIAgentDbContext.cs                ~ column config
 ├── Umbraco.AI.Agent.Persistence.SqlServer/Migrations/  + UmbracoAIAgent_AddAgentTemplateId
 ├── Umbraco.AI.Agent.Persistence.Sqlite/Migrations/     + UmbracoAIAgent_AddAgentTemplateId
 └── Umbraco.AI.Agent.Web/Api/Management/Agent/
+    ├── Models/CreateAgentRequestModel.cs            ~ + templateId
+    ├── Models/AgentResponseModel.cs                 ~ + templateId, templateStatus, template (locked values)
+    ├── Models/AgentItemResponseModel.cs             ~ + templateId, templateStatus (collection badges)
+    └── Mapping/AgentMapDefinition.cs                ~ map the above; UpdateAgentRequestModel unchanged
```

Write migrations with the EF tooling per `docs/reference/ef-core-migrations.md`, not by hand.

Then regenerate the client: `/demo-site-management start`, then `npm run generate-client`.

Commit: `feat(agent): Create agents linked to a template`

### Validation

#### Automated Verification

- [x] `dotnet build Umbraco.AI.Agent/Umbraco.AI.Agent.slnx`
- [x] Unit tests (service):
    - [x] create with an unknown template is refused
    - [x] create of an orchestrated agent from a template is refused
    - [x] update can't change or clear `TemplateId`
    - [x] duplicates of template list items are removed on save
- [x] Integration test: an agent with `TemplateId` saves and loads on SQLite
- [x] Version history compares `TemplateId` changes
- [x] `dotnet test Umbraco.AI.Agent/Umbraco.AI.Agent.slnx`

#### Manual Verification

- [ ] Migration applies on a fresh demo site and on an existing one, SQLite and SQL Server
- [ ] Swagger: `POST /agent` with `templateId` creates an agent; `GET` returns `templateStatus: linked` and the template's values in `template`
- [ ] Existing agents read `templateStatus: none`

---

## Phase 3: Linked agents run with template values

> **Built 02-12-2026.** As planned, plus two call sites the plan didn't list: the agent test feature
> (`AgentTestFeature`, which shows the system message in test transcripts) and Automate's
> `AgentOutputSchemaHelper` (output schema binding for the Run Agent action). See
> [BUILD-LOG.md](BUILD-LOG.md).

The `GetEffective…` extensions and the call sites that switch to them (ARCHITECTURE §3).

```diff
 Umbraco.AI.Agent/src/Umbraco.AI.Agent.Core/
 ├── Templates/AIAgentTemplateExtensions.cs        ~ + GetEffectiveStandardConfig(), GetEffectiveStarterPrompts()
 ├── Chat/AIAgentFactory.cs                        ~ instructions + output schema from effective config
 ├── Agents/AIAgentToolHelper.cs                   ~ backend + frontend tool lists from effective config
 ├── Agents/AIAgentService.cs                      ~ GetAllowedToolIdsAsync / IsToolAllowedAsync pass templates through
 ├── Agents/AIStarterPromptSuggester.cs            ~ suggest from effective instructions
 └── Agents/AIAgentService.cs (run preparation)    ~ ContextKeys.KnowledgeSetIds from effective config (from #848)
 Umbraco.AI.Agent.Web/Api/Management/Agent/Mapping/AgentMapDefinition.cs
                                                   ~ starter prompts for Copilot/surface lists use the effective set
```

Starter prompts need care: the editor response returns the site's own prompts plus
`template.starterPrompts`. Responses used by chat surfaces return the effective set. Find every
mapping that feeds Copilot and Copilot Workspace before changing it.

`AIAgentToolHelper` is internal, so its signatures can change freely. Pass the template
collection in, the same way it already takes `AIToolCollection`.

Commit: `feat(agent): Run linked agents with their template's values`

### Validation

#### Automated Verification

- [x] Unit tests for each combining rule:
    - [x] instructions: template only, site only, both
    - [x] list union with de-duplication, template items first
    - [x] starter prompts: site prompts replace the template's
    - [x] output schema: the template's wins when set
    - [x] unlinked agents unchanged
- [x] One test per call site with a linked agent, checking that the template's value reaches the result
- [x] Per-user-group tool deny still removes a template tool
- [x] `dotnet test Umbraco.AI.Agent/Umbraco.AI.Agent.slnx`

#### Manual Verification (Anthropic connection)

- [ ] Create from "SEO Reviewer" via Swagger, add one line of site instructions, and ask Copilot what its instructions say: both parts are used
- [ ] The template's tool scope is available without the site adding it
- [ ] Copilot's empty state shows the template's starter prompts; after setting site prompts, only those show

---

## Phase 4: Template missing

> **Built 03-12-2026.** As planned, except:
> - the refusal is a 409 Conflict;
> - the check sits in the shared surface rule (`AIAgentScopeValidator.IsAgentAvailableOnSurface`), so
>   selection, explicitly named agents and Copilot Workspace all get it from one place;
> - the agent list filtered to active agents (`GET /agents?isActive=true`, which Copilot and the agent
>   picker read) also leaves these agents out, in the database query.
>
> See [BUILD-LOG.md](BUILD-LOG.md).

```diff
 Umbraco.AI.Agent/src/Umbraco.AI.Agent.Core/
+├── Templates/AIAgentTemplateNotInstalledException.cs
+├── Templates/AIAgentTemplateNotInstalledProblem.cs  + problem response, like Agents/AIAgentNotAvailableProblem
 ├── Agents/AIAgentService.cs                      ~ ResolveActiveAgentAsync: throw when Missing (next to IsActive)
 │                                                   GetAgentsBySurfaceAsync: leave out Missing
 ├── Agents/Selection/AIAgentSelectionService.cs   ~ leave out Missing
 Umbraco.AI.Agent.Copilot.Workspace/src/…/Agents/CopilotWorkspaceAgentAvailability.cs
                                                   ~ leave out Missing
```

Commit: `feat(agent): Make agents unavailable when their template is missing`.
Copilot Workspace changes go in a separate `feat(copilot-workspace): …` commit.

### Validation

#### Automated Verification

- [x] Unit tests:
    - [x] running a Missing agent throws the new exception
    - [x] surface listing leaves it out
    - [x] selection leaves it out
    - [x] Copilot Workspace availability leaves it out
- [x] `dotnet test` for `Umbraco.AI.Agent.slnx` and `Umbraco.AI.Agent.Copilot.Workspace.slnx`

#### Manual Verification

- [ ] Rename the sample template's ID in the demo site and restart:
    - [ ] the agent is gone from Copilot
    - [ ] `GET /agent/{id}` returns `templateStatus: missing`
    - [ ] running it returns the problem response, not a 500

---

## Phase 5: Detach

> **Built 03-12-2026.** As planned, except:
> - `DetachAgentFromTemplateAsync` returns `Task<AIAgent?>`, null when there's no such agent (the
>   design said `Task<AIAgent>`), like the other by-ID methods;
> - the internal save path is `IAIAgentVersionRestorer`, which rollback uses;
> - a template's starter prompts are held to the agent limits (first 4, none over 200 characters)
>   wherever they're used, so detaching from a template with more can't fail.
>
> The client isn't regenerated yet: that needs the demo site (Phase 6). See [BUILD-LOG.md](BUILD-LOG.md).

```diff
 Umbraco.AI.Agent/src/
 ├── Umbraco.AI.Agent.Core/Agents/IAIAgentService.cs   ~ + DetachAgentFromTemplateAsync (default impl throws NotSupportedException)
 ├── Umbraco.AI.Agent.Core/Agents/AIAgentService.cs    ~ write effective values into own fields, clear TemplateId,
 │                                                       save through the normal path (notifications, audit, version)
 └── Umbraco.AI.Agent.Web/Api/Management/Agent/Controllers/
+    └── DetachAgentController.cs                      + POST /agent/{id}/detach, same permission as update
```

When the template is missing, detach keeps only the site's values.

Clearing `TemplateId` breaks the "update can't change it" rule from Phase 2. Detach clears it
through an internal save path, so the public update path keeps that rule.

Then regenerate the client.

Commit: `feat(agent): Detach agents from their template`

### Validation

#### Automated Verification

- [x] Unit tests:
    - [x] detach copies the combined values for instructions, lists, starter prompts and output schema
    - [x] detach with the template missing keeps only the site's values
    - [x] Saving/Saved notifications fire
    - [x] a new version is created
    - [x] rolling back past a detach restores `TemplateId`
- [x] `dotnet test Umbraco.AI.Agent/Umbraco.AI.Agent.slnx`

#### Manual Verification

- [ ] Detach via Swagger:
    - [ ] the agent behaves the same in Copilot
    - [ ] `templateStatus` is `none`
    - [ ] version history shows the change

---

## Phase 6: Backoffice: create from template

> **Built 03-12-2026.** As planned, except:
> - the new route is registered in the workspace context's routes, where the other create routes live;
> - the collection's Create button gets a "From template..." item, which opens the same modal;
> - the template list endpoint now also returns each template's default surfaces, for the scaffold.
>
> The API client additions are hand-written and marked `TODO(stopgap)`, the user's choice, because no
> demo site could run where this was built (Node 22). Regenerate the client and do the manual checks
> on a dev machine. See [BUILD-LOG.md](BUILD-LOG.md).

```diff
 Umbraco.AI.Agent/src/Umbraco.AI.Agent.Web.StaticAssets/Client/src/agent/
 ├── entity-actions/agent-create.action.ts        ~ open the options modal when workflows OR templates exist
 ├── modals/create-options/…                      ~ + "From template" choice listing GET /agent/templates
 │                                                  (with warnings shown)
 ├── workspace/agent/paths.ts + manifests.ts      ~ + create/template/:templateId route
 ├── workspace/agent/agent-workspace.context.ts   ~ scaffold from the template: name, description, alias,
 │                                                  surfaces; send templateId on create
 └── repository/…                                 ~ template list call (mirror the workflow list)
```

Mirror how the workflow list feeds the create-options modal today. Don't add a separate install
wizard.

Commit: `feat(agent): Create agents from a template in the backoffice`

### Validation

#### Automated Verification

- [x] `npm run build:core && npm run build:agent`
- [x] `npx prettier --check` on changed files

#### Manual Verification

- [ ] Create → "From template" → SEO Reviewer:
    - [ ] name and alias start from the template
    - [ ] pick a profile and save
    - [ ] the agent opens as linked
- [ ] A site with no workflows still gets the modal when templates exist
- [ ] Creating the same template twice works when the second alias is different

---

## Phase 7: Backoffice: editing a linked agent

```diff
 Umbraco.AI/src/Umbraco.AI.Web.StaticAssets/Client/src/tool/components/
 ├── tool-picker/tool-picker.element.ts                  ~ + lockedValues (lock icon, no remove, not in value)
 └── (tool scope permissions component)                  ~ + lockedValues
 Umbraco.AI.Agent/src/Umbraco.AI.Agent.Web.StaticAssets/Client/src/agent/
+├── components/agent-instructions-input/…               + read-only template block + umb-input-markdown, one border
 ├── components/agent-starter-prompts-editor/…           ~ template prompts read-only + Customise / Use template prompts
 ├── workspace/agent/views/agent-details-workspace-view  ~ use the instructions input; lock output schema
 ├── workspace/agent/views/agent-governance-workspace-view ~ pass lockedValues to tool pickers
 ├── workspace/agent/agent-workspace-editor.element.ts   ~ "From template: X" tag; missing-template warning box
 ├── entity-actions/agent-detach.action.ts + manifests   + Detach, confirm dialog ("can't be undone"),
 │                                                         only when linked or missing
 └── collection/…                                        ~ linked / missing badge
 Umbraco.AI/…/knowledge-set/components/knowledge-set-picker/ ~ + lockedValues (from #848)
```

**The tool pickers are in the core package**, so this phase changes `Umbraco.AI` too. Make that a
separate `feat(frontend): …` commit. Core and Agent ship together in the first v19 release, so the
Agent package's minimum `Umbraco.AI` version (NuGet range in `Directory.Packages.props`, npm peer
range for `@umbraco-ai/core`) only needs checking, not raising, unless core ships first.

Commits: `feat(frontend): Support locked values in tool pickers`, then
`feat(agent): Show template values locked in the agent editor`.

### Validation

#### Automated Verification

- [x] `npm run build` (core first)
- [x] Vitest for `lockedValues` in the core tool picker: locked items are rendered, are kept out of `value`, and can't be removed
- [x] `npx prettier --check` on changed files

#### Manual Verification

- [ ] Linked agent:
    - [ ] the template instructions show read-only above the site's own text, and look like one box
    - [ ] typing, pasting and undo in the site text behave normally
- [ ] Template tools and scopes show locked; site-added ones can be removed
- [ ] Starter prompts:
    - [ ] the template's show until "Customise"
    - [ ] "Use template prompts" restores them
- [ ] Output schema is read-only when the template sets one
- [ ] Detach:
    - [ ] the confirm dialog says it can't be undone
    - [ ] afterwards every field is editable and the tag is gone
- [ ] Template missing: the warning box and Detach show in the editor, and the badge shows in the collection
- [ ] An unlinked agent's editor is unchanged

**Built.** Two changes from the plan above:
- The missing-template warning box is at the top of the Details view, not above every view:
  `umb-workspace-editor`'s default slot is deprecated and replaces the views. The header shows a
  "Template missing" tag on every view.
- Detach is only in the editor's ⋯ menu (a workspace condition), not in the collection's row menu.

---

## Phase 8: Deploy

```diff
 Umbraco.AI.Agent.Deploy/src/Umbraco.AI.Agent.Deploy/
 ├── Artifacts/AIAgentArtifact.cs                         ~ + TemplateId
 └── Connectors/ServiceConnectors/UmbracoAIAgentServiceConnector.cs
                                                          ~ write and read TemplateId; not a dependency
```

Import goes through `IAIAgentUnrestrictedWriter`. Check that it can set `TemplateId` on an existing
agent, which the normal update path can't (Phase 2). That's the one place the import needs a way
around the update rule.

Commit: `feat(agent-deploy): Carry an agent's template link through Deploy`

### Validation

#### Automated Verification

- [x] Artifact round-trip test with and without `TemplateId`
- [x] `dotnet test Umbraco.AI.Agent.Deploy/Umbraco.AI.Agent.Deploy.slnx`

#### Manual Verification

- [ ] Export a linked agent:
    - [ ] import into an environment with the template: it's linked
    - [ ] import into one without it: it shows as template missing

---

## Phase 9: Docs

```text
Umbraco.Docs (19/ai-in-umbraco/)
  agents page     + Creating an agent from a template; what's locked, what can be added; Detach
  extending page  + Writing an agent template: IAIAgentTemplate, embedded instructions, pairing
                    with tool scopes and knowledge sets, startup warnings
```

No v18 or v17 port: templates need per-agent knowledge sets, a breaking change that only lands in
v19.

### Validation

- [ ] Docs PR open against `umbraco/UmbracoDocs`, under `19/ai-in-umbraco/`

---

## Not in this plan

- Guardrails shipped by templates (follow-up feature: guardrails defined in code).
- Orchestrated-agent templates, multi-agent templates, settings asked for at install time.
- `AIInlineAgentBuilder.FromTemplate(id)`.
- Per-agent knowledge sets themselves (PR #848; see Prerequisite).

## Open Questions

- ~~**Release order with the knowledge prerequisite.**~~ **Resolved 02-12-2026:** both ship in v19.
  The knowledge change is breaking, so templates follow it to v19.
