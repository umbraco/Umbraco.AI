# Architecture

> **Target:** v19 (`v19/dev`). Code references checked against `v19/dev` on 02-12-2026.

How agent templates fit into `Umbraco.AI.Agent`. Read [BRIEF.md](BRIEF.md) for the why, and
[DECISION-LOG.md](DECISION-LOG.md) for the dated decisions this design rests on.

## Shape in one paragraph

A package ships an `IAIAgentTemplate` class, discovered at startup into an
`AIAgentTemplateCollection`. Creating an agent from a template saves an ordinary `AIAgent` row
with a new `TemplateId` column. The row holds **only the site's own values**: its additions and the
site-owned fields. Nothing from the template is copied in. Wherever an agent _runs_, the template's
values are combined with the row's values through one set of `GetEffective…` extension methods.
Wherever an agent is _edited or moved_ (management API, Deploy, version history), the row is used
as-is, and the editor gets the template's values alongside it to show them locked.

## Prerequisite

Per-agent knowledge sets are built in PR #848 (`claude/relaxed-mayer-33ucbp`), and this work is
stacked on it. What it gives us:

- `AIStandardAgentConfig.KnowledgeSetIds`. Sets are opt-in: only assigned sets reach a run.
- `AIAgentService` copies the agent's `KnowledgeSetIds` into `ContextKeys.KnowledgeSetIds` while it
  prepares a run. Core's `KnowledgeSetContextResolver` reads that key. The resolver doesn't change;
  the service is the call site.
- `uai-knowledge-set-picker` in the core frontend (`knowledge-set/components/`).
- An upgrade seed that gives every set to agents created before the upgrade. Agents created from
  templates are always newer, so the seed never touches them.

## 1. Template definition (Core)

New folder `Umbraco.AI.Agent.Core/Templates/`, following the workflow and surface pattern
(attribute + `IDiscoverable` + collection builder):

```csharp
public interface IAIAgentTemplate : IDiscoverable
{
    string Id { get; }                    // immutable, e.g. "umbraco-seo-specialist"
    string Name { get; }
    string? Description { get; }
    string? Icon { get; }

    string Instructions { get; }          // markdown; usually an embedded resource
    IReadOnlyList<string> ToolIds { get; }
    IReadOnlyList<string> ToolScopeIds { get; }
    IReadOnlyList<string> KnowledgeSetIds { get; }
    IReadOnlyList<AIStarterPrompt> StarterPrompts { get; }
    JsonElement? OutputSchema { get; }

    // Install-time defaults only: copied into the row on create, then site-owned.
    IReadOnlyList<string> DefaultSurfaceIds { get; }
}
```

- `AIAgentTemplateAttribute(id, name)`, `AIAgentTemplateBase` (empty-list defaults plus a
  `ReadEmbeddedResource(name)` helper for instructions), `AIAgentTemplateCollection`,
  `AIAgentTemplateCollectionBuilder`, registered in `UmbracoBuilderExtensions` next to workflows.
- **No contexts and no guardrails.** Both are database entities with site-specific IDs, which a
  package can't reference. Knowledge sets cover what contexts would; guardrails are a follow-up.
- **Standard agents only.** Templates for orchestrated agents are out of v1.
- **Startup checks** (logged as warnings, and shown in the template list): unknown tool IDs, tool
  scopes or knowledge sets, more than 4 starter prompts, or duplicate template IDs (the first one
  wins). A broken template can still be installed, because a missing tool is dropped at run time
  today anyway.

## 2. Data model

| Change                                        | Where                                                                      |
| --------------------------------------------- | -------------------------------------------------------------------------- |
| `string? TemplateId { get; init; }`           | `AIAgent`. Set on create, never changed by update, cleared only by detach. |
| `TemplateId` column, `nvarchar(255)` null     | `AIAgentEntity`, `AIAgentEntityFactory`, `UmbracoAIAgentDbContext`         |
| Migration `UmbracoAIAgent_AddAgentTemplateId` | `Persistence.SqlServer` and `Persistence.Sqlite`                           |
| `TemplateId` in the version snapshot          | `AIAgentVersionableEntityAdapter`                                          |

No other new storage. The site's additions live in the fields that already exist
(`Instructions`, `AllowedToolIds`, `AllowedToolScopeIds`, `KnowledgeSetIds`, `StarterPrompts`,
`OutputSchema`).

**Agent IDs are ordinary random IDs**, not derived from the template ID. A site can create the same
template more than once (for example one per language), and Deploy already carries IDs between
environments.

## 3. Combining template and site values

### The rules

| Field                                                                                                                  | Effective value at run time                                     |
| ---------------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------- |
| Instructions                                                                                                           | template text + `"\n\n"` + site text (either side may be empty) |
| Tool IDs, tool scopes, knowledge sets                                                                                  | union of template and site lists, template first, de-duplicated |
| Starter prompts                                                                                                        | site prompts if there are any, otherwise the template's         |
| Output schema                                                                                                          | the template's if it defines one, otherwise the site's          |
| Everything else (profile, user groups, surfaces, contexts, guardrails, scope, tool permissions per user group, active) | the site's, unchanged                                           |

Per-user-group tool permissions (`AIAgentUserGroupPermissions`) apply after the union, as they do
today. That's how a site turns off a template tool without detaching.

### One seam: `GetEffective…` extensions

In `Templates/AIAgentTemplateExtensions.cs`, next to `GetStandardConfig()`:

```csharp
AIStandardAgentConfig? GetEffectiveStandardConfig(this AIAgent agent, AIAgentTemplateCollection templates);
IReadOnlyList<AIStarterPrompt> GetEffectiveStarterPrompts(this AIAgent agent, AIAgentTemplateCollection templates);
AIAgentTemplateStatus GetTemplateStatus(this AIAgent agent, AIAgentTemplateCollection templates); // None | Linked | Missing
```

`GetEffectiveStandardConfig` returns a **new** config object and never changes the agent, so raw
and effective values can't leak into each other. For an unlinked agent it returns
`GetStandardConfig()` unchanged. These methods take the collection as a parameter, the same way
`AIAgentToolHelper` already takes `AIToolCollection`.

**Why not combine the values when the agent is read?** Reads are shared. `GetAgentUnrestrictedAsync`
serves both Deploy (which needs the raw row) and run-time resolvers, and the management API maps
the same `AIAgent` the editor saves back. Combining on read would mean the editor saves template
values into the row, or that every save has to work out which values came from the template.
Combining where the agent is used keeps the row honest, at the cost of a known list of call sites.

### Call sites that switch to the effective values

| Call site                                                             | Reads                                                                                         |
| --------------------------------------------------------------------- | --------------------------------------------------------------------------------------------- |
| `Chat/AIAgentFactory.CreateStandardAgentAsync`                        | instructions, output schema                                                                   |
| `Agents/AIAgentToolHelper` (backend and frontend tool lists)          | tool IDs and scopes; called by the factory, `GetAllowedToolIdsAsync` and `IsToolAllowedAsync` |
| `AIAgentService` run preparation (sets `ContextKeys.KnowledgeSetIds`) | knowledge set IDs                                                                             |
| Agent → response mapping used by Copilot and surface listings         | starter prompts                                                                               |
| `AIStarterPromptSuggester` / `SuggestStartersAgentController`         | instructions (suggestions should know the whole role)                                         |

`AgentContextResolver` and `AgentGuardrailResolver` don't change, because contexts and guardrails
are site-owned. Each call site gets a test with a linked agent: the template's value must appear in
the result.

## 4. Template missing

`GetTemplateStatus` returns `Missing` when `TemplateId` is set but the collection doesn't have it
(the package was removed, or a Deploy target doesn't have it). A missing template makes the agent
**unavailable**:

- `ResolveActiveAgentAsync` (run, stream, AG-UI) throws a new `AIAgentTemplateNotInstalledException`,
  next to the existing `IsActive` check. The web layer maps it to a problem response, like
  `AIAgentNotAvailableProblem`.
- `GetAgentsBySurfaceAsync`, `AIAgentSelectionService` and `CopilotWorkspaceAgentAvailability`
  leave such agents out, so Copilot never offers one.
- The management API still returns the agent, with `templateStatus: "missing"`, so the editor can
  show why it's unavailable and offer detach.
- The run, stream, AG-UI and suggest-starters endpoints answer **409 Conflict** ("Agent template not
  installed"). The answer comes before an SSE stream starts. Copilot Workspace instead falls back to
  auto-selection, as it does for any other unavailable named agent.
- `GET /agents?isActive=true` leaves these agents out in the database query (as an `IN` over the
  installed template IDs), so its paging and totals stay right. The unfiltered list still includes
  them.

## 5. Service changes (`IAIAgentService` / `AIAgentService`)

- **Create:** `SaveAgentAsync` accepts a new agent with `TemplateId` set. It checks that the
  template exists (only on create; on update `TemplateId` is taken from the stored row, like
  `AgentType`) and that the agent is a standard agent.
- **De-duplicate on save:** for a linked agent, list items that the template already supplies are
  removed from the site's lists before saving. The row stays "additions only" even if an API client
  sends combined values.
- **Detach:** new `Task<AIAgent> DetachAgentFromTemplateAsync(Guid id, CancellationToken ct)`.
  Calls `GetEffectiveStandardConfig` and `GetEffectiveStarterPrompts`, writes the results into the
  agent's own fields, clears `TemplateId` and saves through the normal path, so Saving/Saved
  notifications, audit and a new version all happen. When the template is missing, only the
  site's values are kept. The interface member gets a default implementation that throws
  `NotSupportedException`, so third-party implementations still compile.
- **Rollback** restores whatever the version snapshot held, including `TemplateId`. Rolling back
  past a detach re-links the agent. This is accepted, because rollback restores the whole earlier
  state by design, and it's the only way to re-link.

## 6. Management API (`Umbraco.AI.Agent.Web`)

| Endpoint                                                                                  | Change                                                                                                                                                                                                                                                                     |
| ----------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `GET /agent/templates` (new `AllAgentTemplateController`, next to `GET /agent/workflows`) | Lists templates: id, name, description, icon, startup warnings                                                                                                                                                                                                             |
| `POST /agent` (`CreateAgentController`)                                                   | Request model gains optional `templateId`                                                                                                                                                                                                                                  |
| `GET /agent/{idOrAlias}`                                                                  | Response gains `templateId`, `templateStatus` (`none`/`linked`/`missing`) and `template`: the template's own values (name, instructions, tool IDs, scopes, knowledge sets, starter prompts, output schema) for locked display. `template` is null when unlinked or missing |
| `PUT /agent/{id}`                                                                         | `templateId` is not on the update model; it can't be changed                                                                                                                                                                                                               |
| `POST /agent/{id}/detach` (new `DetachAgentController`)                                   | Calls `DetachAgentFromTemplateAsync`; same permission as update                                                                                                                                                                                                            |
| Agent collection items                                                                    | Gain `templateId` and `templateStatus` for list badges                                                                                                                                                                                                                     |

The OpenAPI client is regenerated (`npm run generate-client`).

## 7. Backoffice

**Create.** `UaiAgentCreateEntityAction` already opens the create-options modal when workflows
exist. That modal gets a "From template" choice, which lists `GET /agent/templates`. It opens when
workflows _or_ templates exist. Choosing a template goes to the normal create workspace with the
template preselected (new route `create/template/:templateId`). The user fills in alias, name,
profile and user groups, and saves through the normal submit action. Name, description, alias and
surfaces start from the template. This keeps the standard workspace flow; there's no separate
install wizard.

**Editing a linked agent.** All in the existing views:

- **Details view, instructions:** a new `uai-agent-instructions-input` element. The template text
  is a muted, read-only block, with `umb-input-markdown` for the site's text below it, inside one
  border. The `template` part of the API response supplies the fixed text.
- **Pickers:** `uai-tool-picker`, `uai-tool-scope-permissions` and `uai-knowledge-set-picker` gain a
  `lockedValues` property. Locked items show a lock icon and no remove button, and aren't part of
  the picker's `value`. **All three pickers live in the core package (`Umbraco.AI.Web.StaticAssets`),
  so this is a core frontend change, and the Agent package's core dependency floor goes up.**
- **Starter prompts:** when the site has none, the template's are shown read-only with a
  "Customise" button that copies them in for editing. Once the site has its own, a "Use template
  prompts" button clears them.
- **Output schema:** read-only when the template defines one.
- **Workspace header:** a "From template: SEO Specialist" tag, and a Detach entity action with a
  confirm dialog that says it can't be undone.
- **Template missing:** a warning box at the top of the editor ("Template `umbraco-seo-specialist`
  isn't installed. This agent can't run until it is, or until you detach it.") and a badge in the
  collection.

## 8. Deploy (`Umbraco.AI.Agent.Deploy`)

The agent artifact gains `TemplateId`, written and read by `UmbracoAIAgentServiceConnector`. It
isn't a Deploy dependency: templates are code, like tool IDs, which aren't dependencies either.
An environment without the package imports the agent as "template missing". No extra Deploy
warning in v1.

## 9. Not in v1

- Inline agents from a template (`AIInlineAgentBuilder.FromTemplate(id)`). Easy to add later on
  the same `GetEffective…` methods.
- Settings asked for at install time.
- Orchestrated-agent templates and templates that create several agents.
- Guardrails shipped by templates.

## Packages touched

| Package                              | Work                                                                           |
| ------------------------------------ | ------------------------------------------------------------------------------ |
| `Umbraco.AI.Agent`                   | Core template types, `TemplateId`, migrations, combining, service, API, editor |
| `Umbraco.AI` (frontend only)         | `lockedValues` on the tool and tool-scope pickers                              |
| `Umbraco.AI.Agent.Deploy`            | `TemplateId` on the artifact                                                   |
| `Umbraco.AI.Agent.Copilot.Workspace` | Leave out agents whose template is missing                                     |

## Sample template

A sample template ships in the demo site, not in a package. The class goes into
`scripts/templates/UmbracoAISeedData.cs`, which both install scripts already copy into the demo
site, so no script changes are needed. It's discovered by its attribute like any package template.

- **Content:** a small "SEO Reviewer" with instructions, one built-in tool scope (content read),
  two starter prompts and, once the prerequisite lands, a small demo knowledge set.
- **The seed doesn't create an agent from it.** The create-from-template flow is the thing to test.
- **Existing demo sites** get it by copying the updated seed file over, or by regenerating the site.
