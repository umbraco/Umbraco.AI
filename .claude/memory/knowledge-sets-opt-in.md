---
name: knowledge-sets-opt-in
description: From v19, a knowledge set reaches a run only when assigned to the agent, prompt or test (or passed from code); where they attach, why not elsewhere, and when to revisit
type: decision
---

From v19, knowledge sets are **opt-in**. A set reaches a run only when it is assigned to the agent
or prompt being run, set on a test or variation, or passed from code (execution-option
`KnowledgeSetIdsOverride`, `AIInlineAgentBuilder.WithKnowledgeSets`/`SetKnowledgeSets`). Nothing
assigned means no knowledge. v17 and v18 keep the old behaviour, where every installed set is
global.

Where sets attach, they match contexts exactly: the same names, the same override rules, and test
variations inherit when unset. One Core resolver (`KnowledgeSetContextResolver`) reads one
effective list from the runtime context (`KnowledgeSetIdsOverride`, else `KnowledgeSetIds`).

**Why:** global-by-default only existed because v1 had nowhere to attach a set. Every other agent
setting (contexts, tools, guardrails) is already opt-in, and specialist agents need it. Existing
agents and prompts were seeded with every installed set on upgrade, so no site silently lost
knowledge (see [[seed-data-after-startup-not-in-migrations]]).

**Rejected:**
- All-by-default with an "only selected" mode: keeps the stopgap as the default.
- Letting the set's author declare it global: the site owner should decide, not the package.
- Attaching sets to profiles: shared by many agents, so near-global again.
- Attaching sets to content nodes or Copilot Workspace projects/conversations: they would push
  knowledge into a specialist agent from outside.
- Attaching sets to plain chats (`AIChatBuilder`): they never get the `get_context_resource` tool,
  so they can't fetch items.

**Other standing calls:**
- Assigned knowledge is always fetched on demand, never injected into the system prompt. Text that
  must always be in the prompt belongs in a context.
- The backoffice hides the Knowledge Sets area and every Knowledge field when no set is installed,
  except a field that already holds ids, so missing sets can still be removed.

**How to apply:** don't make a set reach a run any other way without revisiting this. Adding a new
place to attach sets is additive and breaks nothing.

**Revisit when:**
- A real use case appears for profiles, content, Workspace or plain chats.
- A content-level knowledge set picker is added: content editors often lack the AI section, and
  the knowledge set endpoints need only `SectionAccessAI` today, so read access would need widening.
