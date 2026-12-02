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
