Plan for giving Umbraco.AI agents memory, so a specialized agent can learn between chats, plus personal context so each user can keep lasting knowledge of their own. No production code yet: this PR holds the plan and pending specs, and the build lands on this branch task by task.

## What's planned

- **Agent memory (Agent package).** Agents save short facts with `remember` and drop them with `forget`. Two layers load each run: "about you", plus one space (a project, a shared chat, or you + this agent). Risky saves are held for a person to check, including a personal detail about someone headed for a project or shared chat (when a Decision profile such as TypeSafe's Jev is set).
- **Personal context (core).** Each user picks their own AI Contexts and resources in a new "Your AI" box in their profile, each loaded Always or On-Demand. This is the long-term tier: memories are short term, and users move what lasts into a resource by hand.
- **"Include Personal Context" toggle** on every agent (on by default) and every prompt (off by default), named to match "Include Entity Context".
- **Site switches in AI Settings.** A "Personal Context" switch stops every prompt and agent loading personal context. An "Agent Memory" switch and a "Personal Memory" setting do the same for memory. Turning either off keeps saved data.
- **Deploy.** AI Settings carry the Personal Context switch and every add-on setting (so the memory switch and personal memory policy too). Prompts and agents carry their "Include Personal Context" and memory mode. Memories and personal context never move: they're user data.
- **Admin erase.** Umbraco won't delete a user who has logged in, so Users gets an "Erase AI memory and personal context" action for GDPR requests. It removes the user's own memories and personal context; memories they saved in shared spaces stay.
- **Unattended runs.** Automate actions and agent and prompt test runs never load memory or personal context.

| Your AI (profile) | AI Settings |
|---|---|
| ![Your AI box in the user profile](https://github.com/umbraco/Umbraco.AI/blob/be3e9909e/docs/plans/agent-memory/mockups/my-memory.png?raw=true) | ![Personal Context and Agent Memory settings](https://github.com/umbraco/Umbraco.AI/blob/be3e9909e/docs/plans/agent-memory/mockups/settings-memory-panel.png?raw=true) |

![Memory flow for one run](https://github.com/umbraco/Umbraco.AI/blob/be3e9909e/docs/plans/agent-memory/diagrams/memory-run-flow.svg?raw=true)

## What's in it

- [Brief](https://github.com/umbraco/Umbraco.AI/blob/be3e9909e/docs/plans/agent-memory/BRIEF.md): the problem, the memory layers, personal context as the long-term tier, what's out of scope.
- [Architecture](https://github.com/umbraco/Umbraco.AI/blob/be3e9909e/docs/plans/agent-memory/ARCHITECTURE.md): a MAF `AIContextProvider` in the Agent package, one memory table, a pluggable space resolver, cache-safe placement in the prompt, a suspect check, and a new `PersonalContextResolver` in core's context resolver chain with its own two tables.
- [Spec](https://github.com/umbraco/Umbraco.AI/blob/be3e9909e/docs/plans/agent-memory/SPEC.md): API, `remember`/`forget` tools, rules R1 to R41, and 9 screens with [mockups](https://github.com/umbraco/Umbraco.AI/tree/be3e9909e/docs/plans/agent-memory/mockups).
- [Stories](https://github.com/umbraco/Umbraco.AI/blob/be3e9909e/docs/plans/agent-memory/STORIES.md) and [Plan](https://github.com/umbraco/Umbraco.AI/blob/be3e9909e/docs/plans/agent-memory/PLAN.md): 24 stories, 265 criteria, 59 tasks in 14 areas.
- [Decision log](https://github.com/umbraco/Umbraco.AI/blob/be3e9909e/docs/plans/agent-memory/DECISION-LOG.md) and [research](https://github.com/umbraco/Umbraco.AI/blob/be3e9909e/docs/plans/agent-memory/RESEARCH.md).
- [Memory tiers idea](https://github.com/umbraco/Umbraco.AI/blob/be3e9909e/docs/ideas/agent-memory-tiers.md): other ways to split short- and long-term memory, kept for later.

## Pending specs

279 skipped specs across Umbraco.AI, Deploy, Agent, Agent.Deploy, Agent.UI, Copilot Workspace, Prompt, Prompt.Deploy and Automate. Every build and test run passes with them skipped.

## Good to know

- Every guess in the plan files has been agreed (26-11-2026). Each file keeps them in a folded "agreed" section.
- The plan was stress-tested on 27-11-2026: 31 findings, 24 survived, and the accepted ones are folded into the spec and plan (see the decision log).
- New migrations planned: `UmbracoAI_AddPersonalContext` (core) and `UmbracoAIPrompt_AddIncludePersonalContext` (Prompt), alongside the Agent memory table.
- Ports to v17 and v19 come after the build, each as its own PR (PLAN T58, T59), with the same migration ids on every line.
- Docs go to `umbraco/UmbracoDocs` as a separate draft PR, held until release: 4 new pages, about a dozen updated, 8 new screenshots and up to 3 re-taken (PLAN T46-T48).

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01V2t3cj835S2xLqEufHKrC1
