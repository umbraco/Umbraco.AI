# Decision Log

## feature-explore

- **2026-12-07** — Several members can write into one conversation. This reverses the
  `share-conversations` non-goal "multi-writer / collaborative editing", which was out of scope
  for read-only sharing only, not ruled out for good.
- **2026-12-07** — Only the owner of a chat or project can add people. Members can't invite others.
- **2026-12-07** — Members see every attached context, resource and tool, but each run uses only
  the sender's permissions. Killed: runs using the owner's permissions on members' behalf.
- **2026-12-07** — Sharing a project shares every chat started in it automatically.
- **2026-12-07** — Check core's SignalR server events before adding our own channel (user's ask);
  the finding that `ServerEvent` has no payload is in BRIEF.md's Unknowns for `feature-design`.
- **2026-12-07** — Built on the existing share as a third "Collaborative" option beside Snapshot
  and Live. Killed: a separate collaboration feature with its own member list.
- **2026-12-07** — The brief now guesses any member can attach context and resources, each marked
  with who added it, after the user asked how that would work. Was: owner-only attachments.
- **2026-12-07** — Why now: always the planned next step after read-only sharing, and we want to
  show it at Codegarden 2027.
- **2026-12-07** — MCP client tools follow the same rule as every other tool: they run as the
  sender, never as the owner or another member.

## feature-design

- **2026-12-07** — Collaborative is `AIConversationShareScopeMode.Collaborative = 2` on the existing
  share table. Killed: a separate members table.
- **2026-12-07** — Access is resolved by a new `IAIConversationAccessService` (Owner, Collaborator,
  Viewer, None). Killed: widening the owner check in `GetConversationAsync` (share-conversations
  decision 1 still holds).
- **2026-12-07** — The sender keeps the existing SSE endpoint; our own `CopilotWorkspaceHub` only
  copies AG-UI events to other members. Killed: moving all chat to SignalR (runs need the sender's
  HTTP request, the sidebar Copilot shares the library, AG-UI is request plus SSE, and unshared
  chats shouldn't depend on SignalR). Killed: core's server-events hub alone (no payload).
- **2026-12-07** — Projects get their own share table with Live and Collaborative only. Killed:
  project Snapshot (no single cutoff across many chats). Narrows brief guess 2.
- **2026-12-07** — Who added a context is a JSON `ContextAttributions` column beside `ContextIds`.
  Killed: moving contexts to a child table (changes public models).
- **2026-12-07** — One run per chat via a lock on the conversation row. Killed: in-memory lock
  (single server only).
- **2026-12-07** — A null sender or contributor means the owner; on a transfer they're filled with
  the old owner's key first, so old messages don't move to the new owner.
- **2026-12-07** — Treated the brief's 11 guesses as agreed when the user said "Continue".
- **2026-12-07** — Other members' messages use Umbraco pink (`--uui-color-current`), at the user's request. Was: neutral `--uui-color-surface-emphasis`.
