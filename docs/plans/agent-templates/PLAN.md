---
feature: agent-templates
repo: Umbraco.AI
base: v18/dev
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

**Per-agent knowledge sets** are being built separately. Every phase here works without it, except
where marked **(needs knowledge prerequisite)**. Those steps are small and can land after it,
without reordering the phases.

## Implementation Overview

- [ ] Phase 0: Worktree
- [ ] Phase 1: Templates defined and listed
- [ ] Phase 2: Create a linked agent (storage, service, API)
- [ ] Phase 3: Linked agents run with template values
- [ ] Phase 4: Template missing
- [ ] Phase 5: Detach
- [ ] Phase 6: Backoffice: create from template
- [ ] Phase 7: Backoffice: editing a linked agent
- [ ] Phase 8: Deploy
- [ ] Phase 9: Docs and v17 port

Phases 1 to 5 are backend and can be tested through the API alone. Phases 6 and 7 can't start
before the Phase 2 API is in, because they need the regenerated client. Phase 8 can run in parallel
with 6 and 7.

---

## Phase 0: Worktree

```text
EnterWorktree  name: agent-templates     → branch v18/topic/agent-templates from origin/v18/dev
npm install                              (repo root, never a nested Client/)
```

This plan was written on `claude/peaceful-archimedes-hzazkb` (PR #847, docs only). Build on a fresh
`v18/topic/agent-templates` branch, and bring the plan files across with it.

---

## Phase 1: Templates defined and listed

The template type, its discovery, startup checks, a list endpoint, and the demo-site sample. Nothing
uses templates yet.

```diff
 Umbraco.AI.Agent/src/
 ├── Umbraco.AI.Agent.Core/Templates/                       + new folder
+│   ├── IAIAgentTemplate.cs                                + interface (see ARCHITECTURE §1)
+│   ├── AIAgentTemplateAttribute.cs                        + (id, name)
+│   ├── AIAgentTemplateBase.cs                             + empty defaults, ReadEmbeddedResource()
+│   ├── AIAgentTemplateCollection.cs                       + lookup by id, Warnings per template
+│   └── AIAgentTemplateCollectionBuilder.cs                + discovery, duplicate-id: first wins + warning
 ├── Umbraco.AI.Agent.Core/Configuration/
+│   └── UmbracoBuilderExtensions.cs                        ~ register the builder next to workflows
 ├── Umbraco.AI.Agent.Web/Api/Management/AgentTemplate/    + new folder
+│   ├── Controllers/AllAgentTemplateController.cs          + GET /agent-templates
+│   ├── Models/AgentTemplateResponseModel.cs               + id, name, description, icon, warnings
+│   └── Mapping/AgentTemplateMapDefinition.cs
 scripts/templates/UmbracoAISeedData.cs                    ~ + SeoReviewerAgentTemplate (no agent seeded)
```

**Startup checks** run once, when the collection is first used, not in the builder. Tool and
knowledge collections may not be complete while the builder runs. The checks cover unknown tool
IDs, tool scopes and knowledge set IDs, more than 4 starter prompts, and empty instructions. Each
problem is logged as a warning and kept on the collection for the API. A template with warnings
can still be used.

Commit: `feat(agent): Add agent templates defined in code`

### Validation

#### Automated Verification

- [ ] `dotnet build Umbraco.AI.Agent/Umbraco.AI.Agent.slnx`
- [ ] Unit tests: discovery, duplicate IDs, each startup warning, `ReadEmbeddedResource`
- [ ] `dotnet test Umbraco.AI.Agent/Umbraco.AI.Agent.slnx`

#### Manual Verification

- [ ] Demo site: `GET /agent-templates` in Swagger lists "SEO Reviewer" with no warnings
- [ ] Changing the sample to point at a made-up tool scope shows a warning in the log and in the response

---

## Phase 2: Create a linked agent (storage, service, API)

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

- [ ] `dotnet build Umbraco.AI.Agent/Umbraco.AI.Agent.slnx`
- [ ] Unit tests (service):
    - [ ] create with an unknown template is refused
    - [ ] create of an orchestrated agent from a template is refused
    - [ ] update can't change or clear `TemplateId`
    - [ ] duplicates of template list items are removed on save
- [ ] Integration test: an agent with `TemplateId` saves and loads on SQLite
- [ ] Version history compares `TemplateId` changes
- [ ] `dotnet test Umbraco.AI.Agent/Umbraco.AI.Agent.slnx`

#### Manual Verification

- [ ] Migration applies on a fresh demo site and on an existing one, SQLite and SQL Server
- [ ] Swagger: `POST /agent` with `templateId` creates an agent; `GET` returns `templateStatus: linked` and the template's values in `template`
- [ ] Existing agents read `templateStatus: none`

---

## Phase 3: Linked agents run with template values

The `GetEffective…` extensions and the call sites that switch to them (ARCHITECTURE §3).

```diff
 Umbraco.AI.Agent/src/Umbraco.AI.Agent.Core/
 ├── Templates/AIAgentTemplateExtensions.cs        ~ + GetEffectiveStandardConfig(), GetEffectiveStarterPrompts()
 ├── Chat/AIAgentFactory.cs                        ~ instructions + output schema from effective config
 ├── Agents/AIAgentToolHelper.cs                   ~ backend + frontend tool lists from effective config
 ├── Agents/AIAgentService.cs                      ~ GetAllowedToolIdsAsync / IsToolAllowedAsync pass templates through
 ├── Agents/AIStarterPromptSuggester.cs            ~ suggest from effective instructions
 └── (knowledge set resolver)                      ~ effective KnowledgeSetIds (needs knowledge prerequisite)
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

- [ ] Unit tests for each combining rule:
    - [ ] instructions: template only, site only, both
    - [ ] list union with de-duplication, template items first
    - [ ] starter prompts: site prompts replace the template's
    - [ ] output schema: the template's wins when set
    - [ ] unlinked agents unchanged
- [ ] One test per call site with a linked agent, checking that the template's value reaches the result
- [ ] Per-user-group tool deny still removes a template tool
- [ ] `dotnet test Umbraco.AI.Agent/Umbraco.AI.Agent.slnx`

#### Manual Verification (Anthropic connection)

- [ ] Create from "SEO Reviewer" via Swagger, add one line of site instructions, and ask Copilot what its instructions say: both parts are used
- [ ] The template's tool scope is available without the site adding it
- [ ] Copilot's empty state shows the template's starter prompts; after setting site prompts, only those show

---

## Phase 4: Template missing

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

- [ ] Unit tests:
    - [ ] running a Missing agent throws the new exception
    - [ ] surface listing leaves it out
    - [ ] selection leaves it out
    - [ ] Copilot Workspace availability leaves it out
- [ ] `dotnet test` for `Umbraco.AI.Agent.slnx` and `Umbraco.AI.Agent.Copilot.Workspace.slnx`

#### Manual Verification

- [ ] Rename the sample template's ID in the demo site and restart:
    - [ ] the agent is gone from Copilot
    - [ ] `GET /agent/{id}` returns `templateStatus: missing`
    - [ ] running it returns the problem response, not a 500

---

## Phase 5: Detach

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

- [ ] Unit tests:
    - [ ] detach copies the combined values for instructions, lists, starter prompts and output schema
    - [ ] detach with the template missing keeps only the site's values
    - [ ] Saving/Saved notifications fire
    - [ ] a new version is created
    - [ ] rolling back past a detach restores `TemplateId`
- [ ] `dotnet test Umbraco.AI.Agent/Umbraco.AI.Agent.slnx`

#### Manual Verification

- [ ] Detach via Swagger:
    - [ ] the agent behaves the same in Copilot
    - [ ] `templateStatus` is `none`
    - [ ] version history shows the change

---

## Phase 6: Backoffice: create from template

```diff
 Umbraco.AI.Agent/src/Umbraco.AI.Agent.Web.StaticAssets/Client/src/agent/
 ├── entity-actions/agent-create.action.ts        ~ open the options modal when workflows OR templates exist
 ├── modals/create-options/…                      ~ + "From template" choice listing GET /agent-templates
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

- [ ] `npm run build:core && npm run build:agent`
- [ ] `npx prettier --check` on changed files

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
 (knowledge set picker)                                  ~ lockedValues (needs knowledge prerequisite)
```

**The tool pickers are in the core package**, so this phase changes `Umbraco.AI` too. Make that a
separate `feat(frontend): …` commit. Raise the Agent package's minimum `Umbraco.AI` version (NuGet
range in `Directory.Packages.props`, npm peer range for `@umbraco-ai/core`) to the release that
ships `lockedValues`.

Commits: `feat(frontend): Support locked values in tool pickers`, then
`feat(agent): Show template values locked in the agent editor`.

### Validation

#### Automated Verification

- [ ] `npm run build` (core first)
- [ ] Vitest for `lockedValues` in the core tool picker: locked items are rendered, are kept out of `value`, and can't be removed
- [ ] `npx prettier --check` on changed files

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

- [ ] Artifact round-trip test with and without `TemplateId`
- [ ] `dotnet test Umbraco.AI.Agent.Deploy/Umbraco.AI.Agent.Deploy.slnx`

#### Manual Verification

- [ ] Export a linked agent:
    - [ ] import into an environment with the template: it's linked
    - [ ] import into one without it: it shows as template missing

---

## Phase 9: Docs and v17 port

```text
Umbraco.Docs (18/ai-in-umbraco/, then 17/)
  agents page     + Creating an agent from a template; what's locked, what can be added; Detach
  extending page  + Writing an agent template: IAIAgentTemplate, embedded instructions, pairing
                    with tool scopes and knowledge sets, startup warnings

v17 line
  port per the Backport Workflow in CLAUDE.md, branch v17/topic/agent-templates from v17/dev
  migrations created on that line's own branch
```

Both v17 and v18 are in active support. **Confirm the port with the user** before treating the work
as done.

### Validation

- [ ] Docs PR open against `umbraco/UmbracoDocs`
- [ ] On the v17 branch: `dotnet test` and `npm test` pass; migrations apply on a fresh v17 demo site
- [ ] Phase 3 and 7 manual checks repeated on v17

---

## Not in this plan

- Guardrails shipped by templates (follow-up feature: guardrails defined in code).
- Orchestrated-agent templates, multi-agent templates, settings asked for at install time.
- `AIInlineAgentBuilder.FromTemplate(id)`.
- Per-agent knowledge sets themselves (separate work; see Prerequisite).

## Open Questions

- **Release order with the knowledge prerequisite:** ship templates first, with the knowledge steps
  added later, or wait for both? A template without knowledge is still useful (instructions, tools,
  starter prompts), so shipping first is possible.
