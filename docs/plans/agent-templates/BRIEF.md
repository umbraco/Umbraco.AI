# Brief

> **Target:** v19 (`v19/dev`). Depends on per-agent knowledge sets, a breaking change that
> lands in v19.

## Problem

We've been asked how a site could install agents already set up for a specific job, such as an
SEO specialist, an accessibility reviewer or a commerce merchandiser. Each one needs **specialist
knowledge**, not just a well-worded prompt.

Today every agent is built by hand in the backoffice: instructions, tools, contexts and starter
prompts. A package author can ship tools (`IAITool`), knowledge (`IAIKnowledgeSet`) and workflows
(`IAIAgentWorkflow`), but has no way to ship _the agent that uses them_. So every site that installs
a package has to rebuild the same agent from the docs, and it drifts as the package changes.

**Success looks like:** a developer installs a NuGet package, opens the Agents section and picks
"Install from template". They choose the SEO Specialist and set a profile and user groups. The
result is an ordinary agent that already has its instructions, tool scopes, starter prompts and its
own knowledge, and only that knowledge. The site can add to the agent, and a package upgrade
reaches the agent automatically without losing those additions.

## What we have to build on

- **`AIAgent` is already portable.** Instructions, tool IDs and scopes, context IDs, guardrails,
  surfaces, scope and starter prompts all live on the entity. `new AIAgent(Guid id)` gives a stable
  ID across environments, and `DeterministicGuid` exists for deriving one.
- **Knowledge sets** (`Umbraco.AI.Core/Contexts/KnowledgeSets/`) are code-defined, ship in packages,
  are discovered at startup, and are loaded only when the model asks for them (`OnDemand` +
  `get_context_resource`). This is the right home for specialist knowledge.
- **Code-defined plugins share one pattern:** an attribute, an `IDiscoverable` interface and a
  collection builder (workflows, surfaces, tool scopes, knowledge sets). A template should follow it.
- **Inline agents** (`AIInlineAgentBuilder`) show that an agent can be described entirely in code.
  They just aren't listed or persisted.
- **Deploy** already serialises agents and imports them with `IAIAgentUnrestrictedWriter`.

## Prerequisite: per-agent knowledge (separate piece of work)

Every installed knowledge set is switched on for every agent (`KnowledgeSetContextResolver`
iterates all of them). Install two specialists and each sees the other's knowledge. Before
templates make sense, an agent must be able to say which knowledge sets it uses. One possible
shape: an opt-in/global flag on the set, plus `KnowledgeSetIds` on `AIStandardAgentConfig`.

**This is being designed separately.** It's worth doing whether or not templates ship. This brief
assumes that an agent can reference knowledge set IDs, whatever the final shape turns out to be.

## Approaches considered

### 1. Agent templates in code: blueprints you install once

A package ships an `IAIAgentTemplate`, found like other plugins:

```csharp
[AIAgentTemplate("umbraco-seo-specialist", "SEO Specialist")]
public class SeoSpecialistTemplate : AIAgentTemplateBase
{
    public override string Instructions => Resources.SeoInstructions;   // embedded .md
    public override IReadOnlyList<string> ToolScopeIds => ["content-read", "seo"];
    public override IReadOnlyList<string> KnowledgeSetIds => ["umbraco-seo"];
    public override IReadOnlyList<string> SurfaceIds => ["copilot"];
    public override IReadOnlyList<AIStarterPrompt> StarterPrompts => [/* ... */];
}
```

Installing creates a normal `AIAgent` with an ID derived from the template ID. The user supplies
the parts a package can't know, which are the profile and user groups. The agent records its
`TemplateId` and stays linked to the template (see [Linked agents](#linked-agents)).

- **Pros:** fits existing patterns. Tools, knowledge and instructions ship together in one versioned
  package. Admins can still customise the agent. The result is a normal agent, so permissions,
  selection, versioning, Copilot and Deploy all work as they do today.
- **Cons:** only developers can write templates. Needs a clear rule for what happens to an edited
  agent when its template changes.

### 2. Agent packs as data: import a bundle

A zip or JSON manifest holding the agent, its contexts and resources, and markdown knowledge files.
It's imported from a backoffice dialog or picked up from `App_Data` at startup, and could reuse
the Deploy serialisers.

- **Pros:** non-developers can write packs. Packs are easy to share, can sit in a marketplace, and
  can be exported from a site that already works.
- **Cons:** a pack can't contain code, so it can't bring new tools, and a specialist is often only
  as good as its tools. Knowledge is copied into the database once and goes stale. Updates mean
  re-importing and resolving conflicts. It also commits us to a second public file format
  alongside Deploy.

### 3. Managed agents: defined in code, always current, read-only

The package registers a complete agent definition. It shows in the backoffice as a locked
"Managed" agent. Admins can change only site-specific settings: profile, user groups, active.

- **Pros:** never drifts from the package. The vendor can promise behaviour. Upgrades need no
  merge.
- **Cons:** no customisation, which customers will ask for straight away. Needs a mixed read
  path that combines code-defined and database agents, which affects listing, selection,
  permissions, versioning and Deploy. It goes against "the backoffice owns configuration".

## Recommendation

**Approach 1: templates in code, with installed agents linked to their template.**

1. **Templates in code.** They match how Umbraco.AI handles every other plugin, and keep tools,
   knowledge and instructions in one versioned package. Installing creates an ordinary agent row,
   so listing, selection, permissions and Deploy need no second read path.
2. **Linked, additions only.** While linked, the template's values are locked and the site can
   only add to them. Package upgrades reach the agent automatically. This gives Approach 3's
   "always current" promise without taking customisation away.
3. **Detach is the way out, and it's permanent.** It turns the agent into an ordinary agent that
   the site fully owns.
4. **Approach 2 later, if wanted.** A data pack can become an export format built on templates
   if there's demand for a marketplace or non-developer authoring. It doesn't need its own model.

## Linked agents

An agent installed from a template stores **only `TemplateId`**, plus the site's own additions in
the agent's existing fields. There's no stored template version, baseline or snapshot.

**When the agent runs**, its effective settings are the template's values plus the site's
additions, worked out on each run. A package upgrade changes the template, so every linked agent
picks up the change on its next run, the same as any other code change in a package. No upgrade
job, no diffs, no merge UI.

| Field                                                     | While linked                                                                                                      |
| --------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------- |
| Instructions                                              | Template text is fixed; the site can append its own. When the agent runs: template text, a blank line, site text. |
| Tool IDs, tool scopes, knowledge sets                     | Template items are locked; the site can add more and remove its own.                                              |
| Starter prompts                                           | **The one field the site can replace.** If the site sets any, they replace the template's set (limit stays 4).    |
| Output schema                                             | Fully locked; adding to a schema doesn't make sense.                                                              |
| Profile, user groups, contexts, guardrails, scope, active | Site-owned, edited as on any agent.                                                                               |
| Surfaces, name, description, alias                        | Site-owned; start from the template's values when the agent is created.                                           |

The site can't remove a template's tool while linked, but can still turn it off per user group
(`AIAgentUserGroupPermissions`) without detaching.

**Editor**

- **Pickers:** template items show with a lock icon and no remove button. Site-added items behave
  as normal. The pickers are our own components, so this is a read-only flag on each item.
- **Instructions:** one bordered box. The template text sits at the top as a muted, read-only
  block, with a normal editable text area below it. Not a single text area with a locked
  region: cursor, selection, paste and undo all fight against that.
- **Linked badge:** the editor shows which template the agent is linked to, with a Detach action.

**Detach**

- Behind a confirm dialog that says it can't be undone. The effective values (template plus
  additions) are copied into the agent's own fields and `TemplateId` is cleared. The agent is then
  an ordinary agent.
- The pre-detach state is kept in the agent's version history. There is no re-link.

**Template missing** (package removed, or a Deploy target without the package)

- The agent keeps its `TemplateId` and becomes **unavailable**, with a clear status: "Template
  `umbraco-seo-specialist` isn't installed".
- Detach is still allowed, with a warning that only the site's additions will be kept and that
  reinstalling the package first keeps the template's values. An admin can always rescue the
  agent.
- **No template cache.** Storing a snapshot for this case was rejected: most of it (tool scopes,
  knowledge sets) would point at things the same package removed, and it would need a migration
  and a background writer kept out of version history.

### How specialist knowledge is layered

| Layer                 | Carries                                                                       | Mechanism                                                    |
| --------------------- | ----------------------------------------------------------------------------- | ------------------------------------------------------------ |
| Instructions          | Role, method, when to look things up                                          | Template `Instructions` (embedded markdown)                  |
| Knowledge             | Reference material, read when needed                                          | Knowledge sets referenced by the agent                       |
| Tools                 | Specialist checks and actions (e.g. "score this page", "validate schema.org") | `IAITool` + tool scopes shipped in the package               |
| Large corpora (later) | Material too big to return whole                                              | Knowledge set backed by `Umbraco.AI.Search` vector retrieval |

## Non-goals (v1)

- Data-only agent packs or a marketplace format (Approach 2).
- Read-only, code-only agents with no database row (Approach 3 as its own system).
- Settings asked for at install time (brand name, target locale). The template should be built so
  these can be added later.
- Template changes for detached agents: no diffs, baselines or "template updated" notices.
- Re-linking a detached agent.
- Removing or editing template items while linked (other than replacing starter prompts).
- Per-agent knowledge scoping itself, which is designed separately (see Prerequisite).
- **Guardrails shipped by templates:** a follow-up feature. Database guardrails already move
  between environments with Deploy (`AIGuardrailArtifact`), but a template can't point at a
  database guardrail ID. The likely shape is guardrails defined in code (`IAIGuardrailDefinition`,
  discovered like knowledge sets) with a new resolver next to `ProfileGuardrailResolver`.

## Open questions

Resolved in [ARCHITECTURE.md](ARCHITECTURE.md) and the [decision log](DECISION-LOG.md):
orchestrated and multi-agent templates are out of v1, install-time settings are out of v1,
`TemplateId` travels with Deploy without an extra warning, and a template can be installed more
than once (agents get ordinary random IDs).
