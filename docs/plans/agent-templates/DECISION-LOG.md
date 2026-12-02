# Decision Log

- 02-12-2026: Templates are defined in code (`IAIAgentTemplate`, discovered like knowledge sets and
  workflows). Data-only packs and read-only managed agents were rejected for v1: packs can't ship
  tools, and managed agents allow no customisation and need a second read path.
- 02-12-2026: An installed agent stays linked to its template and stores only `TemplateId`. The
  template's values are combined with the site's additions on each run, so package upgrades apply
  automatically.
- 02-12-2026: No stored template version, baseline snapshot or diff UI. Rejected as too heavy for
  the storage and the UI it needs.
- 02-12-2026: While linked, the site can only add. Template items are locked in pickers;
  instructions show the template text as read-only, with site text appended.
- 02-12-2026: Instructions editor is one bordered box with a read-only block above an editable text
  area, not one text area with a locked region (cursor, paste and undo fight against that).
- 02-12-2026: Starter prompts are the one field the site can replace. If the site sets any, they
  replace the template's set.
- 02-12-2026: Output schema is fully locked while linked.
- 02-12-2026: Detach is permanent. It copies the effective values into the agent and clears
  `TemplateId`; there is no re-link. The previous state stays in version history.
- 02-12-2026: No template cache. A missing template makes the agent unavailable, and detaching in
  that state keeps only the site's additions. Most cached values would point at tools and
  knowledge removed with the same package.
- 02-12-2026: Guardrails shipped by templates are a follow-up feature, likely as guardrails defined
  in code.
- 02-12-2026: Per-agent knowledge sets are a prerequisite, designed in a separate piece of work.
- 02-12-2026: Template values are combined with the row's values where the agent runs, through
  `GetEffective…` extension methods, not when it's read. Reads are shared by the editor, Deploy and
  run-time code, and combining on read would leak template values into saves.
- 02-12-2026: Templates have no contexts or guardrails: both are database entities with
  site-specific IDs. Knowledge sets replace contexts for shipped knowledge.
- 02-12-2026: Surfaces, name, description and alias are site-owned and start from the template on
  create. Surfaces are queried in the database, so template-only surfaces wouldn't list the agent.
- 02-12-2026: Output schema is locked only when the template defines one; otherwise it's site-owned.
- 02-12-2026: Agents get ordinary random IDs, and a template can be installed more than once.
  Deploy already carries IDs between environments.
- 02-12-2026: Orchestrated-agent templates, multi-agent templates and install-time settings are out
  of v1.
- 02-12-2026: Creating from a template uses the normal create workspace with the template
  preselected, reached from the existing create-options modal. No separate install wizard.
- 02-12-2026: `TemplateId` travels with Deploy and isn't a Deploy dependency. No extra warning in
  v1; the target shows the agent as "template missing".
- 02-12-2026: Rollback restores `TemplateId` with the rest of the snapshot, so rolling back past a
  detach re-links the agent. Accepted as the only way to re-link.
- 02-12-2026: A missing template makes the agent unavailable to run and hides it from surfaces and
  selection, but the editor still shows it with a warning and the Detach action.
- 02-12-2026: The first sample template ships in the demo site seed data
  (`scripts/templates/UmbracoAISeedData.cs`), not in a package. The seed doesn't create an agent
  from it, so the create-from-template flow gets tested.
- 02-12-2026: Targets v19 only. Per-agent knowledge sets are a breaking change and land in v19, and
  templates depend on them, so there's no v18 or v17 port.
- 02-12-2026: Stacked on PR #848 (per-agent knowledge sets). The knowledge call site is
  `AIAgentService` run preparation, which sets `ContextKeys.KnowledgeSetIds`, not the core
  resolver. `uai-knowledge-set-picker` is in core, so all three pickers that need `lockedValues` are
  core changes.
