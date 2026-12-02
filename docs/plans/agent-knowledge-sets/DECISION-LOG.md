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
