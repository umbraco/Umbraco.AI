[Plan folder](https://github.com/umbraco/Umbraco.AI/tree/851a7d791ba7f575b002b22169bfe02a093885b7/docs/plans/agent-memory) | Ports: [v17 #850](https://github.com/umbraco/Umbraco.AI/pull/850), [v19 #851](https://github.com/umbraco/Umbraco.AI/pull/851)

> [!IMPORTANT]
> **8 choices were made without you.** Please check each one.
>
> **1. Design: Workspace now depends on the Agent package's startup**\
> Plan said: Workspace adds project and shared-chat spaces through a resolver hook\
> Built: [Workspace.Startup references Agent.Startup and composes after it](https://github.com/umbraco/Umbraco.AI/blob/851a7d791ba7f575b002b22169bfe02a093885b7/Umbraco.AI.Agent.Copilot.Workspace/src/Umbraco.AI.Agent.Copilot.Workspace.Startup/Umbraco.AI.Agent.Copilot.Workspace.Startup.csproj#L13)
>
> - **A. Keep the reference** *(recommended)*: the space resolver must register after the memory collection exists.
> - B. Drop the reference and register the resolver another way.
>
> **2. Design: a new NUnit test project and CMS test package**\
> Plan said: Nothing about a new test project\
> Built: [Umbraco.AI.Tests.Integration.Cms](https://github.com/umbraco/Umbraco.AI/blob/851a7d791ba7f575b002b22169bfe02a093885b7/Umbraco.AI/tests/Umbraco.AI.Tests.Integration.Cms/Umbraco.AI.Tests.Integration.Cms.csproj#L19) adds `Umbraco.Cms.Tests.Integration` and NUnit (dev-only). It proves the settings cache clears with real cache refreshers.
>
> - **A. Keep it** *(recommended)*: only the CMS's own test host can run real refreshers, and Workspace tests already use that package.
> - B. Drop the project and the AC11 test.
>
> **3. Design: new public member on `IAIConversationShareService`**\
> Plan said: Nothing about a new member\
> Built: [`UserHasActiveLiveShareAsync` with a default that throws `NotSupportedException`](https://github.com/umbraco/Umbraco.AI/blob/851a7d791ba7f575b002b22169bfe02a093885b7/Umbraco.AI.Agent.Copilot.Workspace/src/Umbraco.AI.Agent.Conversations.Core/Conversations/IAIConversationShareService.cs#L66)
>
> - **A. Keep the default** *(recommended)*: no break for old implementers, and they fail closed.
> - B. Make it abstract. This breaks them.
>
> **4. Design: bulk memory deletes send no notifications**\
> Plan said: Nothing about notifications on bulk delete\
> Built: [`DeleteMemoriesBySpaceAsync` goes straight to the repository](https://github.com/umbraco/Umbraco.AI/blob/851a7d791ba7f575b002b22169bfe02a093885b7/Umbraco.AI.Agent/src/Umbraco.AI.Agent.Core/Memory/AIMemoryService.cs#L430). User, agent and space clean-up and the admin erase work this way, so nobody can veto them.
>
> - **A. Keep it** *(recommended)*: a GDPR erase must not be blockable.
> - B. Publish a "deleted" notification per space after the delete.
>
> **5. Design: version floors raised beyond the plan**\
> Plan said: Nothing about Agent.UI or Search floors\
> Built: [Agent.UI floor 18.5.0](https://github.com/umbraco/Umbraco.AI/blob/851a7d791ba7f575b002b22169bfe02a093885b7/Directory.Packages.props#L68) for Workspace and Copilot, which need the memory notes. Search's Core override rose to 18.10.0 to stay level with the root floor.
>
> - **A. Keep both** *(recommended)*: older Agent.UI lacks the remember and forget notes.
> - B. Keep only the Agent.UI floor.
>
> **6. Design: the site memory switch is read through `GET /mine`**\
> Plan said: Nothing about how the agent editor reads it\
> Built: [the data source returns `siteMemoryEnabled`](https://github.com/umbraco/Umbraco.AI/blob/851a7d791ba7f575b002b22169bfe02a093885b7/Umbraco.AI.Agent/src/Umbraco.AI.Agent.Web.StaticAssets/Client/src/memory/site-memory.server.data-source.ts#L22) once per standard-agent editor open. That endpoint lists memories per agent, so it is heavier than needed.
>
> - **A. Keep it for now** *(recommended)*: `GET /settings` needs AI section access and core's settings repository isn't exported.
> - B. Add a light endpoint or core export for the switch.
>
> **7. Behavior: Your AI endpoints need only backoffice access**\
> Plan said: Nothing about the policy\
> Built: [Personal context endpoints use the base policy, not AI section access](https://github.com/umbraco/Umbraco.AI/blob/851a7d791ba7f575b002b22169bfe02a093885b7/Umbraco.AI/src/Umbraco.AI.Web/Api/Management/PersonalContext/Controllers/GetPersonalContextController.cs#L16). Any editor can manage their own personal context.
>
> - **A. Keep it** *(recommended)*: every editor owns a personal context.
> - B. Require AI section access.
>
> **8. Behavior: one id clash is left open**\
> Plan said: Nothing about id clashes\
> Built: [Saving a personal resource is refused when its id matches a site AI Context resource](https://github.com/umbraco/Umbraco.AI/blob/851a7d791ba7f575b002b22169bfe02a093885b7/Umbraco.AI/src/Umbraco.AI.Core/PersonalContext/AIPersonalContextService.cs#L95). The reverse (a site context saved later with a personal id) is not blocked. Later resolvers win by id, so the personal one would be hidden.
>
> - **A. Accept the gap** *(recommended)*: the chance is close to zero.
> - B. Add a check when a context is saved.

## Why the change

Agents can now remember short facts between chats, and each user can keep their own lasting personal context, so a specialized agent learns without one person's notes reaching another.

## What it looks like

**Where to find it:**
- AI › Settings: new "Personal Context" and "Agent Memory" boxes.
- AI › Agents › any agent › Settings tab: the Memory mode and "Include Personal Context".
- AI › Prompts › any prompt: "Include Personal Context".
- Your avatar › Your AI: personal context, the memory switch and your memories.
- Copilot Workspace › a project › Memory tab, and a shared chat's Memory section.
- Copilot and Workspace chats: notes under each remember and forget.
- Users › a user › Actions: "Erase AI memory and personal context".

**Who can see it:** Settings, agent and prompt editors need AI section access. Your AI needs only backoffice access. Project and shared-chat memory need the Copilot Workspace section. The erase action needs the CMS Users permission.

| Before | After |
|---|---|
| ![AI settings before](https://github.com/umbraco/Umbraco.AI/blob/851a7d791ba7f575b002b22169bfe02a093885b7/docs/plans/agent-memory/screenshots/ai-settings-before.png?raw=true) | ![AI settings after](https://github.com/umbraco/Umbraco.AI/blob/851a7d791ba7f575b002b22169bfe02a093885b7/docs/plans/agent-memory/screenshots/ai-settings-after.png?raw=true) |
| ![Agent editor before](https://github.com/umbraco/Umbraco.AI/blob/851a7d791ba7f575b002b22169bfe02a093885b7/docs/plans/agent-memory/screenshots/agent-editor-settings-before.png?raw=true) | ![Agent editor after](https://github.com/umbraco/Umbraco.AI/blob/851a7d791ba7f575b002b22169bfe02a093885b7/docs/plans/agent-memory/screenshots/agent-editor-settings-after.png?raw=true) |
| ![Prompt editor before](https://github.com/umbraco/Umbraco.AI/blob/851a7d791ba7f575b002b22169bfe02a093885b7/docs/plans/agent-memory/screenshots/prompt-editor-personal-context-before.png?raw=true) | ![Prompt editor after](https://github.com/umbraco/Umbraco.AI/blob/851a7d791ba7f575b002b22169bfe02a093885b7/docs/plans/agent-memory/screenshots/prompt-editor-personal-context-after.png?raw=true) |
| ![Project before](https://github.com/umbraco/Umbraco.AI/blob/851a7d791ba7f575b002b22169bfe02a093885b7/docs/plans/agent-memory/screenshots/project-editor-before.png?raw=true) | ![Project after](https://github.com/umbraco/Umbraco.AI/blob/851a7d791ba7f575b002b22169bfe02a093885b7/docs/plans/agent-memory/screenshots/project-memory-after.png?raw=true) |
| ![Share picker before](https://github.com/umbraco/Umbraco.AI/blob/851a7d791ba7f575b002b22169bfe02a093885b7/docs/plans/agent-memory/screenshots/share-picker-before.png?raw=true) | ![Share picker after](https://github.com/umbraco/Umbraco.AI/blob/851a7d791ba7f575b002b22169bfe02a093885b7/docs/plans/agent-memory/screenshots/share-picker-after.png?raw=true) |
| ![Users actions before](https://github.com/umbraco/Umbraco.AI/blob/851a7d791ba7f575b002b22169bfe02a093885b7/docs/plans/agent-memory/screenshots/user-actions-menu-before.png?raw=true) | ![Users actions after](https://github.com/umbraco/Umbraco.AI/blob/851a7d791ba7f575b002b22169bfe02a093885b7/docs/plans/agent-memory/screenshots/user-actions-menu-after.png?raw=true) |

New screens.

Your AI, with personal context and the memory switch:

![Your AI](https://github.com/umbraco/Umbraco.AI/blob/851a7d791ba7f575b002b22169bfe02a093885b7/docs/plans/agent-memory/screenshots/your-ai-panel.png?raw=true)

Your memories grouped by layer:

![Memory list](https://github.com/umbraco/Umbraco.AI/blob/851a7d791ba7f575b002b22169bfe02a093885b7/docs/plans/agent-memory/screenshots/memory-list.png?raw=true)

Edit memory dialog:

![Edit memory dialog](https://github.com/umbraco/Umbraco.AI/blob/851a7d791ba7f575b002b22169bfe02a093885b7/docs/plans/agent-memory/screenshots/memory-edit-dialog.png?raw=true)

A chat note under a saved memory, with its end date:

![Chat note](https://github.com/umbraco/Umbraco.AI/blob/851a7d791ba7f575b002b22169bfe02a093885b7/docs/plans/agent-memory/screenshots/memory-expiry-chat-note.png?raw=true)

A memory held for a person to check, in a shared chat:

![Held memory](https://github.com/umbraco/Umbraco.AI/blob/851a7d791ba7f575b002b22169bfe02a093885b7/docs/plans/agent-memory/screenshots/t28-workspace-shared-chat-memory-held.png?raw=true)

Erase dialog:

![Erase dialog](https://github.com/umbraco/Umbraco.AI/blob/851a7d791ba7f575b002b22169bfe02a093885b7/docs/plans/agent-memory/screenshots/erase-user-ai-data-dialog.png?raw=true)

## How to verify

1. Open AI › Settings. You should see "Personal Context" and "Agent Memory" boxes. Switch each off, save, reload. Both stay off.
2. Open AI › Agents › Content Assistant › Settings. Set Memory to Work. Save.
3. Open Copilot with that agent. Say "Remember that our product pages use British English." You should see a note that it saved. Open a new chat and ask how product pages are written. The agent should know.
4. Click Forget on the note, then Undo. The memory returns. Check the note after a reload.
5. Open your avatar › Your AI. The memory is listed. Edit it, change the text, save. Delete one. Add a personal context resource set to Always.
6. Open a prompt with "Include Personal Context" on and run it. The result should use your resource.
7. In a project, open the Memory tab. Save a project memory. Share a chat from that project with a second user. They can read the chat's memory but not change it.
8. Ask the agent to save a personal detail in a shared chat. It should be held, and the note should say who has to check it. Click Keep or Discard.
9. Log in as a user without Workspace or AI section access. Your AI still opens. The Memory tab and the editors don't.
10. As an admin, open Users › a user › Actions › "Erase AI memory and personal context". Confirm. Their memories and personal context go. Memories they saved in shared spaces stay.
11. Run an Automate action with Run AI Agent, and an agent test run. Neither loads memory or personal context.

## Good to know

- New migrations: `UmbracoAI_AddPersonalContext`, `UmbracoAIPrompt_AddIncludePersonalContext` and `UmbracoAIAgent_AddMemory`, each for SQL Server and SQLite. The ids match on the v17 and v19 ports.
- Screenshots in this PR were taken on 02-12-2026 and 03-12-2026. They show the older wording and icons, before the rename to "agent memory" and "personal memory" on 15-12-2026, the brain icon, and the Used by field in the edit dialog.
- A v18 docs PR on `umbraco/UmbracoDocs` is on hold (T47 is unticked). The v17 docs (T48) wait for the v17 port.
- Deploy never moves memories or personal context. They are user data.
- Audit logs keep the text of a remember call. Only people with the audit log permission can read them.

## Change outline

How memory loads and saves in one run:

![Memory flow for one run](https://github.com/umbraco/Umbraco.AI/blob/851a7d791ba7f575b002b22169bfe02a093885b7/docs/plans/agent-memory/diagrams/memory-run-flow.svg?raw=true)

New storage, one table for memory and one for personal context:

| Table | Added by | What it holds |
|---|---|---|
| `umbracoAIAgentMemory` | `UmbracoAIAgent_AddMemory` | one row per memory: space, kind, text, end date, status |
| `umbracoAIPersonalContext`, `umbracoAIPersonalContextResource` | `UmbracoAI_AddPersonalContext` | a user's chosen contexts and own resources |
| `umbracoAIPrompt` | `UmbracoAIPrompt_AddIncludePersonalContext` | new `IncludePersonalContext` column |

Where the code lives (new folders):

```diff
+ Umbraco.AI/src/Umbraco.AI.Core/PersonalContext/        # service, repository, PersonalContextResolver
+ Umbraco.AI/src/Umbraco.AI.Core/UserData/               # admin erase service
+ Umbraco.AI/src/Umbraco.AI.Web/Api/Management/PersonalContext/
+ Umbraco.AI/src/Umbraco.AI.Web/Api/Management/UserData/
+ Umbraco.AI.Agent/src/Umbraco.AI.Agent.Core/Memory/    # tools, provider, rules, space resolvers
+ Umbraco.AI.Agent/src/Umbraco.AI.Agent.Web/Api/Management/Memory/
+ Umbraco.AI.Agent.Copilot.Workspace/.../WorkspaceMemorySpaceResolver  # project and shared-chat spaces
```

Management API at summary depth:

| Route | Change |
|---|---|
| `/memories/mine`, `/mine/preferences` | your layers and your personal switch |
| `/memories/{id}`, `/keep`, `/move`, `/restore` | edit, delete, release a held one, move between layers, undo |
| `GET /memories` for one space | a project or shared chat memory list |
| personal context get and put | your contexts and resources |
| erase user AI data | admin erase for one user |
| AI settings | accept add-on keys (`additional`) |

Agent tools and prompt order:

```diff
  run
+   AIMemoryContextProvider        # adds one memory block as an additional resource
+     after the agent's AI Context, before history
+   remember(text, layer, kind?, expires?, replaces?)   # save checks run first; risky saves are held
+   forget(id)                      # soft delete, 7 days to undo
```

Settings and flags:

```diff
  AI Settings
+   Personal Context switch            (core setting)
+   Agent.Memory.Enabled               (add-on setting)
+   Agent.Memory.PersonalMemory        (Allowed | OptIn | NotAllowed)
  Agent    + MemoryMode: Off | Work | WorkAndPerson ; + IncludePersonalContext (on)
  Prompt   + IncludePersonalContext (off)
```

<details>
<summary>Checked and fine (9)</summary>

- Add-on setting keys keep their exact casing through the Management API.
- 14 integration tests that were already red are fixed by registering the settings providers and `DistributedCache`.
- Held memory text is hidden from shared-chat recipients on the way out; stored chats are unchanged (decided with you).
- A person moving their own memory into a shared space skips the Decision check, as a deliberate share (decided with you).
- Audit logs keeping the remember text is accepted, because readers are trusted admins (decided with you).
- The old three-argument settings connector constructor stays as `[Obsolete("Will be removed in v20.")]`.
- Unattended runs use an internal flag; no public API was added for it.
- Agent.Deploy writes the memory mode as a name and reads names or numbers; unknown values import as Off.
- Memory migrations reuse ids across v17, v18 and v19, and dev's migration ids are untouched.

</details>

**Before merge:** once you've tested this, run `/pr-ready` to archive its plan and mark this ready for review.

<!-- described-at: 851a7d791ba7f575b002b22169bfe02a093885b7 -->

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01V2t3cmZkhjCqiUaFcNsF9S
