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

## Review round 1 (PR #854)

- **2026-12-07** — Ships on CMS 17, 18 and 19 together. Was: 17 and 18.
- **2026-12-07** — The owner who leaves either hands over or stops sharing, which removes
  everyone and keeps the chat or project theirs. Was: must hand over.
- **2026-12-07** — Sending while a reply runs queues the message, shown greyed like a pending
  message; its sender can delete it but not edit it. Killed: blocking send with a 409 toast.
- **2026-12-07** — A queued message runs from its sender's own tab when its turn comes
  (`yourTurn`), sent to `stream-agui` with the queue id as its AG-UI message id. Killed: the server
  running it on the sender's behalf (frontend tools and approvals live in their browser).
- **2026-12-07** — Who attached a context moves to child tables (`ConversationContext`,
  `ProjectContext`); `ContextIds` stays, obsolete, proxying to the new `Contexts`. Killed: the
  JSON `ContextAttributions` column (two lists to keep in step).
- **2026-12-07** — The share picker says "Can chat" or "Can view", and "Can view" asks whether it
  includes new messages. Stored values unchanged. Killed: showing Snapshot, Live and Collaborative
  side by side, where "Live" reads like the collaborative one.
- **2026-12-07** — No limit on shares. Was: 20.
- **2026-12-07** — Member rows use the standard entity-actions menu (Make owner, Change access,
  Remove); handing over uses core's user picker with a `pickableFilter`. Killed: a crown button
  and a custom "choose an owner" list.
- **2026-12-07** — The stream endpoint stays plain AG-UI: no new request fields; sender name in
  the user message's `name`; typing, queue and members are hub messages, not AG-UI events.
- **2026-12-07** — Tabs reconcile to the saved messages by message id on `runFinished`, a `seq`
  gap, or reconnect; `Watch` returns the active run and queue.
- **2026-12-07** — A new chat in a shared project appears for every member as soon as its first
  message is saved, with no reload.
