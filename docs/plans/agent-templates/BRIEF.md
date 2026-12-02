# Brief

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
own knowledge, and only that knowledge. When the package is upgraded, the site can take the new
version of the agent without losing its own edits, or is clearly told they differ.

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
the parts a package can't know, which are the profile and user groups. The agent records
`TemplateId` and `TemplateVersion`, so the backoffice can say when a template has changed.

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

**Approach 1, with linked knowledge and an optional "managed" mode borrowed from Approach 3.**

1. **Templates in code.** They match how Umbraco.AI handles every other plugin, and keep tools,
   knowledge and instructions in one versioned package. Installing creates an ordinary agent, so
   nothing downstream changes.
2. **Link knowledge, don't copy it.** The agent references the template's knowledge set IDs. A
   package upgrade updates the knowledge with no merge and without touching user edits.
3. **"Managed" is an install mode, not a second system.** The agent keeps its template link. While
   "sync with template" is on, instructions, tools and knowledge come from the template, so
   upgrades apply automatically. Editing any of those detaches the agent, and it becomes an
   ordinary agent with a "based on template X" note. That covers both customers who want it to
   just work and those who want to customise it, without a mixed read path.
4. **Approach 2 later, if wanted.** A data pack can become an export format built on templates
   if there's demand for a marketplace or non-developer authoring. It doesn't need its own model.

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
- Automatically merging template changes into an agent the user has detached.
- Per-agent knowledge scoping itself, which is designed separately (see Prerequisite).

## Open questions

1. **Template changes on an edited agent:** show a field-by-field diff to accept or reject, or just
   a "detached, template has changed" badge?
2. **Several agents in one template:** can a template install an orchestrated agent plus the
   sub-agents it uses, as one unit?
3. **Settings at install time:** do templates need any in v1, or can they wait?
4. **Uninstalling a package:** what happens to agents installed from a template that is no longer
   present? Probably keep them, marked as orphaned, with their knowledge references flagged.
5. **Deploy:** should the template link (`TemplateId`/`TemplateVersion`) and the sync flag travel
   with the agent between environments? This needs the template package installed on the target.
6. **Guardrails:** can a template recommend guardrails, given that guardrail IDs are site data?
